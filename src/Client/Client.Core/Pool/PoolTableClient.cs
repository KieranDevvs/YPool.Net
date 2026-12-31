using System;
using System.Collections.Generic;
using System.IO;
using YPool.Client.Core.Text;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Core.Room;

/// <summary>
/// A table we are at, without the UI. The server decides all that happens there, by the proved rules (docs/physics-verification-plan.md),
/// and sends the table as it is after every change. This shows it: it plays the shots tick by tick, tells the UI what has changed, and
/// sends what the player asks. Drive it with <see cref="RoomClient.Tick"/>.
/// </summary>
public sealed class PoolTableClient : IPoolEngineHandler
{
    /// <summary>The engine's step length in milliseconds.</summary>
    public const int EngineStepMilliseconds = WholeShot.TickTime;

    /// <summary>How long the news of a shot's end waits for the shot to end on this screen, in milliseconds.</summary>
    private const long LongestWait = 10_000;

    /// <summary>A change of avatar is sent this many ticks after the last click.</summary>
    private const int AvatarDelay = 533;

    /// <summary>How many steps are caught up with at once after a stall, at most.</summary>
    private const int LongestBurst = 200;

    /// <summary>Whoever will be invited or booted: any number that is nobody's.</summary>
    private const int SomeoneElse = -1;

    private readonly RoomClient _room;
    private readonly long _createdMilliseconds;
    private readonly int[] _avatars;
    private readonly Queue<TableNews> _news = [];
    private bool _closed;
    private bool _isTold;
    private long _nextEngineTickMilliseconds;
    private long _lastAimUpdateMilliseconds;
    private int _avatarCountdown;
    private int _pendingAvatar;

    /// <summary>The turn whose strike of ours is played here already, though the server hasn't answered it, or 0.</summary>
    private int _ahead;

    /// <summary>We have put a ball somewhere, and the server hasn't answered yet.</summary>
    private bool _isPlacing;

    /// <summary>The last start this table has confirmed: the turn it came with.</summary>
    private int _confirmed;
    private bool _mayEndAlone;
    private CueView _heard;
    private CueView _myCue;
    private bool _cueChanged;

    internal PoolTableClient(RoomClient room, TableInfo info)
    {
        _room = room;
        Info = info;
        State = info.State;
        Seats = new Player?[info.SeatCount];
        _avatars = new int[info.SeatCount];
        SitBegin = new bool[info.SeatCount];
        Focused = new bool[info.SeatCount];
        Pool = new ShownGame(info.Settings, this);
        _createdMilliseconds = room.NowMilliseconds;
        _nextEngineTickMilliseconds = room.NowMilliseconds + EngineStepMilliseconds;
    }

    public RoomClient Room => _room;

    public TableInfo Info { get; }

    public int Number => Info.Number;

    public TableSettings Settings => Info.Settings;

    /// <summary>The table by the rules, as the server last told of it.</summary>
    public TableState State { get; private set; }

    /// <summary>The game as this screen shows it: a strike of ours is played here before the server has heard of it.</summary>
    public ShownGame Pool { get; }

    public Player?[] Seats { get; }

    public IReadOnlyList<int> SeatAvatars => _avatars;

    /// <summary>Our seat, or -1 while watching.</summary>
    public int MySeat { get; private set; } = -1;

    public string? Host { get; private set; }

    public bool IsHost { get; private set; }

    /// <summary>Seats that pressed Start, and whose press still counts.</summary>
    public bool[] SitBegin { get; }

    /// <summary>Seats whose player has the table window focused (the original showed them greyed otherwise).</summary>
    public bool[] Focused { get; }

    public int FinishedGameCount { get; private set; }

    /// <summary>The shooter's cue and spin mark: laid as the shot begins, and then as the shooter's screen tells.</summary>
    public CueView Cue { get; private set; }

    /// <summary>The shot clock is running.</summary>
    public bool ClockRunning { get; private set; }

    /// <summary>When the shot clock runs out, in the caller's clock.</summary>
    public long ClockDeadlineMilliseconds { get; private set; }

    public int ClockRemainingMilliseconds => ClockRunning ? (int)Math.Max(ClockDeadlineMilliseconds - _room.NowMilliseconds, 0) : 0;

    public bool IsRunning => Pool.Running;

