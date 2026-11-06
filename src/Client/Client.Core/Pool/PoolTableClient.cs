using System;
using System.Collections.Generic;
using System.IO;
using YPool.Client.Core.Text;
using YPool.Common.Games;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Core.Room;

/// <summary>
/// A table we are at: the table protocol and state, including the cancel/save requests, without the UI. Runs a local
/// copy of the game (<see cref="Pool"/>) so balls can be animated; the server's shot results (<c>0x9B</c>) are
/// authoritative. Drive it with <see cref="RoomClient.Tick"/>.
/// </summary>
public sealed class PoolTableClient : IPoolHandler
{
    private const int BreakPowerJitter = 10;
    private const int MaxCuePower = 120;
    private const int AvatarCount = 45;

    private readonly RoomClient _room;
    private readonly long _createdMilliseconds;
    private readonly int[] _avatars;
    private readonly ShotResult _shotResult = new();
    private bool _closed;
    private long _nextEngineTickMilliseconds;
    private long _lastAimUpdateMilliseconds;
    private int _avatarCountdown;
    private int _pendingAvatar;

    internal PoolTableClient(RoomClient room, TableInfo info)
    {
        _room = room;
        Info = info;
        var seats = info.SeatCount;
        Seats = new Player?[seats];
        _avatars = new int[seats];
        SitBegin = new bool[seats];
        Focused = new bool[seats];
        // Create and initialise the game; the state arrives in the first 'a' message.
        Pool = new PoolGame(new PoolContext());
        Pool.Initialize(info.Properties, this, seats);
        room.Options.ShotRecorder?.Attach(this);
        _createdMilliseconds = room.NowMilliseconds;
        _nextEngineTickMilliseconds = room.NowMilliseconds + 15;
        _lastAimUpdateMilliseconds = 0;
    }

    public RoomClient Room => _room;

    public TableInfo Info { get; }

    public int Number => Info.Number;

    /// <summary>The local game: ball positions, turn, groups, rules state.</summary>
    public PoolGame Pool { get; }

    public Player?[] Seats { get; }

    public IReadOnlyList<int> SeatAvatars => _avatars;

    /// <summary>Our seat, or -1 while watching.</summary>
    public int MySeat { get; private set; } = -1;

    public List<Player> Watchers { get; } = [];

    public string? Host { get; private set; }

    public bool IsHost { get; private set; }

    public int Privacy { get; private set; }

    /// <summary>Seats that pressed Start.</summary>
    public bool[] SitBegin { get; }

    /// <summary>Seats whose player has the table window focused (the original showed them greyed otherwise).</summary>
    public bool[] Focused { get; }

    public int FinishedGameCount { get; private set; }

    /// <summary>The latest cue and spin of the shooter, as relayed by the server.</summary>
    public CueState RemoteCue { get; } = new();

    public EnglishState RemoteEnglish { get; } = new();

    /// <summary>Our own cue and spin while it's our turn (sent to watchers at most every <see cref="ClientOptions.AimUpdateSeconds"/>).</summary>
    public CueState MyCue { get; private set; } = new();

    public EnglishState MyEnglish { get; private set; } = new();

    private bool _cueChanged;
    private bool _englishChanged;

    /// <summary>A shot is in progress and its result hasn't come back yet.</summary>
    public bool AwaitingShotResult { get; private set; }

    /// <summary>The shot clock is running.</summary>
    public bool ClockRunning { get; private set; }

    /// <summary>When the shot clock runs out, in the caller's clock.</summary>
    public long ClockDeadlineMilliseconds { get; private set; }

    public int ClockRemainingMilliseconds => ClockRunning ? (int)Math.Max(ClockDeadlineMilliseconds - _room.NowMilliseconds, 0) : 0;

    public bool IsRunning => Pool.Running;

    /// <summary>How many 15 ms engine steps have run (positions set during a step carry its number).</summary>
    public long EngineStep { get; private set; }

    /// <summary>When the latest engine step was due, in the caller's clock (for drawing between steps).</summary>
    public long LastEngineStepMilliseconds { get; private set; }

