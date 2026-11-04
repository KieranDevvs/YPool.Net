using YPool.Common.Games;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Rooms;

/// <summary>
/// Port of <c>server.po.YahooPoolTable</c>: relays aiming (cue, english, ball in hand, called pocket) and strikes
/// to watchers, runs the authoritative physics, and broadcasts the shot result when the balls stop.
/// </summary>
public sealed class PoolTable : Table, IPoolHandler
{
    // The shooter's reported shot result is read and ignored (one reused instance, not one per shot).
    private readonly ShotResult _ignoredShotResult = new();

    // Command bytes (low byte of the Java '\uFFxx' chars, as the signed bytes clients send).
    private const int ChangeCue = unchecked((sbyte)0x80);
    private const int ChangeEnglish = unchecked((sbyte)0x81);
    private const int Strike = unchecked((sbyte)0x82);
    private const int Reset = unchecked((sbyte)0x83);
    private const int UpdateGame = unchecked((sbyte)0x85);
    private const int SelectTypeCommand = unchecked((sbyte)0x86);
    private const int SetSlot = unchecked((sbyte)0x8D);
    private const int ChangeSlot = unchecked((sbyte)0x8E);
    private const int TimeEmpty = unchecked((sbyte)0x90);
    private const int TimeEmptyRequest = unchecked((sbyte)0x91);
    private const int SelectType = unchecked((sbyte)0x95);
    private const int ChangeBall = unchecked((sbyte)0x9A);
    private const int ShotResultCommand = unchecked((sbyte)0x9B);
    private const int NumericPrecision = unchecked((sbyte)0x9F);

    private PoolContext? _context;
    private readonly CueState _cue = new();
    private readonly EnglishState _english = new();
    private readonly YIPoint _cueTip = new();
    private readonly YIPoint _englishOffset = new();
    private readonly YIPoint _firstContact = new();
    private ShotResult _shotResult = new();

    public PoolTable(Room room, int number) : base(room, number)
    {
    }

    public PoolGame? Pool => Game as PoolGame;

    /// <summary>The last turn number a client reported (unused by the rules, as in Java).</summary>
    public int TurnNumber { get; private set; }

    public override int GetGameId()
    {
        if (Properties is { } properties)
        {
            if (properties.ContainsKey("eightBall") || properties.ContainsKey("eightBallGame"))
            {
                return 0;
            }

            if (properties.ContainsKey("nineBall") || properties.ContainsKey("nineBallGame"))
            {
                return 1;
            }

            if (properties.ContainsKey("training"))
            {
                return 2;
            }
        }

        return 0;
    }

    public override int GetSitCount() =>
        Properties is { } properties && (properties.ContainsKey("training") || properties.ContainsKey("automat")) ? 1 : 2;

    protected override long MinimumRatedGameDurationMilliseconds => 0;

    // A new game per open, but one context per table object: consecutive games share it as they shared the JVM.
    // Created on first use: most of a room's 255 tables are never opened.
    protected override Game CreateGame() => new PoolGame(_context ??= new PoolContext());

    protected override void DoStart()
    {
        for (var i = 0; i < Sits.Length; i++)
        {
            StartedPlayers[i] = Sits[i];
        }
    }

    protected override void OnReleased() => Lobby.StopTicking(this);

    internal override void Close()
    {
        Lobby.StopTicking(this);
        base.Close();
    }

    /// <summary>One physics tick (Java's 15 ms <c>ReverseClock</c> calling <c>poolEngine.handleTimer</c>).</summary>
    internal void Tick() => Pool?.Engine.HandleTimer(15);

    protected override void DoUpdateGame(ClientSession id)
    {
        base.DoUpdateGame(id);

        if (Pool is { Running: true, Phase: GamePhase.Aiming } pool && pool.Turn >= 0 && pool.Turn < Sits.Length)
        {
            id.Send(CueMessage(pool.Turn));
            id.Send(EnglishMessage(pool.Turn));
        }
    }

