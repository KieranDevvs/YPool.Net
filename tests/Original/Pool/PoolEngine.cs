using System.Buffers;
using System.Collections.Generic;
using System.Linq;
using YPool.Original.Numerics;
namespace YPool.Original.Pool;

/// <summary>
/// Advances every ball one tick (<see cref="HandleTimer"/>, driven every
/// 15 ms by the client or server), finding the earliest ball or cushion collision inside the tick and
/// resolving it, and animates pocketed balls rolling along the rail.
/// <para>List handling matches the original's list code exactly, including removing elements while
/// iterating by index (which skips the next element) — changing that would change outcomes.</para>
/// </summary>
[SnapshotState]
public sealed partial class PoolEngine
{
    private static readonly Fixed RailY = Fixed.FromInt(317);
    private static readonly Fixed RailStartX = Fixed.FromInt(60);
    private static readonly Fixed RailEndX = Fixed.FromInt(470);
    private static readonly Fixed RailRollSpeed = Fixed.FromInt(5);

    [SnapshotIgnore]
    private readonly PoolContext _context;

    [SnapshotIgnore]
    private readonly object _sync = new();

    private bool _currentlyMoving;
    private int _railTick;
    private int _railInterval = 40;
    private FixedRectangle? _playArea;

    [SnapshotFormerName("_v2")]
    private YIVector _collidedBVelocity = new();

    [SnapshotFormerName("_v1")]
    private YIVector _collidedAVelocity = new();

    private YIVector _down = new(Fixed.Zero, Fixed.Five);

    public PoolEngine(PoolContext context, IPoolEngineHandler handler)
    {
        _context = context;
        Handler = handler;
        ResetLog();
    }

    [SnapshotIgnore]
    public IPoolEngineHandler? Handler { get; private set; }

    public PoolBall[] Balls { get; private set; } = [];

    public List<PoolBall> BallsInPlayArea { get; private set; } = [];

    public List<PoolBall> BallsInSlot { get; private set; } = [];

    [SnapshotIgnore]
    public Pocket[]? Slots { get; private set; }

    public bool Active { get; set; }

    /// <summary>Balls resting on the rail.</summary>
    public List<PoolBall> RailBalls { get; private set; } = [];

    /// <summary>Pocketed balls waiting to roll onto the rail.</summary>
    public List<PoolBall> PendingRailBalls { get; private set; } = [];

    /// <summary>Balls rolling along the rail.</summary>
    public List<PoolBall> RollingRailBalls { get; private set; } = [];

    [SnapshotIgnore]
    public List<string> PhysicsLog { get; } = [];

    /// <summary>
    /// Debug logging of collision candidates. The original defaulted this to true; it only fills
    /// <see cref="PhysicsLog"/> and never affects the simulation, so the port defaults to false.
    /// </summary>
    public bool LogMessages { get; set; }

    public int IterateAreaCounter { get; private set; }

    public bool Moving { get; set; }

    /// <summary>The play area moved in the last step (read by the double-precision reference of the tests).</summary>
    internal bool CurrentlyMoving => _currentlyMoving;

    private Obstacle[]? Obstacles => _context.EngineObstacles;

    private void AddPhysicsLog(string message) => PhysicsLog.Add(message);

    public void Close()
    {
        Active = false;
        Moving = false;
        Handler = null;
        Balls = [];
        BallsInPlayArea.Clear();
        BallsInSlot.Clear();
        Slots = null;
        RailBalls.Clear();
        PendingRailBalls.Clear();
        RollingRailBalls.Clear();
        _playArea = null;
        PhysicsLog.Clear();
    }

    private void NotifyIfSettled()
    {
        if (MovingExist() || PendingRailBalls.Count != 0)
        {
            return;
        }

        Handler?.HandleShiftFromIntersect();
    }

    /// <summary>Does nothing (as in the original).</summary>
    public void HandleStop()
    {
    }

