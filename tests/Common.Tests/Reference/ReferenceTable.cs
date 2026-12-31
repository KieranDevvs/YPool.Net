using System;
using System.Collections.Generic;
using YPool.Original.Pool;

namespace YPool.Common.Tests.Reference;

/// <summary>
/// A double-precision reference of the engine's play-area physics, for differential testing: the same model as
/// <c>PoolEngine</c> and <c>PoolBall</c> (the same algorithm, branches and tunable constants, with every <c>Legacy*</c>
/// switch off) in <see cref="double"/> instead of 16.16, with exact <see cref="Math.Sin"/>, <see cref="Math.Cos"/>,
/// <see cref="Math.Atan2"/> and <see cref="Math.Sqrt"/> instead of the tables. <see cref="Load"/> copies the engine's state
/// exactly; <see cref="Tick"/> is one <c>PoolEngine.HandleTimer</c> of the table: what then differs from the engine's tick
/// is what 16.16 does to the model.
/// <para>Left out: the strike (state is loaded after it), the aimer's first-contact hint and the opening-break boost
/// (<see cref="Load"/> refuses a table with either), ball obstacles (the table has none), and the rail: a pocketed
/// ball is only that, and the rail's balls count as moving while the engine had a ball waiting for or rolling along
/// the rail when loaded, or the tick pocketed one (the engine may see the rail come to rest within the tick and settle
/// the table then, but its play area settled already when its balls stopped, so that changes nothing but in a rack
/// the nudges couldn't part).</para>
/// <para>Ported as an optimisation, so not ported: <c>PoolEngine.CannotMeet</c> and the quiet-pair skip (they skip
/// exactly the pairs whose time is 2); the engine's scratch vectors and its vectors' caches (see
/// <see cref="ReferenceVector"/>).</para>
/// </summary>
public sealed class ReferenceTable
{
    /// <summary>The smallest 16.16 step (1/65536): where the model says "just inside" (the right and bottom edges are outside).</summary>
    public const double Hair = 1.0 / 65536;

    /// <summary>The most steps of a tick that may take no time (<c>PoolEngine.MaxStepsWithoutTime</c>).</summary>
    private const int MaxStepsWithoutTime = 64;

    /// <summary>The settle step's nudges, at most (<c>PoolEngine.NudgePasses</c>).</summary>
    private const int NudgePasses = 16;

    /// <summary>A ball's width.</summary>
    private const double Width = 20;

    /// <summary>More than any push towards the centre takes (in the engine, a ball at the centre is pushed for ever).</summary>
    private const int MaxShifts = 100_000;

    /// <summary>How much further apart than a ball's width the settle step nudges a pair (1/256 of a pixel).</summary>
    private const double NudgeMargin = 256.0 / 65536;

    private const int EventCapacity = 4096;

    private readonly ReferenceBall[] _balls;
    private readonly ReferenceBall[] _inPlay;
    private readonly ReferenceEvent[] _events = new ReferenceEvent[EventCapacity];
    private int _inPlayCount;
    private int _eventCount;
    private bool _moving;
    private bool _currentlyMoving;
    private bool _railBusy;

