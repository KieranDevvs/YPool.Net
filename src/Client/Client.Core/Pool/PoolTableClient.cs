using System;
using System.Collections.Generic;
using System.IO;
using YPool.Common.Games;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Core.Room;

/// <summary>
/// A table we are at: the protocol and state of the Java <c>YahooTable</c> / <c>YahooGamesTable</c> /
/// <c>y.po.YahooPoolTable</c> and its <c>SaveCancel</c> listener, without the UI. Runs a local copy of the game
/// (<see cref="Pool"/>) so balls can be animated; the server's shot results (<c>0x9B</c>) are authoritative.
/// Drive it with <see cref="RoomClient.Tick"/>.
/// </summary>
public sealed class PoolTableClient : IPoolHandler
{
    // Table commands (low byte of the Java '\uFFxx' chars, as signed bytes).
    private const int CueCommand = unchecked((sbyte)0x80);
    private const int EnglishCommand = unchecked((sbyte)0x81);
    private const int StrikeCommand = unchecked((sbyte)0x82);
    private const int ResetCommand = unchecked((sbyte)0x83);
    private const int ShotResultReport = unchecked((sbyte)0x85);
    private const int SelectTypeEcho = unchecked((sbyte)0x86);
    private const int SetSlotEcho = unchecked((sbyte)0x8D);
    private const int SetSlotRequest = unchecked((sbyte)0x8E);
    private const int Ignored8F = unchecked((sbyte)0x8F);
    private const int TimeEmptyEcho = unchecked((sbyte)0x90);
    private const int TimeEmptyRequest = unchecked((sbyte)0x91);
    private const int SelectTypeRequest = unchecked((sbyte)0x95);
    private const int ChangeTime = unchecked((sbyte)0x97);
    private const int PlaceBallCommand = unchecked((sbyte)0x9A);
    private const int ShotResultCommand = unchecked((sbyte)0x9B);
    private const int PrecisionReport = unchecked((sbyte)0x9F);
    private const int IgnoredA0 = unchecked((sbyte)0xA0);
    private const int IgnoredA1 = unchecked((sbyte)0xA1);
    private const int IgnoredA2 = unchecked((sbyte)0xA2);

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
    private long _deltaTime;