    /// <summary>The engine's step length in milliseconds.</summary>
    public const int EngineStepMilliseconds = 15;

    public bool IsMyTurn => MySeat >= 0 && Pool.IsSameTurn(MySeat);

    public bool CanStart => _room.NowMilliseconds >= Info.StartTimeMilliseconds && Pool.AllSeatsStarted() && MySeat >= 0;

    // ---- events for the UI ----

    /// <summary>Table text: chat lines, joins and leaves, rating changes. The flag is true for system (blue) text.</summary>
    public event Action<string, bool>? Log;

    /// <summary>Table chat (also logged).</summary>
    public event Action<Player, string>? Chat;

    public event Action? SeatsChanged;
    public event Action<string>? HostChanged;
    public event Action<int>? PrivacyChanged;
    public event Action? Invited;
    public event Action<int, bool>? FocusChanged;
    public event Action? SitBeginChanged;

    /// <summary>The whole game state was (re)loaded.</summary>
    public event Action? StateLoaded;

    public event Action? GameStarted;

    /// <summary>The game ended; per-seat result bytes (1 won, 2 lost).</summary>
    public event Action<ByteArrayData>? GameOver;

    /// <summary>It's this seat's shot; the flag is "ball in hand".</summary>
    public event Action<int, bool>? TurnChanged;

    /// <summary>A strike started (seat).</summary>
    public event Action<int>? ShotStarted;

    /// <summary>A ball moved: index, kind (0 reset, 1 moved, 2 pocketed, 3 stopped), x, y (16.16).</summary>
    public event Action<int, BallPositionKind, Fixed, Fixed>? BallMoved;

    // Fine-grained events for the table window, one per table message handler (raised after
    // the state here is updated).

    /// <summary>
    /// A ball was placed, with everything: index, kind, x, y, roll and spin (the sprites draw the rotation).
    /// </summary>
    public event Action<int, BallPositionKind, Fixed, Fixed, YIVector?, Vel?>? BallSetPosition;

    /// <summary>The game began running.</summary>
    public event Action? Started;

    /// <summary>The game stopped (data: the result, if any).</summary>
    public event Action<IWireSerializable?>? Stopped;

    public event Action<bool>? StatusUpdated;

    /// <summary>The shot clock (re)started with this many milliseconds.</summary>
    public event Action<int>? ClockStarted;

    /// <summary>Someone sat down: seat, avatar, player (null if not in the room).</summary>
    public event Action<int, int, Player?>? Sat;

    public event Action<int>? Stood;

    /// <summary>A seated player changed avatar: seat, avatar.</summary>
    public event Action<int, int>? SeatAvatarChanged;

    /// <summary>Table message <c>'1'</c> (already prefixed with "*** ").</summary>
    public event Action<string>? TableMessage;

    /// <summary>The whole game state arrived (after <c>Pool.Refresh</c>).</summary>
    public event Action? StateUpdated;

    /// <summary>The game was set running.</summary>
    public event Action? Begun;

    /// <summary>A collision for sound effects: 0 hard ball hit, 1 soft, 2 cushion, 3 cue strike, 4 pocket.</summary>
    public event Action<CollisionKind>? Collision;

    /// <summary>The balls stopped; the local view of the shot (the server's arrives as the authoritative result).</summary>
    public event Action<ShotResult>? BallsStopped;

    /// <summary>The engine advanced (redraw).</summary>
    public event Action? Iterated;

    public event Action<int>? CueChanged;
    public event Action<int>? EnglishChanged;

    /// <summary>The seat must pick solids or stripes.</summary>
    public event Action<int>? ChooseGroup;

    /// <summary>Groups were assigned; seat 0's group.</summary>
    public event Action<BallGroup>? GroupsAssigned;

    public event Action<int>? PocketCalled;
    public event Action<PoolBall>? BallPlaced;
    public event Action? TableReset;

    /// <summary>The shooter ran out of time.</summary>
    public event Action? TurnTimeElapsed;

    /// <summary>A player asked to cancel the game: seat, and whether to save it.</summary>
    public event Action<int, bool>? CancelRequested;