    private ReferenceTable(PoolGame game)
    {
        var context = game.Context;
        var geometry = context.Geometry;

        if (!context.BallParametersLoaded)
        {
            throw new InvalidOperationException("The table's ball parameters aren't loaded yet.");
        }

        if (context.LegacySettleTiming || context.LegacyOverlapPassThrough || context.LegacyTouchingPassThrough
            || context.LegacyOutOfBoundsFix || context.LegacyCushionBounce || context.LegacySettleSeparation
            || context.LegacyPocketSweep || context.LegacyCushionCrossing || context.LegacySpinTransfer || context.LegacyCushionEnds || context.LegacyPocketBoxes || context.LegacyPocketArea || context.LegacyHintRoll || context.LegacySlideCrawl || context.LegacyExactRack || context.LegacyBreakPower)
        {
            throw new NotSupportedException("The reference is the model with every legacy switch off.");
        }

        var obstacles = context.EngineObstacles ?? geometry.Obstacles;
        Cushions = new ReferenceCushion[obstacles.Length];

        for (var i = 0; i < obstacles.Length; i++)
        {
            var obstacle = obstacles[i];

            if (obstacle.IsBall || obstacle.Segment is null || obstacle.Normal is null)
            {
                throw new NotSupportedException("The reference has cushion segments only.");
            }

            var segment = obstacle.Segment;
            Cushions[i] = new ReferenceCushion(i, segment.X1.ToDouble(), segment.Y1.ToDouble(), segment.X2.ToDouble(), segment.Y2.ToDouble(), obstacle.Row[5], obstacle.Row[6]);

            // The engine's normal (by its table trigonometry) must be the same one, give or take its rounding.
            var normal = Cushions[i].Normal;

            if (normal.X * obstacle.Normal.X.ToDouble() + normal.Y * obstacle.Normal.Y.ToDouble() < 0.999)
            {
                throw new InvalidOperationException($"Cushion {i}: the reference's normal {normal} isn't the engine's.");
            }
        }

        var pockets = game.Engine.Slots ?? geometry.Pockets;
        Pockets = new ReferencePocket[pockets.Length];

        for (var i = 0; i < pockets.Length; i++)
        {
            if (pockets[i].Index != i)
            {
                throw new InvalidOperationException($"Pocket {i} has index {pockets[i].Index}.");
            }

            Pockets[i] = new ReferencePocket(pockets[i].X.ToDouble(), pockets[i].Y.ToDouble(), pockets[i].Radius.ToDouble());
        }

        PocketBoxes = new ReferenceArea[context.PocketBoxesInUse.Length];

        for (var i = 0; i < PocketBoxes.Length; i++)
        {
            PocketBoxes[i] = Area(context.PocketBoxesInUse[i]);
        }

        InArea = Area(context.InArea);
        PlayAreaBalls = Area(geometry.PlayAreaBalls);
        BounceArea = new ReferenceArea(context.BounceArea.Left, context.BounceArea.Top, context.BounceArea.Width, context.BounceArea.Height);
        PocketArea = new ReferenceArea(context.PocketAreaInUse.Left, context.PocketAreaInUse.Top, context.PocketAreaInUse.Width, context.PocketAreaInUse.Height);

        // The settle step pushes towards the play area's centre (the engine's _playArea is PlayAreaBalls).
        var playArea = geometry.PlayAreaBalls;
        CenterX = (playArea.Left + playArea.Width / 2).ToDouble();
        CenterY = (playArea.Top + playArea.Height / 2).ToDouble();

        LinearFriction = context.LinearFriction.ToDouble();
        SlideFrictionFactor = context.SlideFrictionFactor.ToDouble();
        SpinTransferFactor = context.SpinTransferFactor.ToDouble();
        RotationFriction = context.RotationFriction.ToDouble();
        SideRotationFriction = context.SideRotationFriction.ToDouble();
        CushionRollLossFactor = context.CushionRollLossFactor.ToDouble();
        CushionSpinFactor = context.CushionSpinFactor.ToDouble();
        Half = context.Half.ToDouble();
        Tenth = context.Tenth.ToDouble();
        Quarter = context.Quarter.ToDouble();

        var balls = game.Engine.Balls;
        _balls = new ReferenceBall[balls.Length];
        _inPlay = new ReferenceBall[balls.Length];

        for (var i = 0; i < balls.Length; i++)
        {
            if (balls[i].Index != i)
            {
                throw new InvalidOperationException($"Ball {i} has index {balls[i].Index}.");
            }

            _balls[i] = new ReferenceBall(i);
        }
    }

    public ReferenceCushion[] Cushions { get; }

    public ReferencePocket[] Pockets { get; }

    /// <summary>The pockets' boxes: a ball outside the table there is over a pocket, not inside a cushion.</summary>
    public ReferenceArea[] PocketBoxes { get; }

    /// <summary>Inside it, a ball can't be in a cushion (<c>PoolContext.InArea</c>).</summary>
    public ReferenceArea InArea { get; }

    /// <summary>Where ball centres may be (<c>TableGeometry.PlayAreaBalls</c>).</summary>
    public ReferenceArea PlayAreaBalls { get; }

    /// <summary>Inside it (whole pixels) no cushion can be reached this tick (<c>PoolContext.BounceArea</c>).</summary>
    public ReferenceArea BounceArea { get; }

