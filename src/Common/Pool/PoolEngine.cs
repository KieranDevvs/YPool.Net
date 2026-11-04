using System.Buffers;
using System.Collections.Generic;
using YPool.Common.Numerics;
namespace YPool.Common.Pool;

/// <summary>
/// Port of <c>common.po.PoolEngine</c>: advances every ball one tick (<see cref="HandleTimer"/>, driven every
/// 15 ms by the client or server), finding the earliest ball or cushion collision inside the tick and
/// resolving it, and animates pocketed balls rolling along the rail.
/// <para>List handling matches the Java <c>Vector</c> code exactly, including removing elements while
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

    /// <summary>Java <c>q</c>: balls resting on the rail.</summary>
    public List<PoolBall> RailBalls { get; private set; } = [];

    /// <summary>Java <c>r</c>: pocketed balls waiting to roll onto the rail.</summary>
    public List<PoolBall> PendingRailBalls { get; private set; } = [];

    /// <summary>Java <c>s</c>: balls rolling along the rail.</summary>
    public List<PoolBall> RollingRailBalls { get; private set; } = [];

    [SnapshotIgnore]
    public List<string> PhysicsLog { get; } = [];

    /// <summary>
    /// Debug logging of collision candidates. Java defaulted this to true; it only fills
    /// <see cref="PhysicsLog"/> and never affects the simulation, so the port defaults to false.
    /// </summary>
    public bool LogMessages { get; set; }

    public int IterateAreaCounter { get; private set; }

    /// <summary>Java <c>moving</c>.</summary>
    public bool Moving { get; set; }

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

    /// <summary>Java <c>E</c>.</summary>
    private void NotifyIfSettled()
    {
        if (MovingExist() || PendingRailBalls.Count != 0)
        {
            return;
        }

        Handler?.HandleShiftFromIntersect();
    }

    /// <summary>Java <c>handleStop()</c>: a no-op in Java too.</summary>
    public void HandleStop()
    {
    }

    /// <summary>One simulation tick (Java <c>handleTimer(long)</c>; the argument is unused).</summary>
    public void HandleTimer(long interval = 15)
    {
        if (!Active || Slots is null)
        {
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

    /// <summary>Java <c>iteratePlayArea</c>: one tick of table physics. Returns whether anything is still moving.</summary>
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

                    for (var innerIndex = 0; innerIndex < outerIndex; innerIndex++)
                    {
                        var ballI = BallsInPlayArea[innerIndex];
                        var timeToBall = ballJ.TimeToBall(ballI);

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

            for (var positionIndex = 0; positionIndex < BallsInPlayArea.Count; positionIndex++)
            {
                BallsInPlayArea[positionIndex].NextPosition();
            }

            return _currentlyMoving;
        }
    }

    /// <summary>Java <c>J</c>: no other ball overlaps a ball of this index placed at (x, y).</summary>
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

    /// <summary>Java <c>L</c>.</summary>
    public void QueueForRail(PoolBall ball) => PendingRailBalls.Add(ball);

    /// <summary>Java <c>M</c>: place <paramref name="ball"/> at (x, y), sliding it down/left until it overlaps nothing.</summary>
    public void PlaceAvoidingOverlap(PoolBall ball, Fixed x, Fixed y)
    {
        var searching = true;
        var start = new YIPoint(x, y);
        var top = new YIPoint(x, Fixed.FromInt(11));
        var bottom = new YIPoint(x, Fixed.FromInt(217));
        Fixed fromX = ball.X, fromY = ball.Y;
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

    /// <summary>Java <c>movingExist</c>: any ball moving or spinning, or a pocketed ball still waiting for the rail.</summary>
    public bool MovingExist()
    {
        var moving = false;

        for (var i = 0; i < Balls.Length; i++)
        {
            if (!Balls[i].IsMoving() && Balls[i].Roll.Abs() == Fixed.Zero && Balls[i].SideSpin.AbsSpin == Fixed.Zero)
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

    /// <summary>Java <c>N</c>: start the most recently pocketed ball rolling along the rail.</summary>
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

    /// <summary>Java <c>S</c>: pack the rail after a ball left it.</summary>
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

    /// <summary>Move a ball to (x, y); <paramref name="slot"/> &gt;= 0 puts it in that pocket, -1 back on the table.</summary>
    public bool SetPosition(int index, Fixed x, Fixed y, int slot)
    {
        var ball = Balls[index];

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

        ball.SetSlot((sbyte)slot);
        ball.SetPosition(x, y);

        return true;
    }

    /// <summary>
    /// Java's settle step: every ball in play closer than 20 px to a later one is pushed towards the table centre
    /// until it overlaps nothing. Afterwards no two balls are that close, so running it again changes nothing.
    /// </summary>
    private void SeparateOverlappingBalls()
    {
        for (var firstIndex = 0; firstIndex < BallsInPlayArea.Count - 1; firstIndex++)
        {
            var ball = BallsInPlayArea[firstIndex];

            for (var secondIndex = firstIndex + 1; secondIndex < BallsInPlayArea.Count; secondIndex++)
            {
                var other = BallsInPlayArea[secondIndex];

                if (ball.Distance(other) < Fixed.FromInt(20))
                {
                    if (LogMessages)
                    {
                        AddPhysicsLog($"shiftFromIntersect {ball}");
                    }

                    Fixed fromX = ball.X, fromY = ball.Y;
                    ShiftFromIntersect(ball);
                    _context.Diagnostic?.Invoke(ball, "shift from intersect (was overlapping ball "
                        + $"{other.Index.ToString(System.Globalization.CultureInfo.InvariantCulture)})", fromX, fromY);
                }
            }
        }
    }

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

    /// <summary>Lock shared with <see cref="PoolGame.DoStrike"/> (Java <c>synchronized(poolEngine)</c>).</summary>
    internal object SyncRoot => _sync;
}