    /// <summary>
    /// Every cancel request as received (seat, save), before the logging and filtering that
    /// <see cref="Log"/> and <see cref="CancelRequested"/> do.
    /// </summary>
    public event Action<int, bool>? CancelRequestReceived;

    /// <summary>
    /// Leave the table when a cancel we asked for went through (true; a UI that runs the original's exit checks
    /// itself sets this false).
    /// </summary>
    public bool LeaveOnCancel { get; set; } = true;

    /// <summary>The game was cancelled (saved?, by whom).</summary>
    public event Action<bool, string>? GameCancelled;

    /// <summary>Shot clock update (milliseconds left).</summary>
    public event Action<int>? ClockTick;

    // ---- incoming ----

    internal void OnCreated() => SeatsChanged?.Invoke();

    internal void OnPlayerJoined(Player player)
    {
        if (!Watchers.Contains(player))
        {
            Watchers.Add(player);
        }

        Log?.Invoke($"{player.Caption}{_room.Text(TextId.HasJoinedTheTable, " joined the table.")}", true);
    }

    internal void OnPlayerLeft(Player player)
    {
        Watchers.Remove(player);
        Log?.Invoke($"{player.Caption}{_room.Text(TextId.HasLeftTheTable, " left the table.")}", true);
    }

    internal void OnPlayerChanged(Player player)
    {
    }

    internal void OnPrivacyChanged(int privacy)
    {
        Privacy = privacy;
        PrivacyChanged?.Invoke(privacy);
    }

    internal void OnInvited() => Invited?.Invoke();