    /// <summary>One simulation tick (the argument is unused).</summary>
    public void HandleTimer(long interval = 15)
    {
        if (!Active || Slots is null)
        {
            return;
        }

        if (TickAtRest())
        {
            // Nothing moves, nothing is waiting for the rail, and MovingExist would be false.
            if (_railTick++ == _railInterval)
            {
                _railTick = 0;
            }

            Moving = false;

            return;
        }

        if (IteratePlayArea())
        {
            Handler?.HandleIterate();
        }

        if (IterateBallInSlot())
        {
            Handler?.HandleIterate();
        }

        if (_railTick++ == _railInterval)
        {
            ReleaseNextToRail();
            _railTick = 0;
        }

        var movingNow = MovingExist();

        if (!movingNow && Moving)
        {
            if (!_context.LegacySettleTiming)
            {
                SeparateOverlappingBalls();
            }

            Handler?.HandleStop();
        }

        Moving = movingNow;
    }

    public void Initialize(FixedRectangle playArea, Obstacle[] obstacles, Pocket[] slots, PoolBall[] balls)
    {
        _playArea = playArea;
        _context.EngineObstacles = obstacles;
        Slots = slots;
        Balls = balls;

        foreach (var ball in Balls)
        {
            if (ball.InSlot)
            {
                BallsInSlot.Add(ball);
                RailBalls.Add(ball);
            }
            else
            {
                BallsInPlayArea.Add(ball);
            }
        }

        Active = true;
    }

    /// <summary>Animate balls rolling along the rail until they stop against the rail end or the previous ball.</summary>
    public bool IterateBallInSlot()
    {
        if (RollingRailBalls.Count == 0)
        {
            return false;
        }

        // Iterates a copy (settling a ball changes the lists), rented rather than allocated: this runs every tick
        // while a pocketed ball rolls along the rail.
        var count = RollingRailBalls.Count;
        var snapshot = ArrayPool<PoolBall>.Shared.Rent(count);
        RollingRailBalls.CopyTo(snapshot);

        try
        {
            for (var j = 0; j < count; j++)
            {
                var ball = snapshot[j];

                if (ball.X >= RailEndX)
                {
                    ball.Stop();
                    RollingRailBalls.Remove(ball);
                    RailBalls.Add(ball);
                    NotifyIfSettled();
                }
                else
                {
                    for (var k = 0; k < RailBalls.Count; k++)
                    {
                        var resting = RailBalls[k];
                        var time = ball.TimeToBall(resting);

                        if (time >= Fixed.One)
                        {
                            continue;
                        }

                        ball.Advance(time);
                        ball.Stop();
                        RollingRailBalls.Remove(ball);
                        RailBalls.Add(ball);
                        NotifyIfSettled();

                        break;
                    }
                }

                if (RollingRailBalls.Contains(ball))
                {
                    ball.Advance(Fixed.One);
                }
            }
        }
        finally
        {
            ArrayPool<PoolBall>.Shared.Return(snapshot, clearArray: true);
        }

        return true;
    }

    /// <summary>
    /// A tick of a table at rest (most ticks: the server ticks a table while its players aim), which only counts: true
    /// if the table is at rest and the tick has been counted, false if the tick must run.
    /// <para>At rest, a tick changes nothing but <see cref="IterateAreaCounter"/> and the rail's counter: no ball moves,
    /// rolls, spins or carries an aimer's hint, so no pocket, cushion or ball is near enough to reach, and every length
    /// the tick would read is already cached (so reading it changes nothing either), and the last tick reported the
    /// stop. Until then (the tick after a shot, a ball just placed), the tick runs in full.</para>
    /// </summary>
    private bool TickAtRest()
    {
        // Moving: not at rest (read without the lock; at rest is decided under it).
        if (Moving || _currentlyMoving)
        {
            return false;
        }

        lock (_sync)
        {
            if (Obstacles is null || Moving || _currentlyMoving || PendingRailBalls.Count != 0 || RollingRailBalls.Count != 0)
            {
                return false;
            }

            foreach (var ball in Balls)
            {
                if (ball.Velocity.X != Fixed.Zero || ball.Velocity.Y != Fixed.Zero || ball.SpinState.Spin != Fixed.Zero
                    || !ball.Roll.HasCachedZeroLength)
                {
                    return false;
                }
            }

            for (var i = 0; i < BallsInPlayArea.Count; i++)
            {
                var ball = BallsInPlayArea[i];

                if (ball.BallCollided || !ball.Velocity.HasCachedZeroLength)
                {
                    return false;
                }
            }

            IterateAreaCounter++;

            return true;
        }
    }