    internal override void ParseData(ClientSession id, int command, WireReader input)
    {
        var pool = Pool;
        int seat;

        switch (command)
        {
            case ChangeCue:
                _cue.Read(input);
                seat = SeatOf(id);

                if (seat >= 0 && pool is not null)
                {
                    pool.DoUpdateCue(seat);
                    BroadcastTable(CueMessage(seat));
                }

                break;
            case ChangeEnglish:
                _english.Read(input);
                seat = SeatOf(id);

                if (seat >= 0 && pool is not null)
                {
                    pool.DoUpdateEnglish(seat);
                    BroadcastTable(EnglishMessage(seat));
                }

                break;
            case Strike:
                TurnNumber = input.ReadInt();
                var index = input.ReadInt();
                int hintBall = input.ReadByte();
                _cueTip.Read(input);
                _englishOffset.Read(input);
                _firstContact.Read(input);
                seat = SeatOf(id);

                if (seat >= 0 && pool is not null)
                {
                    pool.DoStrike(seat, index, _cueTip, _englishOffset, _firstContact, hintBall);
                    BroadcastTable(Header(Strike).Byte(seat).Int(index).Byte(hintBall)
                        .Data(_cueTip).Data(_englishOffset).Data(_firstContact).ToArray());
                }

                break;
            case Reset:
                seat = SeatOf(id);

                if (seat >= 0 && pool is not null)
                {
                    pool.ActionReset(seat);
                    BroadcastTable(Header(Reset).Byte(seat).ToArray());
                }

                break;
            case UpdateGame:
                // The shooter's own shot result. The server trusts its own simulation instead, as Java did.
                TurnNumber = input.ReadInt();
                _ignoredShotResult.Reset(); // Read appends to its lists
                _ignoredShotResult.Read(input);
                break;
            case ChangeSlot:
                var slot = input.ReadInt();

                if (pool is not null && IsShooter(id, pool))
                {
                    pool.DoSetSlot(pool.Turn, slot);
                    BroadcastTable(Header(SetSlot).Int(slot).ToArray());
                }

                break;
            case TimeEmptyRequest:
                TurnNumber = input.ReadInt();

                if (pool is not null)
                {
                    _shotResult = pool.BuildShotResult();
                    _shotResult.Reset();
                    pool.DoNotifyTimeElapsed(_shotResult);
                    BroadcastTable(Header(TimeEmpty).Data(_shotResult).ToArray());
                }

                break;
            case SelectType:
                var type = input.ReadInt();

                if (pool is not null && IsShooter(id, pool))
                {
                    pool.SelectGroup(pool.Turn, (BallGroup)type);
                    BroadcastTable(Header(SelectTypeCommand).Int(type).ToArray());
                }

                break;
            case ChangeBall:
                var ball = input.ReadInt();
                var x = input.ReadInt();
                var y = input.ReadInt();

                if (pool is not null && IsShooter(id, pool))
                {
                    pool.DoUpdatePlacedBall(pool.Turn, ball, Fixed.FromRaw(x), Fixed.FromRaw(y));
                    BroadcastTable(Header(ChangeBall).Int(ball).Int(x).Int(y).ToArray());
                }

                break;
            case NumericPrecision:
                // The client's numeric self-test report; Java ignored it too.
                input.ReadString();
                break;
            default:
                base.ParseData(id, command, input);
                break;
        }
    }

    /// <summary>
    /// Only the player whose turn it is may call a pocket, pick a group or move the ball in hand. Java accepted
    /// these from anyone at the table and applied them to the shooter (see docs/divergences.md).
    /// </summary>
    private bool IsShooter(ClientSession id, PoolGame pool) => SeatOf(id) == pool.Turn;

    private byte[] CueMessage(int seat) => Header(ChangeCue).Byte(seat).Data(_cue).ToArray();

    private byte[] EnglishMessage(int seat) => Header(ChangeEnglish).Byte(seat).Data(_english).ToArray();

    // ---- IPoolHandler ----

    /// <summary>Balls stopped: apply the server's own result and send it to everyone (Java <c>doUpdateGame()</c>).</summary>
    public void HandleStopMoving()
    {
        if (Pool is not { } pool)
        {
            return;
        }

        _shotResult = pool.BuildShotResult();
        pool.DoNotifyTStat(_shotResult, false);
        BroadcastTable(Header(ShotResultCommand).Data(_shotResult).ToArray());
    }

    /// <summary>
    /// Java <c>rd</c>: (re)start the physics timer. Table 0 is the room's placeholder: nobody can sit there, so its
    /// balls never move and it is not ticked (Java ran a timer thread for it in every room).
    /// </summary>
    public void OnStateLoaded()
    {
        if (Number != 0)
        {
            Lobby.StartTicking(this);
        }
    }

    public string? GetSeatName(int seat) => null;

    public void OnTurnTimeElapsed() { }

    public void OnGroupsAssigned(BallGroup type0) { }

    public void HandleCollision(CollisionKind kind) { }

    public void HandleFirstContact(PoolBall ball) { }

    public void HandleIterate() { }

    public void HandleSetPosition(int index, BallPositionKind kind, Fixed x, Fixed y, YIVector? roll, Vel? spin) { }

    public void HandleShiftFromIntersect() { }

    public void HandleUpdateCue(int turn) { }

    public void HandleUpdateEnglish(int turn) { }

    public void OnChooseGroup(int turn) { }

    public void LogState(string message) { }

    public void OnGameOver(IWireSerializable result) { }

    public void OnBallPlaced(PoolBall ball) { }

    public void OnGameStarted() { }

    public void OnPocketSelected(int pocket) { }

    public void OnTableReset() { }

    public void OnStrike(int turn) { }

    public void OnTurnChanged(int turn, bool ballInHand) { }
}