    /// <summary>How many engine steps have run (positions set during a step carry its number).</summary>
    public long EngineStep { get; private set; }

    /// <summary>When the latest engine step was due, in the caller's clock (for drawing between steps).</summary>
    public long LastEngineStepMilliseconds { get; private set; }

    public bool IsMyTurn => MySeat >= 0 && Pool.Turn == MySeat;

    /// <summary>Everyone a game needs is sitting, and none is on.</summary>
    public bool IsReadyToStart => !TableRules.IsRunning(State) && State.Seat0.Sitter != TableRules.Nobody && (Settings.Training || State.Seat1.Sitter != TableRules.Nobody);

    /// <summary>What our controls go by of the game: whose shot it is, what may be struck and moved, and whether our clock still runs.</summary>
    public Lineup Lineup
    {
        get
        {
            ref readonly var table = ref Pool.Engine.Now;

            return Controls.LineupOf(State, _room.MyNumber, Elapsed, table.Balls, table.Racked);
        }
    }

    /// <summary>The time since the last news, in milliseconds.</summary>
    private long Elapsed => Math.Max(_room.RulesNow - State.Now, 0);

    // ---- events for the UI ----

    /// <summary>Table text: chat lines, joins and leaves, rating changes. The flag is true for system (blue) text.</summary>
    public event Action<string, bool>? Log;

    /// <summary>Table chat (also logged).</summary>
    public event Action<Player, string>? Chat;

    public event Action? SeatsChanged;
    public event Action<string>? HostChanged;
    public event Action<int, bool>? FocusChanged;
    public event Action? SitBeginChanged;

    /// <summary>The balls are known for the first time.</summary>
    public event Action? StateLoaded;

    /// <summary>The first news of the table has been shown.</summary>
    public event Action? StateUpdated;

    /// <summary>News of the table has been shown: everything here is as the server told.</summary>
    public event Action? Updated;

    /// <summary>The server didn't take the player's strike: the table is as it was before, and the player strikes again.</summary>
    public event Action? StrikeRefused;

    /// <summary>The server refused what we asked: what, why, and whom it was about.</summary>
    public event Action<TableCommandKind, Refusal, string>? Refused;

    /// <summary>A game is on.</summary>
    public event Action? Started;

    /// <summary>It has just begun, and the balls are racked.</summary>
    public event Action? GameStarted;

    /// <summary>The game was won, by this seat.</summary>
    public event Action<int>? GameOver;

    /// <summary>The game ended without a winner.</summary>
    public event Action? GameCancelled;

    /// <summary>No game is on any more.</summary>
    public event Action? Stopped;

    /// <summary>Whether a game may start, or is on, may have changed.</summary>
    public event Action? StatusUpdated;

    /// <summary>It's this seat's shot; the flag is "ball in hand".</summary>
    public event Action<int, bool>? TurnChanged;

    /// <summary>A strike started (seat).</summary>
    public event Action<int>? ShotStarted;

    /// <summary>
    /// A ball was placed, with everything: index, kind, x, y, roll and spin (the sprites draw the rotation).
    /// </summary>
    public event Action<int, BallPositionKind, Fixed, Fixed, Vec, int>? BallSetPosition;

    /// <summary>The shot clock (re)started with this many milliseconds.</summary>
    public event Action<int>? ClockStarted;

    /// <summary>Shot clock update (milliseconds left).</summary>
    public event Action<int>? ClockTick;

    /// <summary>Someone sat down: seat, avatar, player (null if not in the room).</summary>
    public event Action<int, int, Player?>? Sat;

    public event Action<int>? Stood;

    /// <summary>A seated player changed avatar: seat, avatar.</summary>
    public event Action<int, int>? SeatAvatarChanged;

    /// <summary>The server's own lines, such as the new ratings (already prefixed with "*** ").</summary>
    public event Action<string>? TableMessage;

    /// <summary>A collision for sound effects: 0 hard ball hit, 1 soft, 2 cushion, 3 cue strike, 4 pocket.</summary>
    public event Action<CollisionKind>? Collision;

    /// <summary>The balls on the table have stopped on this screen. The server's end of the shot may still be on its way.</summary>
    public event Action? BallsStopped;

    /// <summary>The engine advanced (redraw).</summary>
    public event Action? Iterated;

    /// <summary>The shooter's cue or spin mark is somewhere else (<see cref="Cue"/>).</summary>
    public event Action? CueChanged;