    internal PoolTableClient(RoomClient room, TableInfo info)
    {
        _room = room;
        Info = info;
        var seats = info.SeatCount;
        Seats = new Player?[seats];
        _avatars = new int[seats];
        SitBegin = new bool[seats];
        Focused = new bool[seats];
        // Java CustomTableOptions.makeGame: create and initialise; the state arrives in the first 'a' message.
        Pool = new PoolGame(new PoolContext());
        Pool.Initialize(info.Properties, this, seats);
        room.Options.ShotRecorder?.Attach(this);
        _createdMilliseconds = room.NowMilliseconds;
        _nextEngineTickMilliseconds = room.NowMilliseconds + 15;
        _lastAimUpdateMilliseconds = 0;
        // Java YahooPoolTable.createArea sends its numeric self-test; the servers only read and discard it.
        Send(message => message.Byte(PrecisionReport).Text(room.Options.PrecisionReport ?? DefaultPrecisionReport()));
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

    /// <summary>Seats that pressed Start (Java <c>sitBegin</c>).</summary>
    public bool[] SitBegin { get; }

    /// <summary>Seats whose player has the table window focused (Java showed them greyed otherwise).</summary>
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

    /// <summary>A shot is in progress and its result hasn't come back yet (Java <c>ypt_E</c>).</summary>
    public bool AwaitingShotResult { get; private set; }

    /// <summary>The shot clock is running (Java <c>ticking</c>).</summary>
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

    // Fine-grained events for the table window, one per Java YahooTable / YahooGamesTable handler (raised after
    // the state here is updated).

    /// <summary>Java <c>handleSetPos</c> with everything: index, kind, x, y, roll and spin (the sprites draw the rotation).</summary>
    public event Action<int, BallPositionKind, Fixed, Fixed, YIVector?, Vel?>? BallSetPosition;

    /// <summary>Java <c>handleStart</c>: the game began running.</summary>
    public event Action? Started;

    /// <summary>Java <c>handleStop</c>: the game stopped (data: the result, if any).</summary>
    public event Action<IWireSerializable?>? Stopped;

    /// <summary>Java <c>handleUpdateStatus</c>.</summary>
    public event Action<bool>? StatusUpdated;

    /// <summary>Java <c>handleStartTick</c>: the shot clock (re)started with this many milliseconds.</summary>
    public event Action<int>? ClockStarted;

    /// <summary>Java <c>doSit</c>: seat, avatar, player (null if not in the room).</summary>
    public event Action<int, int, Player?>? Sat;

    /// <summary>Java <c>doStand</c>.</summary>
    public event Action<int>? Stood;

    /// <summary>Java <c>doChangeAvatar</c>: seat, avatar.</summary>
    public event Action<int, int>? SeatAvatarChanged;

    /// <summary>Java <c>doVoice</c>: name, voice on.</summary>
    public event Action<string, bool>? Voice;

    /// <summary>Java table message <c>'1'</c> (already prefixed with "*** ").</summary>
    public event Action<string>? TableMessage;

    /// <summary>Java <c>doUpdate</c>: the whole game state arrived (after <c>Pool.Refresh</c>).</summary>
    public event Action? StateUpdated;

    /// <summary>Java <c>'b'</c>: the game was set running.</summary>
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
    /// Java <c>SaveCancel.handleParseData('=')</c>: every cancel request as received (seat, save), before the
    /// logging and filtering that <see cref="Log"/> and <see cref="CancelRequested"/> do.
    /// </summary>
    public event Action<int, bool>? CancelRequestReceived;

    /// <summary>
    /// Leave the table when a cancel we asked for went through (true; a UI that runs Java's <c>exit()</c> checks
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

        Log?.Invoke($"{player.Caption}{_room.Text(0x6650009f, " joined the table.")}", true);
    }