    /// <summary>A table message (its id and table number already read).</summary>
    internal void Handle(ServerMessageId id, WireReader input)
    {
        if (_closed)
        {
            return;
        }

        switch (id)
        {
            // Pool table messages
            case ServerMessageId.Cue:
                int cueSeat = input.ReadByte();
                RemoteCue.Read(input);
                Pool.DoUpdateCue(cueSeat);
                break;
            case ServerMessageId.English:
                int englishSeat = input.ReadByte();
                RemoteEnglish.Read(input);
                Pool.DoUpdateEnglish(englishSeat);
                break;
            case ServerMessageId.Reset:
                Pool.ActionReset(input.ReadByte());
                _room.Options.ShotRecorder?.OnBallPlaced(this, -1);
                break;
            case ServerMessageId.GroupSelected:
                Pool.SelectGroup(Pool.Turn, (BallGroup)input.ReadInt());
                break;
            case ServerMessageId.PocketCalled:
                Pool.DoSetSlot(Pool.Turn, input.ReadInt());
                break;
            case ServerMessageId.BallPlaced:
                var ball = input.ReadInt();
                var x = Fixed.FromRaw(input.ReadInt());
                var y = Fixed.FromRaw(input.ReadInt());
                Pool.DoUpdatePlacedBall(Pool.Turn, ball, x, y);
                _room.Options.ShotRecorder?.OnBallPlaced(this, ball);
                break;
            case ServerMessageId.Strike:
                int seat = input.ReadByte();
                var index = input.ReadInt();
                int hintBall = input.ReadByte();
                var cueTip = ReadPoint(input);
                var englishOffset = ReadPoint(input);
                var firstContact = ReadPoint(input);

                // Our own strike was already played when we sent it.
                if (seat != MySeat)
                {
                    Pool.DoStrike(seat, index, cueTip, englishOffset, firstContact, hintBall);
                }

                break;
            case ServerMessageId.TimeExpired:
                _shotResult.Reset();
                _shotResult.Read(input);
                Pool.DoNotifyTimeElapsed(_shotResult);
                break;
            case ServerMessageId.ShotResult:
                AwaitingShotResult = false;
                _shotResult.Reset();
                _shotResult.Read(input);
                var serverOutcome = _room.Options.ShotRecorder is not null ? ShotOutcome.From(_shotResult) : null;
                Pool.DoNotifyTStat(_shotResult, false);

                if (serverOutcome is not null)
                {
                    _room.Options.ShotRecorder!.OnServerResult(this, serverOutcome);
                }

                break;

            // Cancel/save requests
            case ServerMessageId.CancelRequested:
                int requester = input.ReadByte();
                var save = input.ReadBoolean();
                CancelRequestReceived?.Invoke(requester, save);
                Log?.Invoke(save ? _room.Text(TextId.SaveRequested, "A player asked to save and cancel the game.")
                    : _room.Text(TextId.CancelRequested, "A player asked to cancel the game."), true);

                if (MySeat >= 0 && requester != MySeat)
                {
                    CancelRequested?.Invoke(requester, save);
                }

                break;

            // Game table messages
            case ServerMessageId.TableChat:
                var speaker = _room.Players.GetValueOrDefault(input.ReadString());
                var text = input.ReadString();

                if (speaker is not null && !_room.IsIgnored(speaker.Name))
                {
                    Chat?.Invoke(speaker, text);
                    Log?.Invoke($"{speaker.Caption}: {text}", false);
                }

                break;
            case ServerMessageId.Resigned:
                Pool.DoResign(input.ReadByte());
                break;
            case ServerMessageId.Cancelled:
                var saved = input.ReadBoolean();
                var name = input.ReadString();
                Pool.DoStop();

                if (name.Length > 0)
                {
                    Log?.Invoke($"{_room.Text(TextId.GameEndedPrefix, "The game was cancelled")}"
                        + $"{(saved ? _room.Text(TextId.GameSaved, " and saved.") : _room.Text(TextId.GameCanceled, "."))}", true);
                }

                GameCancelled?.Invoke(saved, name);

                if (name == _room.MyName && LeaveOnCancel)
                {
                    Leave();
                }

                break;
            case ServerMessageId.SitBegin:
                int begin = input.ReadByte();

                if (begin == -1)
                {
                    Array.Clear(SitBegin);
                }
                else if (begin >= 0 && begin < SitBegin.Length)
                {
                    SitBegin[begin] = true;
                }

                SitBeginChanged?.Invoke();
                break;

            // Basic table messages
            case ServerMessageId.GameState:
                _room.Options.ShotRecorder?.OnStateReloaded(this);
                Pool.Read(input);
                FinishedGameCount = input.ReadInt();
                Pool.Refresh();
                StateUpdated?.Invoke();
                break;
            case ServerMessageId.Begin:
                Pool.SetRunning(true);
                Begun?.Invoke();
                break;
            case ServerMessageId.Stood:
                DoStand(input.ReadByte());
                break;
            case ServerMessageId.Sat:
                int sitSeat = input.ReadByte();
                int avatar = input.ReadByte();
                var sitter = _room.Players.GetValueOrDefault(input.ReadString());
                DoSit(sitSeat, avatar, sitter);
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
            case ServerMessageId.Host:
                Host = input.ReadString();
                IsHost = Host == _room.MyName;

                if (IsHost)
                {
                    Log?.Invoke(_room.Text(TextId.YouAreHost, "You are now the host of this table."), true);
                }

                HostChanged?.Invoke(Host);
                break;
            case ServerMessageId.SeatAvatar:
                int avatarSeat = input.ReadByte();
                int newAvatar = input.ReadByte();

                if (avatarSeat >= 0 && avatarSeat < _avatars.Length)
                {
                    _avatars[avatarSeat] = newAvatar;
                    SeatsChanged?.Invoke();
                    SeatAvatarChanged?.Invoke(avatarSeat, newAvatar);
                }

                break;
            default:
                throw new InvalidDataException($"Unexpected table message: {id}");
        }
    }

    private static YIPoint ReadPoint(WireReader input)
    {
        var x = Fixed.FromRaw(input.ReadInt());

        return new YIPoint(x, Fixed.FromRaw(input.ReadInt()));
    }

    private void DoSit(int seat, int avatar, Player? player)
    {
        if (seat < 0 || seat >= Seats.Length)
        {
            return;
        }

        Seats[seat] = player;
        _avatars[seat] = avatar;
        Pool.SetSeatStarted(seat, true);

        if (player is not null && player.Name == _room.MyName)
        {
            MySeat = seat;
            _pendingAvatar = avatar;
        }

        SeatsChanged?.Invoke();
        Sat?.Invoke(seat, avatar, player);
    }