    /// <summary>The seat must pick solids or stripes.</summary>
    public event Action<int>? ChooseGroup;

    /// <summary>Groups were assigned; seat 0's group.</summary>
    public event Action<BallGroup>? GroupsAssigned;

    public event Action<int>? PocketCalled;
    public event Action<PoolBall>? BallPlaced;
    public event Action? TableReset;

    /// <summary>The shooter ran out of time.</summary>
    public event Action? TurnTimeElapsed;

    /// <summary>The player in this seat asks to cancel the game.</summary>
    public event Action<int>? CancelRequested;

    /// <summary>That request isn't open any more: it was answered, or a shot was struck.</summary>
    public event Action<int>? CancelRequestClosed;

    /// <summary>The opponent (whose name this is) won't cancel the game.</summary>
    public event Action<string>? CancelRefused;

    /// <summary>The opponent (the seat) has kept us waiting so long that we may end the game without them.</summary>
    public event Action<int>? OpponentGone;

    // ---- incoming ----

    /// <summary>The server's news of this table. The end of a shot waits for the shot to end here, and what comes after it waits too.</summary>
    internal void Receive(TableNews news)
    {
        _news.Enqueue(news);

        // The balls have been put somewhere, whatever was on the way there.
        ShowNews(atOnce: news.Balls == BallsNews.Now);
    }

    private void ShowNews(bool atOnce)
    {
        while (!_closed && _news.TryPeek(out var next) && (atOnce || !Waits(next)))
        {
            _news.Dequeue();
            Show(next);
        }
    }

    private bool Waits(TableNews news) => news.Balls == BallsNews.Stopped && Pool.Engine.IsRolling && _room.RulesNow - news.State.Now < LongestWait;

    private void Show(TableNews news)
    {
        var before = State;
        var after = news.State;
        var isFirst = !_isTold;
        var wasOn = _isTold && TableRules.IsConfirmed(before);
        var isSameGame = wasOn && TableRules.IsConfirmed(after) && after.GameNumber == before.GameNumber;
        var isOurs = _ahead != 0 && isSameGame && after.Turn == _ahead;
        var isTakenBack = isOurs && after.Game.Phase == RulesPhase.Aiming && news.Balls == BallsNews.Now;
        _isTold = true;

        if (news.Balls == BallsNews.Struck && !isOurs)
        {
            Play(after.Game.Turn, news.Struck, news.Aim);
        }

        State = after;

        // Until the server answers our strike, the balls roll here and not yet there.
        _ahead = isOurs && after.Game.Phase == RulesPhase.Aiming && !isTakenBack ? _ahead : 0;
        Pool.Rules = _ahead != 0 ? after.Game with { Phase = RulesPhase.Moving } : after.Game;
        var placed = news.Balls == BallsNews.Now && isSameGame && after.Turn == before.Turn && !isTakenBack ? BallsMoved(news.Table) : 0;
        LoadBalls(news, isSameGame);

        if (isFirst)
        {
            StateLoaded?.Invoke();
        }

        if (wasOn && !isSameGame)
        {
            EndGame(after.Game.Winner);
        }

        ShowSeats(isFirst ? null : before, after);
        SetClock();

        if (isFirst)
        {
            ShowFirst();
        }
        else if (TableRules.IsConfirmed(after))
        {
            if (isSameGame)
            {
                ShowTurn(before, after, news.Balls);
            }
            else
            {
                BeginGame();
            }
        }

        if (isTakenBack)
        {
            StrikeRefused?.Invoke();
        }

        for (var ball = 0; ball < Pool.Balls.Length; ball++)
        {
            if (BallSet.Has(placed, ball))
            {
                BallPlaced?.Invoke(Pool.Balls[ball]);
            }
        }

        ConfirmStart();
        Updated?.Invoke();
    }

    /// <summary>The balls that lie somewhere else than here.</summary>
    private uint BallsMoved(in TableBalls table)
    {
        uint moved = 0;

        foreach (var ball in Pool.Balls)
        {
            var now = table.Balls[ball.Index];

            if (Table.IsInPlay(now) && now.Place != Pool.Engine.Now.Balls[ball.Index].Place)
            {
                moved |= 1u << ball.Index;
            }
        }

        return moved;
    }