    /// <summary>Inside it (whole pixels) no pocket can be reached (<c>PoolContext.PocketAreaInUse</c>).</summary>
    public ReferenceArea PocketArea { get; }

    public double CenterX { get; }

    public double CenterY { get; }

    public double LinearFriction { get; }

    public double SlideFrictionFactor { get; }

    public double SpinTransferFactor { get; }

    public double RotationFriction { get; }

    public double SideRotationFriction { get; }

    public double CushionRollLossFactor { get; }

    public double CushionSpinFactor { get; }

    public double Half { get; }

    public double Tenth { get; }

    public double Quarter { get; }

    /// <summary>Every ball, by index.</summary>
    public IReadOnlyList<ReferenceBall> Balls => _balls;

    /// <summary>The balls in play, in the engine's order (which decides ties).</summary>
    public ReadOnlySpan<ReferenceBall> InPlay => _inPlay.AsSpan(0, _inPlayCount);

    /// <summary>What happened in the last <see cref="Tick"/>.</summary>
    public ReadOnlySpan<ReferenceEvent> Events => _events.AsSpan(0, _eventCount);

    /// <summary>Events the last tick had no room for.</summary>
    public int EventsDropped { get; private set; }

    /// <summary>Anything moving or spinning, or the rail busy, after the last tick (<c>PoolEngine.Moving</c>).</summary>
    public bool Moving => _moving;

    /// <summary>The reference of <paramref name="game"/>'s table (its geometry and constants), loaded with its state.</summary>
    public static ReferenceTable From(PoolGame game)
    {
        var table = new ReferenceTable(game);
        table.Load(game);

        return table;
    }

    /// <summary>The engine's whole state that the next tick of the play area reads, exactly.</summary>
    public void Load(PoolGame game)
    {
        var engine = game.Engine;
        var balls = engine.Balls;

        for (var i = 0; i < balls.Length; i++)
        {
            _balls[i].LoadFrom(balls[i]);
        }

        var inPlay = engine.BallsInPlayArea;
        _inPlayCount = inPlay.Count;

        for (var i = 0; i < inPlay.Count; i++)
        {
            _inPlay[i] = _balls[inPlay[i].Index];
        }

        _moving = engine.Moving;
        _currentlyMoving = engine.CurrentlyMoving;
        _railBusy = engine.PendingRailBalls.Count != 0 || engine.RollingRailBalls.Count != 0;
        _eventCount = 0;
        EventsDropped = 0;
    }

    /// <summary>One tick (<c>PoolEngine.HandleTimer</c>) of the play area, the settle step when the table stops included.</summary>
    public void Tick()
    {
        _eventCount = 0;
        EventsDropped = 0;

        if (AtRest())
        {
            _moving = false;

            return;
        }

        IteratePlayArea();
        var movingNow = _railBusy;

        foreach (var ball in _balls)
        {
            movingNow |= ball.HasMotion;
        }

        if (!movingNow && _moving)
        {
            SeparateOverlappingBalls();
        }

        _moving = movingNow;
    }

    internal void Record(ReferenceEventKind kind, int ball, int other)
    {
        if (_eventCount == EventCapacity)
        {
            EventsDropped++;

            return;
        }

        _events[_eventCount++] = new ReferenceEvent(kind, ball, other);
    }

    private static ReferenceArea Area(FixedRectangle area) =>
        new(area.Left.ToDouble(), area.Top.ToDouble(), area.Width.ToDouble(), area.Height.ToDouble());

    /// <summary>Nothing moves, spins or waits for the rail (<c>PoolEngine.TickAtRest</c>): the tick changes nothing.</summary>
    private bool AtRest()
    {
        if (_moving || _currentlyMoving || _railBusy)
        {
            return false;
        }

        foreach (var ball in _balls)
        {
            if (ball.HasMotion)
            {
                return false;
            }
        }

        return true;
    }

    private void RemoveInPlayAt(int index)
    {
        _inPlayCount--;
        Array.Copy(_inPlay, index + 1, _inPlay, index, _inPlayCount - index);
        _inPlay[_inPlayCount] = null!;
    }

