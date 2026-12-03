using YPool.Common.Games;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Rooms;

/// <summary>
/// Relays aiming (cue, english, ball in hand, called pocket) and strikes
/// to watchers, runs the authoritative physics, and broadcasts the shot result when the balls stop.
/// </summary>
public sealed class PoolTable : Table, IPoolHandler
{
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

    // A new game per open, but one context per table object: consecutive games share it as they shared the original's process.
    // Created on first use: most of a room's 255 tables are never opened.
    protected override Game CreateGame()
    {
        if (_context is null)
        {
            _context = new PoolContext(Lobby.MathRandom);
            Lobby.ConfigurePhysics?.Invoke(_context);
        }

        return new PoolGame(_context);
    }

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

    /// <summary>One 15 ms physics tick of the engine.</summary>
    internal void Tick() => Pool?.Engine.HandleTimer(15);

    protected override void DoUpdateGame(ClientSession id)
    {
        base.DoUpdateGame(id);

        if (Pool is { Running: true, Phase: GamePhase.Aiming } pool && pool.Turn >= 0 && pool.Turn < Sits.Length)
        {
            using (var cue = CueMessage(pool.Turn))
            {
                id.Send(cue);
            }

            using var english = EnglishMessage(pool.Turn);
            id.Send(english);
        }
    }

    internal override void Handle(ClientSession id, ClientMessage.TableCommand command)
    {
        var pool = Pool;
        int seat;

        switch (command)
        {
            case ClientMessage.Cue cue:
                _cue.Set(cue.TipX, cue.TipY, cue.OffsetX, cue.OffsetY, cue.Power);
                seat = SeatOf(id);

                if (seat >= 0 && pool is not null)
                {
                    pool.DoUpdateCue(seat);
                    using var message = CueMessage(seat);
                    BroadcastTable(message);
                }

                break;
            case ClientMessage.English english:
                _english.Set(english.X, english.Y);
                seat = SeatOf(id);

                if (seat >= 0 && pool is not null)
                {
                    pool.DoUpdateEnglish(seat);
                    using var message = EnglishMessage(seat);
                    BroadcastTable(message);
                }

                break;
            case ClientMessage.Strike strike:
                _cueTip.SetCoordinates(Fixed.FromRaw(strike.CueTipX), Fixed.FromRaw(strike.CueTipY));
                _englishOffset.SetCoordinates(Fixed.FromRaw(strike.EnglishX), Fixed.FromRaw(strike.EnglishY));
                _firstContact.SetCoordinates(Fixed.FromRaw(strike.ContactX), Fixed.FromRaw(strike.ContactY));
                seat = SeatOf(id);

                if (seat >= 0 && pool is not null)
                {
                    pool.DoStrike(seat, strike.Ball, _cueTip, _englishOffset, _firstContact, strike.HintBall);
                    using var message = Header(ServerMessageId.Strike).Byte(seat).Int(strike.Ball).Byte(strike.HintBall)
                        .Int(strike.CueTipX).Int(strike.CueTipY).Int(strike.EnglishX).Int(strike.EnglishY).Int(strike.ContactX).Int(strike.ContactY);
                    BroadcastTable(message);
                }

                break;
            case ClientMessage.Reset:
                seat = SeatOf(id);

                if (seat >= 0 && pool is not null)
                {
                    pool.ActionReset(seat);
                    using var message = Header(ServerMessageId.Reset).Byte(seat);
                    BroadcastTable(message);
                }

                break;
            case ClientMessage.CallPocket call:
                if (pool is not null && IsShooter(id, pool))
                {
                    pool.DoSetSlot(pool.Turn, call.Pocket);
                    using var message = Header(ServerMessageId.PocketCalled).Int(call.Pocket);
                    BroadcastTable(message);
                }

                break;
            case ClientMessage.TimeExpired:
                if (pool is not null)
                {
                    _shotResult = pool.BuildShotResult();
                    _shotResult.Reset();
                    pool.DoNotifyTimeElapsed(_shotResult);
                    using var message = Header(ServerMessageId.TimeExpired).Data(_shotResult);
                    BroadcastTable(message);
                }

                break;
            case ClientMessage.SelectGroup select:
                if (pool is not null && IsShooter(id, pool))
                {
                    pool.SelectGroup(pool.Turn, (BallGroup)select.Group);
                    using var message = Header(ServerMessageId.GroupSelected).Int(select.Group);
                    BroadcastTable(message);
                }

                break;
            case ClientMessage.PlaceBall place:
                if (pool is not null && IsShooter(id, pool))
                {
                    pool.DoUpdatePlacedBall(pool.Turn, place.Ball, Fixed.FromRaw(place.X), Fixed.FromRaw(place.Y));
                    using var message = Header(ServerMessageId.BallPlaced).Int(place.Ball).Int(place.X).Int(place.Y);
                    BroadcastTable(message);
                }

                break;
            default:
                base.Handle(id, command);
                break;
        }
    }

    /// <summary>
    /// Only the player whose turn it is may call a pocket, pick a group or move the ball in hand. The original accepted
    /// these from anyone at the table and applied them to the shooter (see docs/divergences.md).
    /// </summary>
    private bool IsShooter(ClientSession id, PoolGame pool) => SeatOf(id) == pool.Turn;

    private ServerMessage CueMessage(int seat)
    {
        var message = Header(ServerMessageId.Cue).Byte(seat);
        _cue.Write(message);

        return message;
    }

    private ServerMessage EnglishMessage(int seat)
    {
        var message = Header(ServerMessageId.English).Byte(seat);
        _english.Write(message);

        return message;
    }

    // ---- IPoolHandler ----

    /// <summary>Balls stopped: apply the server's own result and send it to everyone.</summary>
    public void HandleStopMoving()
    {
        if (Pool is not { } pool)
        {
            return;
        }

        _shotResult = pool.BuildShotResult();
        pool.DoNotifyTStat(_shotResult, false);
        using var message = Header(ServerMessageId.ShotResult).Data(_shotResult);
        BroadcastTable(message);
    }

    /// <summary>
    /// (Re)starts the physics timer. Table 0 is the room's placeholder: nobody can sit there, so its
    /// balls never move and it is not ticked (the original ran a timer thread for it in every room).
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