    private void LoadBalls(TableNews news, bool isSameGame)
    {
        if (news.Balls is not (BallsNews.Stopped or BallsNews.Now))
        {
            return;
        }

        _isPlacing = false;
        Pool.Engine.Load(news.Table, news.Rail, isSameGame ? BallPositionKind.Moved : BallPositionKind.Placed, news.IsRolling);

        if (news.Balls == BallsNews.Stopped)
        {
            _room.Options.ShotRecorder?.OnServerResult(this);
        }
        else
        {
            _room.Options.ShotRecorder?.OnBallsTaken(this);
        }
    }

    /// <summary>The first news: whoever comes sees the game as it stands.</summary>
    private void ShowFirst()
    {
        LayCue();
        StatusUpdated?.Invoke();

        if (Pool.Running)
        {
            Started?.Invoke();
        }

        StateUpdated?.Invoke();

        if (Pool.Phase == RulesPhase.ChoosingGroup)
        {
            ChooseGroup?.Invoke(Pool.Turn);
        }
    }

    private void BeginGame()
    {
        LayCue();
        Started?.Invoke();
        GameStarted?.Invoke();
        TellTurn();
        StatusUpdated?.Invoke();
    }

    private void EndGame(int winner)
    {
        FinishedGameCount++;
        ClockRunning = false;

        if (winner >= 0)
        {
            GameOver?.Invoke(winner);
        }

        Stopped?.Invoke();
        StatusUpdated?.Invoke();

        if (winner < 0)
        {
            Log?.Invoke($"{_room.Text(TextId.GameEndedPrefix, "The game was cancelled")}{_room.Text(TextId.GameCanceled, ".")}", true);
            GameCancelled?.Invoke();
        }
    }

    /// <summary>What has changed in the game that goes on.</summary>
    private void ShowTurn(TableState before, TableState after, BallsNews balls)
    {
        var isNew = after.Turn != before.Turn;

        if (isNew && before.Game.Phase == RulesPhase.Aiming && after.Game.Turn != before.Game.Turn)
        {
            TurnTimeElapsed?.Invoke();
        }

        if (before.Game.Group0 == BallGroup.None && after.Game.Group0 != BallGroup.None)
        {
            GroupsAssigned?.Invoke(after.Game.Group0);
        }

        if (after.Game.CalledPocket >= 0 && (isNew || after.Game.CalledPocket != before.Game.CalledPocket))
        {
            PocketCalled?.Invoke(after.Game.CalledPocket);
        }

        if (!isNew)
        {
            return;
        }

        LayCue();

        if (after.Game.Phase == RulesPhase.ChoosingGroup)
        {
            ChooseGroup?.Invoke(after.Game.Turn);
        }
        else
        {
            if (Settings.Training && balls == BallsNews.Now)
            {
                TableReset?.Invoke();
            }

            TellTurn();
        }
    }

    private void TellTurn()
    {
        TurnChanged?.Invoke(Pool.Turn, Pool.BallInHand);

        if (ClockRunning)
        {
            ClockStarted?.Invoke(ClockRemainingMilliseconds);
        }
    }

    /// <summary>The clock as this screen shows it: a move made before it shows zero is in time (<see cref="Screens.TimeShown"/>).</summary>
    private void SetClock()
    {
        ClockRunning = TableRules.HasClock(State);
        ClockDeadlineMilliseconds = _room.NowMilliseconds + Screens.TimeShown(State, Elapsed);
    }

    /// <summary>A shot begins with the cue laid just as every other screen lays it. The shooter's own may have told more by now.</summary>
    private void LayCue()
    {
        ref readonly var balls = ref Pool.Engine.Now;
        var lineup = Controls.LineupOf(State, TableRules.Nobody, 0, balls.Balls, balls.Racked) with { Shot = State.Turn };
        Cue = Controls.Heard(Controls.FirstView(lineup, balls.Balls, Cue.Ball), _heard);
    }

    /// <summary>This table confirms the start of a game by itself: it has the news of it, so it can play.</summary>
    private void ConfirmStart()
    {
        if (State.Game.Phase == RulesPhase.Confirming && MySeat >= 0 && !TableRules.SeatAt(State, MySeat).Confirmed && _confirmed != State.Turn)
        {
            _confirmed = State.Turn;
            Ask(TableCommandKind.Confirm);
        }
    }