    private void DoStand(int seat)
    {
        if (seat < 0 || seat >= Seats.Length)
        {
            return;
        }

        Seats[seat] = null;
        Pool.SetSeatStarted(seat, false);

        if (seat == MySeat)
        {
            MySeat = -1;
        }

        SeatsChanged?.Invoke();
        Stood?.Invoke(seat);
    }

    internal void Close()
    {
        _closed = true;
        _room.Options.ShotRecorder?.OnStateReloaded(this);
        _room.Options.ShotRecorder?.Detach(this);
        Pool.BeforeStrike = null;
        Pool.Close();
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

        while (_nextEngineTickMilliseconds <= nowMilliseconds && burst++ < 200)
        {
            EngineStep++;
            LastEngineStepMilliseconds = _nextEngineTickMilliseconds;
            Pool.Engine.HandleTimer(15);
            _nextEngineTickMilliseconds += 15;

            if (_closed)
            {
                return;
            }
        }

        if (_nextEngineTickMilliseconds <= nowMilliseconds)
        {
            _nextEngineTickMilliseconds = nowMilliseconds + 15;
        }

        // Relay our aim at most once per AimUpdateSeconds.
        var elapsed = nowMilliseconds - _createdMilliseconds;

        if (IsMyTurn && Pool.Phase == GamePhase.Aiming && elapsed - _lastAimUpdateMilliseconds >= _room.Options.AimUpdateSeconds * 1000L)
        {
            FlushAim();
            _lastAimUpdateMilliseconds = elapsed;
        }

        // The avatar change debounce and the shot clock.
        if (_avatarCountdown > 0 && --_avatarCountdown == 0)
        {
            _room.ChangeAvatar(_pendingAvatar);
        }

        if (ClockRunning && Pool.Running)
        {
            var left = (int)(ClockDeadlineMilliseconds - nowMilliseconds);
            OnClock(Math.Max(left, 0));

            if (left <= 0)
            {
                // (The original told the server, which ignored it.)
                ClockRunning = false;
            }
        }
    }

    /// <summary>
    /// Sends a pending aim change now if the throttle would (our turn, aiming). For replaying recordings, where
    /// the original client's timer bursts can't be reproduced.
    /// </summary>
    internal void FlushAimNow()
    {
        if (IsMyTurn && Pool.Phase == GamePhase.Aiming)
        {
            FlushAim();
        }
    }

    private void FlushAim()
    {
        if (_cueChanged)
        {
            Send(MyCue.ToMessage(Number));
            _cueChanged = false;
        }

        if (_englishChanged)
        {
            Send(MyEnglish.ToMessage(Number));
            _englishChanged = false;
        }
    }

    // The shot clock ticked: when it runs out on our turn while aiming with a move timer, tell the server.
    private void OnClock(int remainingMilliseconds)
    {
        ClockTick?.Invoke(remainingMilliseconds);

        if (remainingMilliseconds == 0 && Pool.Phase == GamePhase.Aiming && Pool.UseInitialTimePerMove() && IsMyTurn)
        {
            Send(new ClientMessage.TimeExpired(Number));
        }
    }

    // ---- commands ----

    private void Send(ClientMessage message)
    {
        if (_closed)
        {
            return;
        }

        _room.Send(message);
    }

    // The table window's commands, as the original's command characters (and their arguments as bytes).

    /// <summary>A table command without arguments.</summary>
    public void SendCommand(char command) => Send(command switch
    {
        // As in the original: the window sends '0' when it gains focus and '1' when it loses it, and the server
        // reads '1' as focused.
        '0' => new ClientMessage.Focus(Number, false),
        '1' => new ClientMessage.Focus(Number, true),
        'A' => new ClientMessage.Robot(Number),
        'B' => new ClientMessage.StartGame(Number),
        'D' => new ClientMessage.Stand(Number),
        _ => throw new ArgumentOutOfRangeException(nameof(command), command, "not a table command"),
    });