    internal void OnPlayerLeft(Player player)
    {
        Watchers.Remove(player);
        Log?.Invoke($"{player.Caption}{_room.Text(0x665000a2, " left the table.")}", true);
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

    internal void ParseData(int command, WireReader input)
    {
        if (_closed)
        {
            return;
        }

        switch (command)
        {
            // y.po.YahooPoolTable
            case CueCommand:
                int cueSeat = input.ReadByte();
                RemoteCue.Read(input);
                Pool.DoUpdateCue(cueSeat);
                break;
            case Ignored8F:
                break;
            case EnglishCommand:
                int englishSeat = input.ReadByte();
                RemoteEnglish.Read(input);
                Pool.DoUpdateEnglish(englishSeat);
                break;
            case ResetCommand:
                Pool.ActionReset(input.ReadByte());
                _room.Options.ShotRecorder?.OnBallPlaced(this, -1);
                break;
            case SelectTypeEcho:
                Pool.SelectGroup(Pool.Turn, (BallGroup)input.ReadInt());
                break;
            case SetSlotEcho:
                Pool.DoSetSlot(Pool.Turn, input.ReadInt());
                break;
            case PlaceBallCommand:
                var ball = input.ReadInt();
                var x = Fixed.FromRaw(input.ReadInt());
                var y = Fixed.FromRaw(input.ReadInt());
                Pool.DoUpdatePlacedBall(Pool.Turn, ball, x, y);
                _room.Options.ShotRecorder?.OnBallPlaced(this, ball);
                break;
            case StrikeCommand:
                int seat = input.ReadByte();
                var index = input.ReadInt();
                int hintBall = input.ReadByte();
                var cueTip = new YIPoint();
                var englishOffset = new YIPoint();
                var firstContact = new YIPoint();

                cueTip.Read(input);
                englishOffset.Read(input);
                firstContact.Read(input);

                // Our own strike was already played when we sent it.
                if (seat != MySeat)
                {
                    Pool.DoStrike(seat, index, cueTip, englishOffset, firstContact, hintBall);
                }

                break;
            case TimeEmptyEcho:
                _shotResult.Reset();
                _shotResult.Read(input);
                Pool.DoNotifyTimeElapsed(_shotResult);
                break;
            case ShotResultCommand:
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
            case ChangeTime:
                var milliseconds = input.ReadInt();

                if (Pool.Running)
                {
                    HandleStartTick(milliseconds);
                }

                break;
            case IgnoredA0:
            case IgnoredA1:
                input.ReadInt();
                break;
            case IgnoredA2:
                input.ReadInt();
                input.ReadInt();
                break;

            // y.ycontrols.SaveCancel
            case '=':
                int requester = input.ReadByte();
                var save = input.ReadBoolean();
                CancelRequestReceived?.Invoke(requester, save);
                Log?.Invoke(save ? _room.Text(0x6650008f, "A player asked to save and cancel the game.")
                    : _room.Text(0x665000ab, "A player asked to cancel the game."), true);

                if (MySeat >= 0 && requester != MySeat)
                {
                    CancelRequested?.Invoke(requester, save);
                }

                break;

            // y.yutils.YahooGamesTable
            case 'c':
                var speaker = _room.Players.GetValueOrDefault(input.ReadString());
                var text = input.ReadString();

                if (speaker is not null && !_room.IsIgnored(speaker.Name))
                {
                    Chat?.Invoke(speaker, text);
                    Log?.Invoke($"{speaker.Caption}: {text}", false);
                }

                break;
            case '[':
                Pool.DoResign(input.ReadByte());
                break;
            case 'x':
                var saved = input.ReadBoolean();
                var name = input.ReadString();
                Pool.DoStop();

                if (name.Length > 0)
                {
                    Log?.Invoke($"{_room.Text(0x665000b5, "The game was cancelled")}"
                        + $"{(saved ? _room.Text(0x665000b6, " and saved.") : _room.Text(0x66500096, "."))}", true);
                }

                GameCancelled?.Invoke(saved, name);

                if (name == _room.MyName && LeaveOnCancel)
                {
                    Leave();
                }

                break;
            case '6':
                Pool.Stop();
                break;
            case '9':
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

            // y.yutils.YahooTable
            case 'a':
                _room.Options.ShotRecorder?.OnStateReloaded(this);
                Pool.Read(input);
                FinishedGameCount = input.ReadInt();

                if (input.ReadBoolean())
                {
                    SkipGameHistory(input);
                }

                Pool.Refresh();
                ClockDeadlineMilliseconds -= _deltaTime;
                StateUpdated?.Invoke();
                break;
            case 'b':
                Pool.SetRunning(true);
                Begun?.Invoke();
                break;
            case 'd':
                DoStand(input.ReadByte());
                break;
            case 't':
                int sitSeat = input.ReadByte();
                int avatar = input.ReadByte();
                var sitter = _room.Players.GetValueOrDefault(input.ReadString());
                DoSit(sitSeat, avatar, sitter);
                break;
            case '0':
                _deltaTime = input.ReadLong();
                break;
            case '1':
                var message = $"*** {input.ReadString()}";
                Log?.Invoke(message, true);
                TableMessage?.Invoke(message);
                break;
            case '2':
                int focusSeat = input.ReadByte();
                var focused = input.ReadBoolean();

                if (focusSeat >= 0 && focusSeat < Focused.Length)
                {
                    Focused[focusSeat] = focused;
                    FocusChanged?.Invoke(focusSeat, focused);
                }

                break;
            case '4': // voice
                var voiceOn = input.ReadBoolean();
                Voice?.Invoke(input.ReadString(), voiceOn);
                break;
            case '5':
                Host = input.ReadString();
                IsHost = Host == _room.MyName;

                if (IsHost)
                {
                    Log?.Invoke(_room.Text(0x665000af, "You are now the host of this table."), true);
                }

                HostChanged?.Invoke(Host);
                break;
            case '8':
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
                throw new InvalidDataException($"YOG protocol error: {command} {(char)(command & 0xff)}");
        }
    }

    // GameHistory.read: long time, long flags, int n (or -1), n × (UTF, int, int, int), then the IOBuffer.
    private static void SkipGameHistory(WireReader input)
    {
        input.ReadLong();
        input.ReadLong();
        var count = input.ReadInt();

        for (var i = 0; i < count; i++)
        {
            input.ReadString();
            input.ReadInt();
            input.ReadInt();
            input.ReadInt();
        }

        var length = input.ReadInt();

        if (length >= 0)
        {
            input.ReadInt();
            input.ReadInt();
            input.Skip(length);
        }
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

        // The engine's 15 ms timer (Java TimerEngine runs it on a fixed schedule; after a stall it catches up).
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

        // YahooPoolTable.handleTimer: relay our aim at most once per AimUpdateSeconds.
        var elapsed = nowMilliseconds - _createdMilliseconds;

        if (IsMyTurn && Pool.Phase == GamePhase.Aiming && elapsed - _lastAimUpdateMilliseconds >= _room.Options.AimUpdateSeconds * 1000L)
        {
            FlushAim();
            _lastAimUpdateMilliseconds = elapsed;
        }

        // YahooTable.processMessages: avatar change debounce and the shot clock.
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
                ClockRunning = false;
                Send(message => message.Byte('('));
            }
        }
    }

    /// <summary>
    /// Sends a pending aim change now if the throttle would (our turn, aiming). For replaying recordings, where
    /// the Java client's timer bursts can't be reproduced.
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
            Send(message => message.Byte(CueCommand).Data(MyCue));
            _cueChanged = false;
        }

        if (_englishChanged)
        {
            Send(message => message.Byte(EnglishCommand).Data(MyEnglish));
            _englishChanged = false;
        }
    }

    // YahooPoolTable.Kd
    private void OnClock(int remainingMilliseconds)
    {
        ClockTick?.Invoke(remainingMilliseconds);

        if (remainingMilliseconds == 0 && Pool.Phase == GamePhase.Aiming && Pool.UseInitialTimePerMove() && IsMyTurn)
        {
            Send(message => message.Byte(TimeEmptyRequest).Int(Pool.TurnNumber));
        }
    }

    // ---- commands ----

    private void Send(Action<Message> body)
    {
        if (_closed)
        {
            return;
        }

        _room.Send(Number, body);
    }

    /// <summary>Java <c>YahooTable.send(char)</c>: a table command without arguments.</summary>
    public void SendCommand(char command) => Send(message => message.Byte(command));

    /// <summary>Java <c>YahooTable.send(char, byte)</c>.</summary>
    public void SendCommand(char command, byte argument) => Send(message => message.Byte(command).Byte(argument));

    /// <summary>Java <c>YahooTable.send(char, byte, byte)</c>.</summary>
    public void SendCommand(char command, byte firstArgument, byte secondArgument) => Send(message => message.Byte(command).Byte(firstArgument).Byte(secondArgument));

    /// <summary>Java <c>YahooTable.send(char, String)</c>.</summary>
    public void SendCommand(char command, string argument) => Send(message => message.Byte(command).Text(argument));

    public void Sit(int seat) => Send(message => message.Byte('T').Byte(seat));

    /// <summary>Java <c>stand</c>; the cancel/forfeit prompts are the UI's job.</summary>
    public void Stand() => Send(message => message.Byte('D'));

    public void StartGame() => Send(message => message.Byte('B'));

    public void SendChat(string text) => Send(message => message.Byte('C').Text(text));

    public void Resign() => Send(message => message.Byte('{').Byte(MySeat));

    /// <summary>0 public, 1 protected, 2 private (host only).</summary>
    public void SetPrivacy(int privacy) => Send(message => message.Byte('%').Byte(privacy));

    public void Invite(string name) => _room.Invite(Number, name);

    public void Boot(string name) => _room.Boot(Number, name);

    /// <summary>The table window gained or lost focus.</summary>
    public void SetFocus(bool focused) => Send(message => message.Byte(focused ? '1' : '0'));

    /// <summary>Ask the other player to cancel the game (optionally saving it).</summary>
    public void RequestCancel(bool save) => Send(message => message.Byte('!').Bool(save));

    /// <summary>Answer a cancel request (Java sent the two flags as bytes).</summary>
    public void AnswerCancel(bool accept, bool save) => Send(message => message.Byte('X').Byte(accept ? 1 : 0).Byte(save ? 1 : 0));

    public void Leave() => _room.LeaveTable(Number);

    /// <summary>Java avatar arrows at the seat: changes are sent after ~8 s without another click.</summary>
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
            Send(message => message.Byte(ResetCommand));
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
            Send(message => message.Byte(PlaceBallCommand).Int(ball).Int(x).Int(y));
        }
    }

    /// <summary>Call the pocket for the 8 (Java <c>setSlot</c>).</summary>
    public void CallPocket(int pocket)
    {
        if (IsMyTurn && Pool.Running && Pool.Phase == GamePhase.Aiming && Pool.SelectedSlotIndex != -1)
        {
            Send(message => message.Byte(SetSlotRequest).Int(pocket));
        }
    }

    /// <summary>
    /// Pick our group after an open-table pot, as we see it (Java <c>selectMyType</c> swaps it for seat 1,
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

        Send(message => message.Byte(SelectTypeRequest).Int((int)group));
    }

    /// <summary>
    /// Takes our shot as the UI aimed it (Java <c>YahooPoolTable.strike()</c>): snaps the predicted contact ball,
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

    /// <summary>Sends and plays a strike exactly as given (Java <c>strike(index, …)</c>).</summary>
    public void SendStrike(int index, YIPoint cueTip, YIPoint englishOffset, YIPoint firstContact, int hintBall)
    {
        Send(message => message.Byte(StrikeCommand).Int(Pool.TurnNumber).Int(index).Byte(hintBall).Data(cueTip).Data(englishOffset).Data(firstContact));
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

    /// <summary>The balls settled: report our view of the shot (Java <c>doUpdateState</c>, <c>0x85</c>).</summary>
    public void HandleShiftFromIntersect()
    {
        if (AwaitingShotResult)
        {
            Send(message => message.Byte(ShotResultReport).Int(Pool.TurnNumber).Data(Pool.BuildShotResult()));
        }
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

        // Java: automatic (bot practice) tables start the next game straight away.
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

    /// <summary>Java <c>Xc</c>: "X" past the seat count, "????" for an empty seat.</summary>
    public string? GetSeatName(int seat) => seat >= Seats.Length ? "X" : Seats[seat]?.Caption ?? "????";

    public void OnStrike(int turn)
    {
        AwaitingShotResult = true;
        ShotStarted?.Invoke(turn);
    }

    /// <summary>Java <c>zd</c>: a new shot; restarts the shot clock (3 minutes without a timer or with ball in hand).</summary>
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

    /// <summary>
    /// The Java client sent the results of some 64-bit division tests plus its Java version. The C# client sends
    /// the same tests with the .NET version; neither server reads it.
    /// </summary>
    private static string DefaultPrecisionReport()
    {
        var shiftedDividend = unchecked((long)0xfffffffffe386f04L) << 16;
        var dividend = unchecked((long)0xfffffe386f040000L);
        var narrowDivisor = unchecked((int)0xfffe9b97);
        var wideDivisor = unchecked((long)0xfffffffffffe9b97L);

        return string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{shiftedDividend / narrowDivisor},bshift={shiftedDividend} LMAX={long.MaxValue} LMIN={long.MinValue} long/long={shiftedDividend / wideDivisor} {dividend / narrowDivisor} {dividend / wideDivisor}.NET {Environment.Version}");
    }
}