    // ---- the seats and the host ----

    private void ShowSeats(TableState? was, TableState now)
    {
        for (var seat = 0; seat < Seats.Length; seat++)
        {
            var before = was is { } known ? TableRules.SeatAt(known, seat) : TableRules.Idle(TableRules.Nobody);
            var after = TableRules.SeatAt(now, seat);

            if (before.Sitter != after.Sitter)
            {
                if (before.Sitter != TableRules.Nobody)
                {
                    StandUp(seat);
                }

                if (after.Sitter != TableRules.Nobody)
                {
                    SitDown(seat, _room.PlayerOf(after.Sitter));
                }
            }

            ShowRequest(seat, before, after);
        }

        ShowHost(_room.NameOf(now.Host));
        ShowPresses();
    }

    private void SitDown(int seat, Player? player)
    {
        Seats[seat] = player;
        _avatars[seat] = player?.Avatar ?? 0;

        if (player is not null && player.Name == _room.MyName)
        {
            MySeat = seat;
            _pendingAvatar = player.Avatar;
            _mayEndAlone = false;
        }

        SeatsChanged?.Invoke();
        Sat?.Invoke(seat, _avatars[seat], player);
        StatusUpdated?.Invoke();
    }

    private void StandUp(int seat)
    {
        Seats[seat] = null;

        if (seat == MySeat)
        {
            MySeat = -1;
        }

        SeatsChanged?.Invoke();
        Stood?.Invoke(seat);
        StatusUpdated?.Invoke();
    }

    private void ShowRequest(int seat, Seat before, Seat after)
    {
        if (before.Request == after.Request)
        {
            return;
        }

        if (before.Request != 0)
        {
            CancelRequestClosed?.Invoke(seat);
        }

        if (after.Request != 0)
        {
            Log?.Invoke(_room.Text(TextId.CancelRequested, "A player asked to cancel the game."), true);
            CancelRequested?.Invoke(seat);
        }
    }

    private void ShowHost(string host)
    {
        if (host == Host)
        {
            return;
        }

        Host = host;
        IsHost = host == _room.MyName;

        if (IsHost)
        {
            Log?.Invoke(_room.Text(TextId.YouAreHost, "You are now the host of this table."), true);
        }

        HostChanged?.Invoke(host);
    }

    /// <summary>Who has pressed start. A press counts for a while only.</summary>
    private void ShowPresses()
    {
        var now = TableRules.Pass(State, State.Now + Elapsed);
        var changed = false;

        for (var seat = 0; seat < SitBegin.Length; seat++)
        {
            var pressed = TableRules.HasPressed(now, seat);
            changed |= pressed != SitBegin[seat];
            SitBegin[seat] = pressed;
        }

        if (changed)
        {
            SitBeginChanged?.Invoke();
        }
    }

    internal void OnAvatar(Player player)
    {
        for (var seat = 0; seat < Seats.Length; seat++)
        {
            if (Seats[seat] == player)
            {
                _avatars[seat] = player.Avatar;
                SeatsChanged?.Invoke();
                SeatAvatarChanged?.Invoke(seat, player.Avatar);
            }
        }
    }

    internal void OnPlayerJoined(Player player) =>
        Log?.Invoke($"{player.Caption}{_room.Text(TextId.HasJoinedTheTable, " joined the table.")}", true);

    internal void OnPlayerLeft(Player player) =>
        Log?.Invoke($"{player.Caption}{_room.Text(TextId.HasLeftTheTable, " left the table.")}", true);

    internal void OnRefused(TableCommandKind kind, Refusal why, string other) => Refused?.Invoke(kind, why, other);

    internal void OnCancelRefused(string name) => CancelRefused?.Invoke(name);