    /// <summary>
    /// The most steps of a tick that may take no time (each a cushion hit at the very start of the step): many more
    /// than balls hitting cushions at once ever need. After them each step takes at least 1/65 536 of a tick, so a
    /// tick always ends (docs/divergences.md row 55).
    /// </summary>
    private const int MaxStepsWithoutTime = 64;

    /// <summary>One tick of table physics. Returns whether anything is still moving.</summary>
    public bool IteratePlayArea()
    {
        lock (_sync)
        {
            if (Slots is null || Obstacles is null)
            {
                return false;
            }

            var obstacles = Obstacles;
            var minTimeToBall = Fixed.One;
            var minTimeToObstacle = Fixed.One;
            var remaining = Fixed.One;
            var stepsWithoutTime = 0;
            IterateAreaCounter++;

            while (remaining > Fixed.Zero)
            {
                if (LogMessages && remaining < Fixed.One)
                {
                    AddPhysicsLog($"{IterateAreaCounter} tnTick={remaining}");
                }

                for (var pocketCheckIndex = 0; pocketCheckIndex < BallsInPlayArea.Count; pocketCheckIndex++)
                {
                    var ball = BallsInPlayArea[pocketCheckIndex];
                    ball.CheckSlots(Slots);

                    if (ball.InSlot)
                    {
                        BallsInPlayArea.Remove(ball);
                        BallsInSlot.Add(ball);
                        QueueForRail(ball);
                        Handler?.HandlePocket(ball);
                    }
                }

                PoolBall? cushionBall = null;
                PoolBall? collidedB = null;
                PoolBall? collidedA = null;
                var activeCount = FindActiveBalls();

                for (var outerIndex = 0; outerIndex < BallsInPlayArea.Count; outerIndex++)
                {
                    var ballJ = BallsInPlayArea[outerIndex];
                    var timeToObstacle = ballJ.TimeToObstacle(obstacles);

                    if (timeToObstacle < minTimeToObstacle && timeToObstacle < remaining && timeToObstacle >= Fixed.Zero)
                    {
                        minTimeToObstacle = timeToObstacle;
                        cushionBall = ballJ;
                        Handler?.HandleSideCollision(ballJ);
                    }

                    // Two quiet balls can't meet this tick (their time is 2), so only pairs with an active ball are
                    // timed: for a quiet ball, the active ones before it; for an active one, all of them. In order.
                    var quiet = !IsActive(ballJ);
                    var pairs = quiet ? ActiveBefore(outerIndex, activeCount) : outerIndex;

                    for (var pair = 0; pair < pairs; pair++)
                    {
                        var innerIndex = quiet ? _active[pair] : pair;

                        if (CannotMeet(outerIndex, innerIndex))
                        {
                            continue;
                        }

                        var ballI = BallsInPlayArea[innerIndex];
                        var timeToBall = ballJ.TimeToBall(ballI, catchOverlap: !_context.LegacyOverlapPassThrough, catchTouching: !_context.LegacyTouchingPassThrough);

                        if (LogMessages && timeToBall < Fixed.One && timeToBall > Fixed.Zero)
                        {
                            AddPhysicsLog($"ttc {ballJ.Index} {ballI.Index} {timeToBall}");
                        }

                        if (timeToBall <= minTimeToBall && timeToBall > Fixed.Zero && timeToBall <= remaining)
                        {
                            if (LogMessages)
                            {
                                AddPhysicsLog($"2bs pI {ballJ.Index} {ballI.Index}");
                            }

                            minTimeToBall = timeToBall;
                            collidedA = ballJ;
                            collidedB = ballI;
                            Handler?.HandleBallCollision(collidedB, collidedA);
                        }
                    }
                }

                var step = Fixed.Min(Fixed.Min(minTimeToBall, remaining), minTimeToObstacle);

                // A cushion can be hit with no time taken (a ball on it); a ball can't be made to hit cushions at the
                // same instant for ever: after so many steps of no time in a tick, every step of it takes some.
                if (step == Fixed.Zero && ++stepsWithoutTime > MaxStepsWithoutTime)
                {
                    step = Fixed.FromRaw(1);
                }

                var anyMotion = false;

                if (LogMessages && step < Fixed.One)
                {
                    AddPhysicsLog($"{IterateAreaCounter} cE={step}");
                }

                for (var advanceIndex = 0; advanceIndex < BallsInPlayArea.Count; advanceIndex++)
                {
                    if (BallsInPlayArea[advanceIndex].Advance(step))
                    {
                        anyMotion = true;
                    }
                }

                if (_currentlyMoving && !anyMotion)
                {
                    // Nothing to do here if the balls were already separated when the stop was reported.
                    SeparateOverlappingBalls();
                    NotifyIfSettled();
                }

                _currentlyMoving = anyMotion;

                if (minTimeToObstacle == step && cushionBall is not null)
                {
                    if (LogMessages)
                    {
                        AddPhysicsLog($"clS {cushionBall} {cushionBall.Obstacle}");
                    }

                    cushionBall.ResolveCushionCollision();
                }

                if (minTimeToBall == step && collidedB is not null && collidedA is not null)
                {
                    if (LogMessages)
                    {
                        AddPhysicsLog($"cb1{collidedA}\n cb2{collidedB}");
                    }

                    _collidedBVelocity.SetFrom(collidedB.Velocity);
                    _collidedAVelocity.SetFrom(collidedA.Velocity);

                    if (collidedB.Index < collidedA.Index)
                    {
                        collidedB.ResolveBallCollision(collidedA, _collidedAVelocity);
                        collidedA.ResolveBallCollision(collidedB, _collidedBVelocity);
                    }
                    else
                    {
                        collidedA.ResolveBallCollision(collidedB, _collidedBVelocity);
                        collidedB.ResolveBallCollision(collidedA, _collidedAVelocity);
                    }
                }

                minTimeToObstacle = minTimeToBall = remaining -= step;
            }

            DropCaughtBalls();

            for (var positionIndex = 0; positionIndex < BallsInPlayArea.Count; positionIndex++)
            {
                BallsInPlayArea[positionIndex].NextPosition();
            }

            return _currentlyMoving;
        }
    }