    /// <summary>One tick of the play area (<c>PoolEngine.IteratePlayArea</c>): step by step, to each earliest event.</summary>
    private void IteratePlayArea()
    {
        var minTimeToBall = 1.0;
        var minTimeToObstacle = 1.0;
        var remaining = 1.0;
        var stepsWithoutTime = 0;

        while (remaining > 0)
        {
            // As the engine's list: a ball removed while going through it by index skips the next one.
            for (var pocketCheckIndex = 0; pocketCheckIndex < _inPlayCount; pocketCheckIndex++)
            {
                var ball = _inPlay[pocketCheckIndex];
                ball.CheckSlots(this);

                if (!ball.OnTable)
                {
                    RemoveInPlayAt(pocketCheckIndex);
                    _railBusy = true;
                    Record(ReferenceEventKind.Pocketed, ball.Index, ball.PocketIndex);
                }
            }

            ReferenceBall? cushionBall = null;
            ReferenceBall? collidedB = null;
            ReferenceBall? collidedA = null;

            for (var outerIndex = 0; outerIndex < _inPlayCount; outerIndex++)
            {
                var ballJ = _inPlay[outerIndex];
                var timeToObstacle = ballJ.TimeToObstacle(this);

                if (timeToObstacle < minTimeToObstacle && timeToObstacle < remaining && timeToObstacle >= 0)
                {
                    minTimeToObstacle = timeToObstacle;
                    cushionBall = ballJ;
                }

                for (var innerIndex = 0; innerIndex < outerIndex; innerIndex++)
                {
                    var ballI = _inPlay[innerIndex];
                    var timeToBall = ballJ.TimeToBall(ballI);

                    if (timeToBall <= minTimeToBall && timeToBall > 0 && timeToBall <= remaining)
                    {
                        minTimeToBall = timeToBall;
                        collidedA = ballJ;
                        collidedB = ballI;
                    }
                }
            }

            var step = Math.Min(Math.Min(minTimeToBall, remaining), minTimeToObstacle);

            if (step == 0 && ++stepsWithoutTime > MaxStepsWithoutTime)
            {
                step = Hair;
                Record(ReferenceEventKind.StepGuard, -1, -1);
            }

            var anyMotion = false;

            for (var advanceIndex = 0; advanceIndex < _inPlayCount; advanceIndex++)
            {
                if (_inPlay[advanceIndex].Advance(step, this))
                {
                    anyMotion = true;
                }
            }

            if (_currentlyMoving && !anyMotion)
            {
                SeparateOverlappingBalls();
            }

            _currentlyMoving = anyMotion;

            if (minTimeToObstacle == step && cushionBall is not null)
            {
                Record(step == 0 ? ReferenceEventKind.CushionOnLine : ReferenceEventKind.Cushion, cushionBall.Index, cushionBall.CushionIndex);
                cushionBall.ResolveCushionCollision(this);
            }

            if (minTimeToBall == step && collidedB is not null && collidedA is not null)
            {
                Record(ReferenceEventKind.BallCollision, collidedA.Index, collidedB.Index);
                var velocityB = collidedB.Velocity;
                var velocityA = collidedA.Velocity;

                if (collidedB.Index < collidedA.Index)
                {
                    collidedB.ResolveBallCollision(collidedA, velocityA, this);
                    collidedA.ResolveBallCollision(collidedB, velocityB, this);
                }
                else
                {
                    collidedA.ResolveBallCollision(collidedB, velocityB, this);
                    collidedB.ResolveBallCollision(collidedA, velocityA, this);
                }
            }

            minTimeToObstacle = minTimeToBall = remaining -= step;
        }

        DropCaughtBalls();

        for (var positionIndex = 0; positionIndex < _inPlayCount; positionIndex++)
        {
            _inPlay[positionIndex].NextPosition(this);
        }
    }

    /// <summary>The balls caught over a pocket in the tick's last step drop in now (<c>PoolEngine.DropCaughtBalls</c>).</summary>
    private void DropCaughtBalls()
    {
        for (var index = 0; index < _inPlayCount; index++)
        {
            var ball = _inPlay[index];

            if (!ball.CaughtOverPocket)
            {
                continue;
            }

            ball.CaughtOverPocket = false;

            for (var pocket = 0; pocket < Pockets.Length; pocket++)
            {
                if (Pockets[pocket].Captures(ball.X, ball.Y))
                {
                    ball.DropInto(this, pocket);
                    RemoveInPlayAt(index--);
                    _railBusy = true;
                    Record(ReferenceEventKind.Pocketed, ball.Index, pocket);

                    break;
                }
            }
        }
    }