    /// <summary>What the server passes on from others at the table (the message's id and the table's number already read).</summary>
    internal void Handle(ServerMessageId id, WireReader input)
    {
        if (_closed)
        {
            return;
        }

        switch (id)
        {
            case ServerMessageId.Cue:
                _heard = TableWire.ReadCue(input);

                if (Controls.Heard(Cue, _heard) == _heard)
                {
                    Cue = _heard;
                    CueChanged?.Invoke();
                }

                break;
            case ServerMessageId.TableChat:
                var speaker = _room.Players.GetValueOrDefault(input.ReadString());
                var text = input.ReadString();

                if (speaker is not null && !_room.IsIgnored(speaker.Name))
                {
                    Chat?.Invoke(speaker, text);
                    Log?.Invoke($"{speaker.Caption}: {text}", false);
                }

                break;
            case ServerMessageId.TableLog:
                var message = $"*** {input.ReadString()}";
                Log?.Invoke(message, true);
                TableMessage?.Invoke(message);
                break;
            case ServerMessageId.Focus:
                int focusSeat = input.ReadByte();
                var focused = input.ReadBoolean();

                if (focusSeat >= 0 && focusSeat < Focused.Length)
                {
                    Focused[focusSeat] = focused;
                    FocusChanged?.Invoke(focusSeat, focused);
                }

                break;
            default:
                throw new InvalidDataException($"Unexpected table message: {id}");
        }
    }

    internal void Close()
    {
        _closed = true;
        _news.Clear();
        _room.Options.ShotRecorder?.Detach(this);
        Pool.Engine.Active = false;
    }

    public bool IsClosed => _closed;

    // ---- time ----

    internal void Tick(long nowMilliseconds)
    {
        if (_closed)
        {
            return;
        }

        // The engine's 15 ms timer (on a fixed schedule, as the original's timer engine ran it: after a stall it
        // catches up).
        var burst = 0;

        while (_nextEngineTickMilliseconds <= nowMilliseconds && burst++ < LongestBurst)
        {
            EngineStep++;
            LastEngineStepMilliseconds = _nextEngineTickMilliseconds;
            _nextEngineTickMilliseconds += EngineStepMilliseconds;
            var wasRolling = Pool.Engine.IsRolling;
            Pool.Engine.Tick();

            if (wasRolling && !Pool.Engine.IsRolling)
            {
                _room.Options.ShotRecorder?.OnStopped(this);
                BallsStopped?.Invoke();
            }

            ShowNews(atOnce: false);

            if (_closed)
            {
                return;
            }
        }

        if (_nextEngineTickMilliseconds <= nowMilliseconds)
        {
            _nextEngineTickMilliseconds = nowMilliseconds + EngineStepMilliseconds;
        }

        // Relay our aim at most once per AimUpdateSeconds.
        var elapsed = nowMilliseconds - _createdMilliseconds;

        if (elapsed - _lastAimUpdateMilliseconds >= _room.Options.AimUpdateSeconds * 1000L && FlushAim())
        {
            _lastAimUpdateMilliseconds = elapsed;
        }

        // The avatar change debounce and the shot clock.
        if (_avatarCountdown > 0 && --_avatarCountdown == 0)
        {
            _room.ChangeAvatar(_pendingAvatar);
        }

        if (ClockRunning && Pool.Running)
        {
            var left = ClockRemainingMilliseconds;
            ClockTick?.Invoke(left);
            ClockRunning &= left > 0;
        }

        ShowPresses();
        ShowWaiting();
    }

    /// <summary>Whether the opponent has kept us waiting for long enough by now.</summary>
    private void ShowWaiting()
    {
        var may = MySeat >= 0 && MayEndAlone(MySeat);

        if (may && !_mayEndAlone)
        {
            OpponentGone?.Invoke(PoolRules.OtherSeat(MySeat));
        }

        _mayEndAlone = may;
    }

    /// <summary>Sends our cue if it is our shot. Gives whether the time for it has come.</summary>
    private bool FlushAim()
    {
        if (!IsMyTurn || !Pool.IsAiming)
        {
            return false;
        }

        if (_cueChanged)
        {
            _cueChanged = false;

            // One that was left from a shot before says nothing about this one.
            if (_myCue.Shot == State.Turn)
            {
                Send(new ClientMessage.Cue(Number, _myCue));
            }
        }

        return true;
    }

    // ---- commands ----

    private void Send(ClientMessage message)
    {
        if (!_closed)
        {
            _room.Send(message);
        }
    }

    /// <summary>Asks the server for something, for the table, the game and the turn that this screen shows.</summary>
    private void Ask(TableCommandKind kind, int choice = 0, string other = "", Aim aim = default, bool toLeave = false) =>
        Send(new ClientMessage.Ask(Number, kind, State.Opening, State.GameNumber, State.Turn, other, choice, toLeave) { Aim = aim });