    /// <summary>
    /// Whether a ball can meet another this tick. A quiet ball (still, and with no aimer's hint) meets another quiet one
    /// at time 2 (<see cref="PoolBall.TimeToBall(PoolBall, bool)"/>: no relative motion, no guided time), which is never within the
    /// tick, and timing such a pair changes nothing (not even a vector's cache).
    /// </summary>
    private static bool IsActive(PoolBall ball) => ball.Velocity.X != Fixed.Zero || ball.Velocity.Y != Fixed.Zero || ball.BallCollided;

    /// <summary>Indices (in <see cref="BallsInPlayArea"/>, ascending) of the active balls, into <see cref="_active"/>.</summary>
    [SnapshotIgnore]
    private int[] _active = [];

    /// <summary>The sub-step's balls (by their index in <see cref="BallsInPlayArea"/>), side by side for the pair test.</summary>
    [SnapshotIgnore]
    private PairState[] _pairState = [];

    /// <summary>
    /// Finds the active balls of this sub-step and takes the balls' positions and velocities for
    /// <see cref="CannotMeet"/> (they don't change until the balls are advanced).
    /// </summary>
    private int FindActiveBalls()
    {
        var balls = BallsInPlayArea.Count;

        if (_active.Length < balls)
        {
            _active = new int[balls];
            _pairState = new PairState[balls];
        }

        var count = 0;

        for (var i = 0; i < balls; i++)
        {
            var ball = BallsInPlayArea[i];

            if (IsActive(ball))
            {
                _active[count++] = i;
            }

            _pairState[i] = new PairState(ball.X.Raw, ball.Y.Raw, ball.Velocity.X.Raw, ball.Velocity.Y.Raw, ball.Radius.Raw, ball.BallCollided);
        }

        return count;
    }