    public void SendCommand(char command, byte argument) => Send(command switch
    {
        '!' => new ClientMessage.CancelRequest(Number, argument != 0),
        'T' => new ClientMessage.Sit(Number, (sbyte)argument),
        '{' => new ClientMessage.Resign(Number, (sbyte)argument),
        '%' => new ClientMessage.Privacy(Number, (sbyte)argument),
        _ => throw new ArgumentOutOfRangeException(nameof(command), command, "not a table command with one argument"),
    });

    public void SendCommand(char command, byte firstArgument, byte secondArgument) => Send(command switch
    {
        'X' => new ClientMessage.CancelResponse(Number, firstArgument != 0, secondArgument != 0),
        _ => throw new ArgumentOutOfRangeException(nameof(command), command, "not a table command with two arguments"),
    });

    public void SendCommand(char command, string argument) => Send(command switch
    {
        'C' => new ClientMessage.TableChat(Number, argument),
        'Q' => new ClientMessage.Boot(Number, argument),
        '^' => new ClientMessage.Invite(Number, argument),
        _ => throw new ArgumentOutOfRangeException(nameof(command), command, "not a table command with text"),
    });

    public void Sit(int seat) => Send(new ClientMessage.Sit(Number, (sbyte)seat));

    /// <summary>Stands up from our seat; the cancel/forfeit prompts are the UI's job.</summary>
    public void Stand() => Send(new ClientMessage.Stand(Number));

    public void StartGame() => Send(new ClientMessage.StartGame(Number));

    public void SendChat(string text) => Send(new ClientMessage.TableChat(Number, text));

    public void Resign() => Send(new ClientMessage.Resign(Number, (sbyte)MySeat));

    /// <summary>0 public, 1 protected, 2 private (host only).</summary>
    public void SetPrivacy(int privacy) => Send(new ClientMessage.Privacy(Number, (sbyte)privacy));

    public void Invite(string name) => _room.Invite(Number, name);

    public void Boot(string name) => _room.Boot(Number, name);

    /// <summary>The table window gained or lost focus.</summary>
    public void SetFocus(bool focused) => Send(new ClientMessage.Focus(Number, focused));

    /// <summary>Ask the other player to cancel the game (optionally saving it).</summary>
    public void RequestCancel(bool save) => Send(new ClientMessage.CancelRequest(Number, save));

    /// <summary>Answer a cancel request.</summary>
    public void AnswerCancel(bool accept, bool save) => Send(new ClientMessage.CancelResponse(Number, accept, save));

    public void Leave() => _room.LeaveTable(Number);

    /// <summary>The avatar arrows at the seat: changes are sent after ~8 s without another click.</summary>
    public void CycleAvatar(bool previous)
    {
        if (MySeat < 0)
        {
            return;
        }

        _pendingAvatar = previous ? (_pendingAvatar - 1 + AvatarCount) % AvatarCount : (_pendingAvatar + 1) % AvatarCount;
        _avatarCountdown = 533;
        _avatars[MySeat] = _pendingAvatar;
        SeatsChanged?.Invoke();
    }

    /// <summary>Training tables: put the balls back (only while a game runs).</summary>
    public void Reset()
    {
        if (Pool.Running)
        {
            Send(new ClientMessage.Reset(Number));
        }
    }

    /// <summary>Our cue moved (sent to watchers on the next aim update).</summary>
    public void SetCue(CueState cue)
    {
        MyCue = cue.Clone();
        _cueChanged = true;
    }

    public void SetEnglish(EnglishState english)
    {
        MyEnglish = english.Clone();
        _englishChanged = true;
    }

    /// <summary>Ball in hand: move <paramref name="ball"/> to (x, y) (16.16).</summary>
    public void PlaceBall(int ball, int x, int y)
    {
        if (IsMyTurn && Pool.Running && Pool.Phase == GamePhase.Aiming)
        {
            Send(new ClientMessage.PlaceBall(Number, ball, x, y));
        }
    }

    /// <summary>Call the pocket for the 8.</summary>
    public void CallPocket(int pocket)
    {
        if (IsMyTurn && Pool.Running && Pool.Phase == GamePhase.Aiming && Pool.SelectedSlotIndex != -1)
        {
            Send(new ClientMessage.CallPocket(Number, pocket));
        }
    }