    /// <summary>Whether the server would do it, as far as this screen can tell.</summary>
    /// <param name="kind">What would be asked.</param>
    /// <param name="choice">The seat, ball, pocket, group or request it names.</param>
    /// <param name="fits">The strike is one the controls make, or the ball may go where it is put.</param>
    public bool MayAsk(TableCommandKind kind, int choice = 0, bool fits = true)
    {
        var other = kind is TableCommandKind.Invite or TableCommandKind.Boot ? SomeoneElse
            : MySeat < 0 ? TableRules.Nobody
            : kind == TableCommandKind.Start ? TableRules.SeatAt(State, PoolRules.OtherSeat(MySeat)).Sitter
            : TableRules.SeatAt(State, PoolRules.OtherSeat(MySeat)).Owner;

        return _ahead == 0
            && Screens.Offers(State, new TableCommand(kind, _room.MyNumber, State.Opening, State.GameNumber, State.Turn, other, choice, false), fits, Elapsed);
    }

    /// <summary>The player is asked before this goes: it would end or leave a rated game of theirs.</summary>
    public bool AsksFirst(TableCommandKind kind) => Screens.AsksFirst(State, _room.MyNumber, kind);

    /// <summary>The player in <paramref name="seat"/> may end the game without the other one, who has kept them waiting too long.</summary>
    public bool MayEndAlone(int seat) => TableRules.IsConfirmed(State) && TableRules.MayEndAlone(TableRules.Pass(State, State.Now + Elapsed), seat);

    public void Sit(int seat) => Ask(TableCommandKind.Sit, seat);

    /// <summary>Stands up from our seat; the cancel/forfeit prompts are the UI's job.</summary>
    public void Stand() => Ask(TableCommandKind.Stand);

    /// <summary>Presses start, against whoever sits opposite.</summary>
    public void StartGame()
    {
        if (MySeat >= 0)
        {
            Ask(TableCommandKind.Start, other: Settings.Training ? "" : _room.NameOf(TableRules.SeatAt(State, PoolRules.OtherSeat(MySeat)).Sitter));
        }
    }

    public void SendChat(string text) => Send(new ClientMessage.TableChat(Number, text));

    public void Resign() => Ask(TableCommandKind.Resign);

    /// <summary>Who may watch and sit (host only).</summary>
    public void SetPrivacy(TablePrivacy privacy) => Ask(TableCommandKind.SetPrivacy, (int)privacy);

    public void Invite(string name) => _room.Invite(Number, name);

    public void Boot(string name) => _room.Boot(Number, name);

    /// <summary>The table window gained or lost focus.</summary>
    public void SetFocus(bool focused) => Send(new ClientMessage.Focus(Number, focused));

    /// <summary>Asks the opponent to cancel the game.</summary>
    /// <param name="toLeave">If they do, we leave the table.</param>
    public void RequestCancel(bool toLeave) => Ask(TableCommandKind.AskToCancel, toLeave: toLeave);

    /// <summary>Answers the opponent's request to cancel, if it is still open.</summary>
    public void AnswerCancel(bool accept)
    {
        if (MySeat >= 0 && TableRules.SeatAt(State, PoolRules.OtherSeat(MySeat)).Request is not 0 and var request)
        {
            Ask(accept ? TableCommandKind.Agree : TableCommandKind.Refuse, request);
        }
    }

    /// <summary>Ends the game without the opponent, who has kept us waiting too long: they forfeit it, or it is cancelled.</summary>
    public void EndAlone(bool forfeit)
    {
        if (MySeat >= 0)
        {
            Ask(forfeit ? TableCommandKind.Forfeit : TableCommandKind.CancelAlone, other: _room.NameOf(TableRules.SeatAt(State, PoolRules.OtherSeat(MySeat)).Owner));
        }
    }

    public void Leave() => _room.LeaveTable(Number);

    /// <summary>The avatar arrows at the seat: changes are sent after ~8 s without another click.</summary>
    public void CycleAvatar(bool previous)
    {
        if (MySeat < 0)
        {
            return;
        }

        _pendingAvatar = previous ? (_pendingAvatar - 1 + GameProtocol.Avatars) % GameProtocol.Avatars : (_pendingAvatar + 1) % GameProtocol.Avatars;
        _avatarCountdown = AvatarDelay;
        _avatars[MySeat] = _pendingAvatar;
        SeatsChanged?.Invoke();
    }