    /// <summary>
    /// <see cref="PoolBall.TimeToBall(PoolBall, bool)"/> of the balls at <paramref name="outer"/> and <paramref name="inner"/> would be
    /// 2 (never within the tick) from its first tests, which are repeated here on the copied values: no aimer's hint,
    /// and no relative motion or too far apart to close in a tick. Timing such a pair changes nothing.
    /// </summary>
    private bool CannotMeet(int outer, int inner)
    {
        ref readonly var first = ref _pairState[outer];
        ref readonly var second = ref _pairState[inner];

        if (first.Hinted || second.Hinted)
        {
            return false;
        }

        var dvx = first.VelocityX - second.VelocityX;
        var dvy = first.VelocityY - second.VelocityY;

        if (dvx == 0 && dvy == 0)
        {
            return true;
        }

        var reach = first.Radius + second.Radius + Fixed.Five.Raw;

        return WrappingMath.Abs(first.X - second.X) - WrappingMath.Abs(dvx) > reach && WrappingMath.Abs(first.Y - second.Y) - WrappingMath.Abs(dvy) > reach;
    }

    /// <summary>How many of the active balls come before <paramref name="index"/>.</summary>
    private int ActiveBefore(int index, int activeCount)
    {
        var before = 0;

        while (before < activeCount && _active[before] < index)
        {
            before++;
        }

        return before;
    }

    /// <summary>No other ball overlaps a ball of this index placed at (x, y).</summary>
    public bool IsFreeSpot(int index, Fixed x, Fixed y)
    {
        foreach (var ball in Balls)
        {
            if (index != ball.Index && ball.Distance(x, y) < ball.Radius * Fixed.Two)
            {
                return false;
            }
        }

        return true;
    }

    public void QueueForRail(PoolBall ball) => PendingRailBalls.Add(ball);

    /// <summary>Place <paramref name="ball"/> at (x, y), sliding it down/left until it overlaps nothing.</summary>
    public void PlaceAvoidingOverlap(PoolBall ball, Fixed x, Fixed y)
    {
        var searching = true;
        var start = new YIPoint(x, y);
        var top = new YIPoint(x, Fixed.FromInt(11));
        var bottom = new YIPoint(x, Fixed.FromInt(217));
        var fromX = ball.X;
        var fromY = ball.Y;
        ball.SetCoordinates(start.X, start.Y);

        while (searching)
        {
            var overlapping = false;

            foreach (var other in Balls)
            {
                if (ReferenceEquals(ball, other) || ball.Distance(other) > ball.Radius * 2)
                {
                    continue;
                }

                overlapping = true;

                break;
            }

            if (overlapping)
            {
                ball.Add(_down);

                if (ball.Y >= bottom.Y)
                {
                    ball.SetCoordinates(ball.X - Fixed.Five, top.Y);
                }
            }
            else
            {
                searching = false;
            }
        }

        if (ball.X != x || ball.Y != y)
        {
            _context.Diagnostic?.Invoke(ball, "placed clear of overlap", fromX, fromY);
        }

        SetPosition(ball.Index, ball.X, ball.Y, -1);
    }