    /// <summary>
    /// Pick our group after an open-table pot, as we see it (swapped for seat 1,
    /// because the server's group is seat 0's).
    /// </summary>
    public void ChooseMyGroup(BallGroup group)
    {
        if (!IsMyTurn || Pool.Phase != GamePhase.ChoosingGroup)
        {
            return;
        }

        if (MySeat == 1)
        {
            group = group == BallGroup.Solids ? BallGroup.Stripes : BallGroup.Solids;
        }

        Send(new ClientMessage.SelectGroup(Number, (int)group));
    }

    /// <summary>
    /// Takes our shot as the UI aimed it: snaps the predicted contact ball,
    /// and on the opening break applies the power jitter and the 1.4× boost, then sends and plays it.
    /// </summary>
    public bool Strike(ShotRequest shot)
    {
        if (!IsMyTurn || !Pool.Running || Pool.Phase != GamePhase.Aiming)
        {
            return false;
        }

        var selected = Pool.GetBall(shot.BallIndex);
        YIPoint cueTip = new(shot.CueTip.X, shot.CueTip.Y);
        var hintBall = ResolveCollisionHint(shot.BallIndex, shot.FirstContact, shot.HintBall);

        if (Pool.IsOpeningBreakShot(selected, hintBall))
        {
            cueTip = ApplyBreakPowerJitter(selected, cueTip, shot.Power);
            cueTip = BuildOpeningBreakCueTip(selected, cueTip);
        }

        PendingShotRequest = shot;

        try
        {
            SendStrike(shot.BallIndex, cueTip, new YIPoint(shot.EnglishOffset.X, shot.EnglishOffset.Y),
                new YIPoint(shot.FirstContact.X, shot.FirstContact.Y), hintBall);
        }
        finally
        {
            PendingShotRequest = null;
        }

        return true;
    }

    /// <summary>Sends and plays a strike exactly as given.</summary>
    public void SendStrike(int index, YIPoint cueTip, YIPoint englishOffset, YIPoint firstContact, int hintBall)
    {
        Send(new ClientMessage.Strike(Number, index, (sbyte)hintBall, cueTip.X.Raw, cueTip.Y.Raw, englishOffset.X.Raw, englishOffset.Y.Raw, firstContact.X.Raw,
            firstContact.Y.Raw));
        Pool.Engine.Active = false;
        Pool.DoStrike(MySeat, index, cueTip, englishOffset, firstContact, hintBall);
        Pool.Engine.ResetLog();
        Pool.Engine.Active = true;
    }

    private int ResolveCollisionHint(int cueBallIndex, YIPoint? firstContact, int hintBall)
    {
        if (hintBall == -1 || firstContact is null || firstContact.X == Fixed.Zero)
        {
            return hintBall;
        }

        var nearestBall = hintBall;
        var nearestDistance = Fixed.MaxValue;

        foreach (var ball in Pool.Balls)
        {
            if (ball.Index == cueBallIndex || ball.InSlot)
            {
                continue;
            }

            var distance = ball.Distance(firstContact);

            if (distance >= Fixed.FromInt(21) || distance >= nearestDistance)
            {
                continue;
            }

            nearestDistance = distance;
            nearestBall = ball.Index;
        }

        return nearestBall;
    }

    private static YIPoint BuildOpeningBreakCueTip(PoolBall selected, YIPoint cueTip)
    {
        var pullback = new YIVector(selected, cueTip);
        pullback.Multiply(Fixed.FromFloat(1.4f));
        var boosted = selected.NewCopy();
        boosted.Add(pullback);

        return boosted;
    }

    private YIPoint ApplyBreakPowerJitter(PoolBall selected, YIPoint cueTip, int power)
    {
        if (power <= 0)
        {
            return cueTip;
        }

        var next = _room.Options.NextRandom;
        var adjusted = power >= MaxCuePower
            ? power - next(BreakPowerJitter + 1)
            : Math.Max(0, Math.Min(MaxCuePower, power + next(BreakPowerJitter * 2 + 1) - BreakPowerJitter));

        if (adjusted == power)
        {
            return cueTip;
        }

        var pullback = new YIVector(selected, cueTip);
        pullback.Multiply(Fixed.FromFloat(adjusted / (float)power));
        var result = selected.NewCopy();
        result.Add(pullback);

        return result;
    }