    /// <summary>Training tables: put the balls back (only while a game runs).</summary>
    public void Reset()
    {
        if (Pool.Running)
        {
            Ask(TableCommandKind.Rerack);
        }
    }

    /// <summary>Our cue or spin mark moved (sent to the others on the next aim update).</summary>
    public void SetCue(CueView cue)
    {
        _cueChanged |= cue != _myCue;
        _myCue = cue;
    }

    /// <summary>Puts <paramref name="ball"/> at (x, y) (16.16). It goes there once the server says so. Gives whether it was asked.</summary>
    public bool PlaceBall(int ball, int x, int y)
    {
        if (_isPlacing || !MayAsk(TableCommandKind.PlaceBall, ball, Pool.MayPlace(MySeat, ball, Fixed.FromRaw(x), Fixed.FromRaw(y))))
        {
            return false;
        }

        _isPlacing = true;
        Ask(TableCommandKind.PlaceBall, ball, aim: new Aim(default, default, -1, new Vec(x, y)));

        return true;
    }

    /// <summary>Call the pocket for the 8.</summary>
    public void CallPocket(int pocket)
    {
        if (MayAsk(TableCommandKind.CallPocket, pocket))
        {
            Ask(TableCommandKind.CallPocket, pocket);
        }
    }

    /// <summary>Pick our own group after an open-table pot.</summary>
    public void ChooseMyGroup(BallGroup group)
    {
        if (MayAsk(TableCommandKind.ChooseGroup, (int)group))
        {
            Ask(TableCommandKind.ChooseGroup, (int)group);
        }
    }

    /// <summary>
    /// Takes our shot: sends it and plays it. The strike names the ball it leads to, worked out here by the same code as the
    /// server checks it with (<see cref="Aiming.Ahead"/>).
    /// </summary>
    /// <param name="ball">The ball struck: the cue ball, or any ball at a training table.</param>
    /// <param name="tip">Where the cue's tip was pulled back to, from the ball's centre (16.16).</param>
    /// <param name="offset">Where on the ball it strikes, from the middle (16.16): the spin.</param>
    /// <returns>Whether it was sent: not if it isn't our shot, or the cue isn't pulled back.</returns>
    public bool Strike(int ball, Vec tip, Vec offset)
    {
        if (_isPlacing || ball < 0 || ball >= Pool.Balls.Length || Pool.Balls[ball].InSlot)
        {
            return false;
        }

        var hint = Pool.Engine.Ahead(ball, tip).Ball;

        if (!MayAsk(TableCommandKind.Strike, ball, Pool.Engine.IsFair(ball, tip, offset, hint)))
        {
            return false;
        }

        SendStrike(ball, tip, offset, hint);

        return true;
    }

    /// <summary>Sends and plays a strike exactly as given.</summary>
    internal void SendStrike(int ball, Vec tip, Vec offset, int hint)
    {
        var aim = new Aim(tip, offset, hint, default);
        Ask(TableCommandKind.Strike, ball, aim: aim);
        _ahead = State.Turn;
        Play(MySeat, ball, aim);
    }

    /// <summary>The cue strikes, on this screen.</summary>
    private void Play(int seat, int ball, Aim aim)
    {
        _room.Options.ShotRecorder?.OnStrike(this, new StrikeInfo(seat, ball, aim.Tip, aim.Offset, aim.Hint));
        Pool.Rules = Pool.Rules with { Phase = RulesPhase.Moving };
        ShotStarted?.Invoke(seat);
        Pool.Engine.Strike(ball, aim);
        Collision?.Invoke(CollisionKind.Cue);
    }

    // ---- what the engine tells ----

    void IPoolEngineHandler.HandleContact(Contact contact, int speed)
    {
        if (CollisionSounds.Of(contact, speed) is { } kind)
        {
            Collision?.Invoke(kind);
        }
    }

    void IPoolEngineHandler.HandleIterate() => Iterated?.Invoke();

    void IPoolEngineHandler.HandleSetPosition(int index, BallPositionKind kind, Fixed x, Fixed y, Vec roll, int spin)
    {
        // The balls are drawn once they have been told of for the first time.
        if (_isTold)
        {
            BallSetPosition?.Invoke(index, kind, x, y, roll, spin);
        }
    }

    void IPoolEngineHandler.HandleStop()
    {
    }
}