    /// <summary>Any ball moving or spinning, or a pocketed ball still waiting for the rail.</summary>
    public bool MovingExist()
    {
        var moving = false;

        for (var i = 0; i < Balls.Length; i++)
        {
            if (!Balls[i].IsMoving && Balls[i].Roll.Abs() == Fixed.Zero && Balls[i].SideSpin.AbsSpin == Fixed.Zero)
            {
                continue;
            }

            moving = true;

            break;
        }

        if (PendingRailBalls.Count != 0)
        {
            moving = true;
        }

        return moving;
    }

    /// <summary>Start the most recently pocketed ball rolling along the rail.</summary>
    public void ReleaseNextToRail()
    {
        if (PendingRailBalls.Count != 0)
        {
            var ball = PendingRailBalls[^1];
            PendingRailBalls.Remove(ball);
            ball.SetCoordinates(RailStartX, RailY);
            RollingRailBalls.Add(ball);
            ball.Velocity.Set(RailRollSpeed, Fixed.Zero);
            ball.SideSpin.SetSpin(Fixed.FromFloat(-0.5F));
        }
    }

    public bool PointInPlayArea(Fixed x, Fixed y) => _playArea!.ContainsPoint(x, y);

    public void Reset()
    {
        Stop();
        RailBalls.Clear();
        PendingRailBalls.Clear();
        RollingRailBalls.Clear();
        BallsInPlayArea.Clear();
        BallsInSlot.Clear();

        foreach (var ball in Balls)
        {
            ball.ResetBall();
            BallsInPlayArea.Add(ball);
        }
    }

    public void ResetLog()
    {
        PhysicsLog.Clear();
        PhysicsLog.Add("PhysicsLog");
        IterateAreaCounter = 0;
    }

    /// <summary>Pack the rail after a ball left it.</summary>
    private void PackRail()
    {
        if (RailBalls.Count > 0)
        {
            var first = RailBalls[0];

            if (first.X < RailEndX)
            {
                first.SetPosition(RailEndX, RailY);
            }
        }

        for (var j = 1; j < RailBalls.Count; j++)
        {
            var current = RailBalls[j];
            var previous = RailBalls[j - 1];

            if (previous.X - current.X > current.Radius * 2)
            {
                current.SetPosition(previous.X - current.Radius * 2, RailY);
            }
        }
    }

    /// <summary>A strike: the rail's count starts again (<see cref="PoolContext.LegacyRailTiming"/>).</summary>
    internal void OnStrike()
    {
        if (!_context.LegacyRailTiming)
        {
            _railTick = 0;
        }
    }

    /// <summary>A ball was put on the rail while on its way there, so the rail may be out of order (<see cref="SettleRail"/>).</summary>
    [SnapshotIgnore]
    private bool _railUnsettled;

    /// <summary>
    /// After a shot result is applied: the rail in order, from its end, by where the result put the balls (it is
    /// already, unless a ball was put on the rail while on its way there).
    /// </summary>
    internal void SettleRail()
    {
        if (!_railUnsettled)
        {
            return;
        }

        _railUnsettled = false;
        var settled = RailBalls.OrderByDescending(ball => ball.X.Raw).ToList();
        RailBalls.Clear();
        RailBalls.AddRange(settled);
    }