    // ---- IGameHandler / IPoolHandler ----

    public void HandleStart() => Started?.Invoke();

    public void HandleStartTick(int timeMs)
    {
        ClockDeadlineMilliseconds = _room.NowMilliseconds + timeMs;
        ClockRunning = true;
        ClockStarted?.Invoke(timeMs);
    }

    public void HandleStop(IWireSerializable? data)
    {
        FinishedGameCount++;
        Stopped?.Invoke(data);
    }

    public void HandleStopTick() => ClockRunning = false;

    public void HandleUpdateStatus(bool allSeatsStarted)
    {
        StatusUpdated?.Invoke(allSeatsStarted);
    }

    public void OnTurnTimeElapsed() => TurnTimeElapsed?.Invoke();

    public void OnGroupsAssigned(BallGroup group0) => GroupsAssigned?.Invoke(group0);

    public void HandleCollision(CollisionKind kind) => Collision?.Invoke(kind);

    public void HandleFirstContact(PoolBall ball)
    {
    }

    public void HandleIterate() => Iterated?.Invoke();

    public void HandleSetPosition(int index, BallPositionKind kind, Fixed x, Fixed y, YIVector? roll, Vel? spin)
    {
        BallMoved?.Invoke(index, kind, x, y);
        BallSetPosition?.Invoke(index, kind, x, y, roll, spin);
    }

    /// <summary>The balls settled. (The original reported its view of the shot here; the server trusted its own.)</summary>
    public void HandleShiftFromIntersect()
    {
    }

    /// <summary>
    /// The balls on the table stopped (pocketed balls may still be rolling along the rail). This is the moment
    /// the server takes its shot result; <see cref="BallsStopped"/> passes the local result at that moment.
    /// </summary>
    public void HandleStopMoving()
    {
        var result = Pool.BuildShotResult();
        _room.Options.ShotRecorder?.OnStopped(this, result);
        BallsStopped?.Invoke(result);
    }

    /// <summary>The shot being sent by <see cref="Strike"/> (for the shot recorder), else null.</summary>
    internal ShotRequest? PendingShotRequest { get; private set; }

    public void HandleUpdateCue(int turn) => CueChanged?.Invoke(turn);

    public void HandleUpdateEnglish(int turn) => EnglishChanged?.Invoke(turn);

    public void OnChooseGroup(int turn) => ChooseGroup?.Invoke(turn);

    public void LogState(string message)
    {
    }

    public void OnGameOver(IWireSerializable result)
    {
        if (result is ByteArrayData bytes)
        {
            GameOver?.Invoke(bytes);
        }

        // Automatic (bot practice) tables start the next game straight away.
        if (Pool.Automatic)
        {
            StartGame();
        }
    }

    public void OnBallPlaced(PoolBall ball) => BallPlaced?.Invoke(ball);

    public void OnStateLoaded() => StateLoaded?.Invoke();

    public void OnGameStarted() => GameStarted?.Invoke();

    public void OnPocketSelected(int pocket) => PocketCalled?.Invoke(pocket);

    public void OnTableReset() => TableReset?.Invoke();

    /// <summary>"X" past the seat count, "????" for an empty seat.</summary>
    public string? GetSeatName(int seat) => seat >= Seats.Length ? "X" : Seats[seat]?.Caption ?? "????";

    public void OnStrike(int turn)
    {
        AwaitingShotResult = true;
        ShotStarted?.Invoke(turn);
    }

    /// <summary>A new shot; restarts the shot clock (3 minutes without a timer or with ball in hand).</summary>
    public void OnTurnChanged(int turn, bool ballInHand)
    {
        TurnChanged?.Invoke(turn, ballInHand);

        if (Pool.Training)
        {
            return;
        }

        var seconds = Pool.InitialTimePerMove;

        if (seconds > 0)
        {
            HandleStartTick((Pool.InitialAimState ? 180 : seconds) * 1000);
        }
        else
        {
            HandleStartTick(180_000);
        }
    }
}