    /// <summary>
    /// The settle step (<c>PoolEngine.SeparateOverlappingBalls</c>): balls nudged apart, then each still overlapping
    /// another by half a pixel pushed towards the centre.
    /// </summary>
    private void SeparateOverlappingBalls()
    {
        Record(ReferenceEventKind.Settled, -1, -1);
        NudgeApart();
        var overlapping = Width - 0.5;

        for (var firstIndex = 0; firstIndex < _inPlayCount - 1; firstIndex++)
        {
            var ball = _inPlay[firstIndex];

            for (var secondIndex = firstIndex + 1; secondIndex < _inPlayCount; secondIndex++)
            {
                if (ball.Distance(_inPlay[secondIndex]) < overlapping)
                {
                    ShiftFromIntersect(ball);
                }
            }
        }
    }

    /// <summary>Pairs closer than a ball's width moved apart along their centres' line (<c>PoolEngine.NudgeApart</c>).</summary>
    private void NudgeApart()
    {
        for (var pass = 0; pass < NudgePasses; pass++)
        {
            var nudged = false;

            for (var firstIndex = 0; firstIndex < _inPlayCount - 1; firstIndex++)
            {
                var ball = _inPlay[firstIndex];

                for (var secondIndex = firstIndex + 1; secondIndex < _inPlayCount; secondIndex++)
                {
                    var other = _inPlay[secondIndex];
                    var apartX = other.X - ball.X;
                    var apartY = other.Y - ball.Y;

                    if (Math.Abs(apartX) >= Width || Math.Abs(apartY) >= Width)
                    {
                        continue;
                    }

                    var distance = ball.Distance(other);

                    if (distance >= Width)
                    {
                        continue;
                    }

                    if (distance == 0)
                    {
                        (apartX, apartY, distance) = (1, 0, 1);
                    }

                    var half = (Width - distance) / 2 + NudgeMargin;
                    var stepX = apartX * half / distance;
                    var stepY = apartY * half / distance;
                    Nudge(ball, -stepX, -stepY);
                    Nudge(other, stepX, stepY);
                    Record(ReferenceEventKind.Nudged, ball.Index, other.Index);
                    nudged = true;
                }
            }

            if (!nudged)
            {
                return;
            }
        }
    }

    /// <summary>A ball moved by (stepX, stepY), kept in the play area if it was in it (<c>PoolEngine.Nudge</c>).</summary>
    private void Nudge(ReferenceBall ball, double stepX, double stepY)
    {
        var area = PlayAreaBalls;
        var x = ball.X + stepX;
        var y = ball.Y + stepY;

        if (area.Contains(ball.X, ball.Y))
        {
            x = Inside(x, area.Left, area.Width);
            y = Inside(y, area.Top, area.Height);
        }

        ball.X = x;
        ball.Y = y;
    }

    private static double Inside(double value, double start, double length) =>
        value < start ? start : value >= start + length ? start + length - Hair : value;

    /// <summary>A ball pushed towards the centre, a pixel at a time, until it overlaps no other (<c>PoolEngine.ShiftFromIntersect</c>).</summary>
    private void ShiftFromIntersect(ReferenceBall ball)
    {
        var towardsCenter = new ReferenceVector(CenterX - ball.X, CenterY - ball.Y).Unit;
        Record(ReferenceEventKind.Shifted, ball.Index, -1);

        for (var shift = 0; shift < MaxShifts; shift++)
        {
            var overlapping = false;

            for (var i = 0; i < _inPlayCount; i++)
            {
                var other = _inPlay[i];

                if (!ReferenceEquals(ball, other) && ball.Distance(other) < Width)
                {
                    overlapping = true;
                }
            }

            if (!overlapping)
            {
                return;
            }

            ball.X += towardsCenter.X;
            ball.Y += towardsCenter.Y;
        }
    }
}