    /// <summary>Move a ball to (x, y); <paramref name="slot"/> &gt;= 0 puts it in that pocket, -1 back on the table.</summary>
    public bool SetPosition(int index, Fixed x, Fixed y, int slot)
    {
        var ball = Balls[index];

        // Still waiting for the rail or rolling along it: it is put where it ends up (see PoolContext.LegacyRailTiming).
        if (slot >= 0 && ball.InSlot && !_context.LegacyRailTiming && (PendingRailBalls.Remove(ball) | RollingRailBalls.Remove(ball)))
        {
            RailBalls.Add(ball);
            _railUnsettled = true;
        }

        if (slot >= 0 && !ball.InSlot)
        {
            BallsInPlayArea.Remove(ball);
            RollingRailBalls.Remove(ball);
            PendingRailBalls.Remove(ball);
            BallsInSlot.Add(ball);
            RailBalls.Add(ball);
        }

        if (slot == -1 && ball.InSlot)
        {
            BallsInSlot.Remove(ball);
            RailBalls.Remove(ball);
            RollingRailBalls.Remove(ball);
            PendingRailBalls.Remove(ball);
            BallsInPlayArea.Add(ball);
            PackRail();
        }

        ball.Slot = (sbyte)slot;
        ball.SetPosition(x, y);

        return true;
    }

    /// <summary>
    /// The settle step: every ball in play closer than 20 px to a later one is pushed towards the table centre
    /// until it overlaps nothing. Afterwards no two balls are that close, so running it again changes nothing.
    /// </summary>
    private void SeparateOverlappingBalls()
    {
        // Apart along their centres' line, a hair at a time, as balls at rest touching are (rounding leaves them a
        // hundredth of a pixel inside one another); only what that leaves really overlapping (by half a pixel: a
        // cluster pinned against a cushion may keep a hair) is pushed towards the centre, below.
        var overlapping = Fixed.FromInt(20);

        if (!_context.LegacySettleSeparation)
        {
            NudgeApart();
            overlapping = Fixed.FromInt(20) - Fixed.FromRaw(32768);
        }

        for (var firstIndex = 0; firstIndex < BallsInPlayArea.Count - 1; firstIndex++)
        {
            var ball = BallsInPlayArea[firstIndex];

            for (var secondIndex = firstIndex + 1; secondIndex < BallsInPlayArea.Count; secondIndex++)
            {
                var other = BallsInPlayArea[secondIndex];

                if (ball.Distance(other) < overlapping)
                {
                    if (LogMessages)
                    {
                        AddPhysicsLog($"shiftFromIntersect {ball}");
                    }

                    var fromX = ball.X;
                    var fromY = ball.Y;
                    ShiftFromIntersect(ball);
                    _context.Diagnostic?.Invoke(ball, "shift from intersect (was overlapping ball "
                        + $"{other.Index.ToString(System.Globalization.CultureInfo.InvariantCulture)})", fromX, fromY);
                }
            }
        }
    }

    /// <summary>
    /// The balls caught over a pocket in the tick's last step (<see cref="PoolBall.CaughtOverPocket"/>) drop in now, as
    /// the pocket's look at the start of a step drops the others: not left a tick past the cushions.
    /// </summary>
    private void DropCaughtBalls()
    {
        for (var index = 0; index < BallsInPlayArea.Count; index++)
        {
            var ball = BallsInPlayArea[index];

            if (!ball.CaughtOverPocket)
            {
                continue;
            }

            ball.CaughtOverPocket = false;

            foreach (var pocket in Slots!)
            {
                if (pocket.Captures(ball.X, ball.Y))
                {
                    ball.DropInto(pocket);
                    BallsInPlayArea.RemoveAt(index--);
                    BallsInSlot.Add(ball);
                    QueueForRail(ball);
                    Handler?.HandlePocket(ball);

                    break;
                }
            }
        }
    }

    /// <summary>How many times the balls are nudged apart before what's still overlapping is pushed towards the centre.</summary>
    private const int NudgePasses = 16;

    /// <summary>
    /// Every pair of balls in play closer than 20 px is moved apart along the line between their centres, each by half
    /// of what's missing (and 1/256 of a pixel more), kept in the play area if it was in it; again while nudging one
    /// pair brings another together, up to <see cref="NudgePasses"/> times (docs/divergences.md row 56).
    /// </summary>
    private void NudgeApart()
    {
        var width = Fixed.FromInt(20);
        var margin = Fixed.FromRaw(256);

        for (var pass = 0; pass < NudgePasses; pass++)
        {
            var nudged = false;

            for (var firstIndex = 0; firstIndex < BallsInPlayArea.Count - 1; firstIndex++)
            {
                var ball = BallsInPlayArea[firstIndex];

                for (var secondIndex = firstIndex + 1; secondIndex < BallsInPlayArea.Count; secondIndex++)
                {
                    var other = BallsInPlayArea[secondIndex];
                    var apartX = other.X - ball.X;
                    var apartY = other.Y - ball.Y;

                    // Further off along either axis: clear (and not squared: 16.16 overflows past 181 pixels).
                    if (apartX.Abs() >= width || apartY.Abs() >= width)
                    {
                        continue;
                    }

                    var distance = ball.Distance(other);

                    if (distance >= width)
                    {
                        continue;
                    }

                    // On top of each other: apart across the table.
                    if (distance == Fixed.Zero)
                    {
                        (apartX, apartY, distance) = (Fixed.One, Fixed.Zero, Fixed.One);
                    }

                    var half = (width - distance) / 2 + margin;
                    var stepX = apartX * half / distance;
                    var stepY = apartY * half / distance;
                    var (ballX, ballY, otherX, otherY) = (ball.X, ball.Y, other.X, other.Y);
                    Nudge(ball, -stepX, -stepY);
                    Nudge(other, stepX, stepY);
                    _context.Diagnostic?.Invoke(ball, "nudged apart", ballX, ballY);
                    _context.Diagnostic?.Invoke(other, "nudged apart", otherX, otherY);
                    nudged = true;
                }
            }

            if (!nudged)
            {
                return;
            }
        }
    }

    /// <summary>
    /// Moves <paramref name="ball"/> by (<paramref name="stepX"/>, <paramref name="stepY"/>): kept in the play area if
    /// it was in it (a ball at rest in a pocket's mouth, past the cushions' line, stays there).
    /// </summary>
    private void Nudge(PoolBall ball, Fixed stepX, Fixed stepY)
    {
        var area = _playArea!;
        var x = ball.X + stepX;
        var y = ball.Y + stepY;

        if (area.ContainsPoint(ball.X, ball.Y))
        {
            x = Inside(x, area.Left, area.Width);
            y = Inside(y, area.Top, area.Height);
        }

        ball.SetCoordinates(x, y);
    }

    /// <summary><paramref name="value"/> kept to <paramref name="start"/> up to (not including) <paramref name="start"/> + <paramref name="length"/>.</summary>
    private static Fixed Inside(Fixed value, Fixed start, Fixed length) =>
        value < start ? start : value >= start + length ? start + length - Fixed.FromRaw(1) : value;

    /// <summary>Push a ball towards the table centre until it no longer overlaps any other ball.</summary>
    private void ShiftFromIntersect(PoolBall ball)
    {
        var towardsCenter = new YIVector(ball, new YIPoint(_playArea!.Left + _playArea.Width / 2, _playArea.Top + _playArea.Height / 2));
        towardsCenter.Normalize();
        var searching = true;

        while (searching)
        {
            var overlapping = false;

            for (var i = 0; i < BallsInPlayArea.Count; i++)
            {
                var other = BallsInPlayArea[i];

                if (!ReferenceEquals(ball, other) && ball.Distance(other) < Fixed.FromInt(20))
                {
                    overlapping = true;
                }
            }

            if (overlapping)
            {
                ball.Add(towardsCenter);
                searching = true;
            }
            else
            {
                searching = false;
            }
        }
    }

    public void Stop()
    {
        foreach (var ball in Balls)
        {
            ball.Stop();
        }

        Moving = false;
    }

    /// <summary>Lock shared with <see cref="PoolGame.DoStrike"/>.</summary>
    internal object SyncRoot => _sync;
}
