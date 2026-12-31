using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using YPool.Common.Tests.Fuzz;
using YPool.Original.Pool;

namespace YPool.Common.Tests.Reference;

/// <summary>
/// Plays shots on the engine and, at every tick, the same tick on the reference loaded with the engine's state: what
/// the two make of each tick, side by side. A tick whose positions or velocities differ by more than
/// <see cref="Noticeable"/> is classified (<see cref="ReferenceDifferenceKind"/>) by what each did in it.
/// </summary>
public sealed class ReferenceComparison
{
    /// <summary>A difference worth classifying (pixels, or pixels a tick).</summary>
    public const double Noticeable = 0.01;

    /// <summary>The bounds of the distribution's buckets (pixels); the last bucket is everything above the last bound.</summary>
    public static readonly double[] Buckets = [0, 1e-6, 1e-5, 1e-4, 1e-3, 1e-2, 1e-1, 1, 10];

    private const int Kept = 10;
    private const int KeptByKind = 3;

    private readonly List<float> _positions = [];
    private readonly List<float> _velocities = [];
    private readonly List<(int Ball, string What)> _engineEvents = [];
    private readonly Dictionary<int, int> _obstacleIndex = [];
    private readonly List<(int Ball, int Cushion)> _engineCushions = [];
    private readonly List<(int First, int Second)> _engineCollisions = [];
    private readonly List<ReferenceTickDifference> _worst = [];
    private readonly Dictionary<ReferenceDifferenceKind, List<ReferenceTickDifference>> _worstByKind = [];
    private readonly Dictionary<ReferenceDifferenceKind, List<ReferenceTickDifference>> _simplestByKind = [];

    public int Shots { get; private set; }

    public int Ticks { get; private set; }

    /// <summary>Ticks after which the engine and the reference disagree on whether the table is still moving.</summary>
    public int MovingDisagreements { get; private set; }

    /// <summary>Noticeable ticks by kind.</summary>
    public int[] KindCounts { get; } = new int[Enum.GetValues<ReferenceDifferenceKind>().Length];

    /// <summary>Each tick's largest position difference of any ball.</summary>
    public IReadOnlyList<float> PositionDifferences => _positions;

    public IReadOnlyList<float> VelocityDifferences => _velocities;

    public IReadOnlyList<ReferenceTickDifference> Worst => _worst;

    public IReadOnlyDictionary<ReferenceDifferenceKind, List<ReferenceTickDifference>> WorstByKind => _worstByKind;

    /// <summary>Plays <paramref name="shot"/>, comparing every tick, until the engine stops (at most <paramref name="maxTicks"/>).</summary>
    public void Run(FuzzShot shot, int maxTicks = 20_000)
    {
        var game = OriginalShots.NewTable(shot);
        game.Context.Diagnostic = (ball, what, _, _) => _engineEvents.Add((ball.Index, what));

        // The engine's log has the collisions and cushions it resolved (its handler is told of every candidate).
        game.Engine.LogMessages = true;
        _obstacleIndex.Clear();

        for (var i = 0; i < game.Context.Geometry.Obstacles.Length; i++)
        {
            _obstacleIndex[game.Context.Geometry.Obstacles[i].Number] = i;
        }

        if (!OriginalShots.Strike(shot, game))
        {
            return;
        }

        Shots++;
        var reference = ReferenceTable.From(game);
        var engine = game.Engine;

        for (var tick = 0; tick < maxTicks && engine.MovingExist(); tick++)
        {
            reference.Load(game);
            reference.Tick();
            _engineEvents.Clear();
            engine.PhysicsLog.Clear();
            engine.HandleTimer(15);
            ReadLog(engine);
            Compare(shot, tick, game, reference);
        }

        game.Context.Diagnostic = null;
    }

    /// <summary>Adds another comparison's counts (runs in parallel are merged so).</summary>
    public void Merge(ReferenceComparison other)
    {
        Shots += other.Shots;
        Ticks += other.Ticks;
        MovingDisagreements += other.MovingDisagreements;
        _positions.AddRange(other._positions);
        _velocities.AddRange(other._velocities);

        for (var i = 0; i < KindCounts.Length; i++)
        {
            KindCounts[i] += other.KindCounts[i];
        }

        foreach (var difference in other._worst)
        {
            Keep(_worst, difference, Kept);
        }

        foreach (var (kind, differences) in other._worstByKind)
        {
            foreach (var difference in differences)
            {
                Keep(ByKind(kind), difference, KeptByKind);
            }
        }

        foreach (var (kind, differences) in other._simplestByKind)
        {
            foreach (var difference in differences)
            {
                KeepSimplest(Simplest(kind), difference);
            }
        }
    }

    /// <summary>The <paramref name="fraction"/> quantile of <paramref name="values"/>.</summary>
    public static double Quantile(IReadOnlyList<float> values, double fraction)
    {
        if (values.Count == 0)
        {
            return 0;
        }

        var sorted = values.ToArray();
        Array.Sort(sorted);

        return sorted[Math.Min(sorted.Length - 1, (int)(fraction * sorted.Length))];
    }

    /// <summary>The fraction of <paramref name="values"/> at most <paramref name="bound"/>.</summary>
    public static double FractionWithin(IReadOnlyList<float> values, double bound) =>
        values.Count == 0 ? 1 : values.Count(value => value <= bound) / (double)values.Count;

    /// <summary>The comparison, as lines to print.</summary>
    public IEnumerable<string> Summary()
    {
        var culture = CultureInfo.InvariantCulture;
        yield return string.Create(culture, $"{Shots} shots, {Ticks} ticks; table moving disagreed after {MovingDisagreements} ticks");

        foreach (var (name, values) in new[] { ("position (px)", _positions), ("velocity (px/tick)", _velocities) })
        {
            yield return string.Create(culture, $"per-tick largest {name} difference: median {Quantile(values, 0.5):G3}, 90% {Quantile(values, 0.9):G3}, "
                + $"99% {Quantile(values, 0.99):G3}, 99.9% {Quantile(values, 0.999):G3}, 99.99% {Quantile(values, 0.9999):G3}, max {Quantile(values, 1):G3}");
            var counts = new int[Buckets.Length + 1];

            foreach (var value in values)
            {
                var bucket = 0;

                while (bucket < Buckets.Length && value > Buckets[bucket])
                {
                    bucket++;
                }

                counts[bucket]++;
            }

            var line = new StringBuilder();

            for (var bucket = 0; bucket < counts.Length; bucket++)
            {
                var label = bucket == 0 ? "0" : bucket < Buckets.Length ? $"<={Buckets[bucket]:G1}" : $">{Buckets[^1]:G1}";
                line.Append(culture, $"{label}: {counts[bucket]} ({100.0 * counts[bucket] / Math.Max(1, values.Count):F3}%)  ");
            }

            yield return $"  {line}";
        }

        yield return string.Create(culture, $"ticks differing by more than {Noticeable} (position or velocity), by kind:");

        foreach (var kind in Enum.GetValues<ReferenceDifferenceKind>())
        {
            yield return string.Create(culture, $"  {kind}: {KindCounts[(int)kind]}");

            if (_worstByKind.TryGetValue(kind, out var examples))
            {
                foreach (var example in examples)
                {
                    yield return $"    worst: {example}";
                }
            }

            if (_simplestByKind.TryGetValue(kind, out var simplest))
            {
                foreach (var example in simplest)
                {
                    yield return $"    simplest: {example}";
                }
            }
        }

        yield return "the worst ticks:";

        foreach (var difference in _worst)
        {
            yield return $"  {difference}";
        }
    }

    private static void Keep(List<ReferenceTickDifference> list, ReferenceTickDifference difference, int count)
    {
        list.Add(difference);
        list.Sort((first, second) => Score(second).CompareTo(Score(first)));

        if (list.Count > count)
        {
            list.RemoveAt(list.Count - 1);
        }
    }

    /// <summary>Keeps the noticeable ticks with the fewest events (the easiest to look into).</summary>
    private static void KeepSimplest(List<ReferenceTickDifference> list, ReferenceTickDifference difference)
    {
        if (Score(difference) < 0.1)
        {
            return;
        }

        list.Add(difference);
        list.Sort((first, second) => Events(first).CompareTo(Events(second)));

        if (list.Count > KeptByKind)
        {
            list.RemoveAt(list.Count - 1);
        }
    }

    private static int Events(ReferenceTickDifference difference) =>
        difference.ReferenceEvents.Length + difference.EngineEvents.Length;

    private List<ReferenceTickDifference> Simplest(ReferenceDifferenceKind kind)
    {
        if (!_simplestByKind.TryGetValue(kind, out var list))
        {
            list = [];
            _simplestByKind[kind] = list;
        }

        return list;
    }

    private static double Score(ReferenceTickDifference difference) => Math.Max(difference.Position, difference.Velocity);

    private List<ReferenceTickDifference> ByKind(ReferenceDifferenceKind kind)
    {
        if (!_worstByKind.TryGetValue(kind, out var list))
        {
            list = [];
            _worstByKind[kind] = list;
        }

        return list;
    }

    private void Compare(FuzzShot shot, int tick, PoolGame game, ReferenceTable reference)
    {
        Ticks++;
        var engine = game.Engine;
        var pockets = game.Context.Geometry.Pockets;
        var largestPosition = 0.0;
        var largestVelocity = 0.0;
        var worstBall = -1;
        var worstScore = -1.0;

        for (var i = 0; i < engine.Balls.Length; i++)
        {
            var ball = engine.Balls[i];
            var model = reference.Balls[i];

            // A pocketed ball is at its pocket (the engine's may be on its way along the rail already).
            var (engineX, engineY) = ball.InSlot ? (pockets[ball.PocketIndex].X.ToDouble(), pockets[ball.PocketIndex].Y.ToDouble()) : (ball.X.ToDouble(), ball.Y.ToDouble());

            if (ball.InSlot && !model.OnTable)
            {
                continue;
            }

            var position = Math.Sqrt((model.X - engineX) * (model.X - engineX) + (model.Y - engineY) * (model.Y - engineY));
            var velocityX = model.VelocityX - ball.Velocity.X.ToDouble();
            var velocityY = model.VelocityY - ball.Velocity.Y.ToDouble();
            var velocity = Math.Sqrt(velocityX * velocityX + velocityY * velocityY);
            largestPosition = Math.Max(largestPosition, position);
            largestVelocity = Math.Max(largestVelocity, velocity);

            if (Math.Max(position, velocity) > worstScore)
            {
                worstScore = Math.Max(position, velocity);
                worstBall = i;
            }
        }

        _positions.Add((float)largestPosition);
        _velocities.Add((float)largestVelocity);

        if (reference.Moving != engine.Moving)
        {
            MovingDisagreements++;
        }

        if (worstScore <= Noticeable)
        {
            return;
        }

        var kind = Classify(engine, reference, worstBall);
        KindCounts[(int)kind]++;
        var difference = new ReferenceTickDifference(shot.Seed, shot.Number, tick, worstBall, largestPosition, largestVelocity, kind, Describe(reference), DescribeEngine());
        Keep(_worst, difference, Kept);
        Keep(ByKind(kind), difference, KeptByKind);
        KeepSimplest(Simplest(kind), difference);
    }

    private ReferenceDifferenceKind Classify(PoolEngine engine, ReferenceTable reference, int worstBall)
    {
        for (var i = 0; i < engine.Balls.Length; i++)
        {
            if (engine.Balls[i].InSlot != !reference.Balls[i].OnTable)
            {
                return ReferenceDifferenceKind.PocketedByOneOnly;
            }
        }

        if (!Balls(reference, ReferenceEventKind.CaughtOverPocket).SetEquals(Balls("caught over a pocket")))
        {
            return ReferenceDifferenceKind.CaughtByOneOnly;
        }

        var modelCollisions = new List<(int First, int Second)>();
        var modelCushions = new List<(int Ball, int Cushion)>();

        foreach (var happened in reference.Events)
        {
            if (happened.Kind == ReferenceEventKind.BallCollision)
            {
                modelCollisions.Add((Math.Min(happened.Ball, happened.Other), Math.Max(happened.Ball, happened.Other)));
            }
            else if (happened.Kind is ReferenceEventKind.Cushion or ReferenceEventKind.CushionOnLine)
            {
                modelCushions.Add((happened.Ball, happened.Other));
            }
        }

        modelCollisions.Sort();
        modelCushions.Sort();

        if (!modelCollisions.SequenceEqual(_engineCollisions.Order()))
        {
            return ReferenceDifferenceKind.CollisionByOneOnly;
        }

        if (!modelCushions.SequenceEqual(_engineCushions.Order()))
        {
            return ReferenceDifferenceKind.CushionByOneOnly;
        }

        if (!Balls(reference, ReferenceEventKind.PutBack).SetEquals(Balls("put back inside the cushion")))
        {
            return ReferenceDifferenceKind.PutBackByOneOnly;
        }

        var modelSettled = Balls(reference, ReferenceEventKind.Nudged);
        modelSettled.UnionWith(Balls(reference, ReferenceEventKind.Shifted));

        foreach (var happened in reference.Events)
        {
            if (happened.Kind == ReferenceEventKind.Nudged)
            {
                modelSettled.Add(happened.Other);
            }
        }

        var engineSettled = Balls("nudged apart");
        engineSettled.UnionWith(Balls("shift from intersect"));

        if (!modelSettled.SetEquals(engineSettled))
        {
            return ReferenceDifferenceKind.SettleByOneOnly;
        }

        foreach (var happened in reference.Events)
        {
            if (happened.Kind == ReferenceEventKind.SlideShortVector && happened.Ball == worstBall)
            {
                return ReferenceDifferenceKind.ShortVectorDirection;
            }
        }

        foreach (var happened in reference.Events)
        {
            if (happened.Kind == ReferenceEventKind.SlideThreshold && happened.Ball == worstBall)
            {
                return ReferenceDifferenceKind.FrictionThreshold;
            }
        }

        for (var i = 0; i < engine.Balls.Length; i++)
        {
            if (!engine.Balls[i].InSlot && engine.Balls[i].IsMoving != reference.Balls[i].IsMoving)
            {
                return ReferenceDifferenceKind.StoppedByOneOnly;
            }
        }

        for (var i = 0; i < engine.Balls.Length; i++)
        {
            if (!engine.Balls[i].InSlot && engine.Balls[i].Sliding != reference.Balls[i].Sliding)
            {
                return ReferenceDifferenceKind.SlidingByOneOnly;
            }
        }

        var cushion = false;
        var collision = false;
        var placement = false;

        foreach (var happened in reference.Events)
        {
            if (happened.Ball != worstBall && !(happened.Kind == ReferenceEventKind.Nudged && happened.Other == worstBall)
                && !(happened.Kind == ReferenceEventKind.BallCollision && happened.Other == worstBall))
            {
                continue;
            }

            cushion |= happened.Kind is ReferenceEventKind.Cushion or ReferenceEventKind.CushionOnLine;
            collision |= happened.Kind == ReferenceEventKind.BallCollision;
            placement |= happened.Kind is ReferenceEventKind.PutBack or ReferenceEventKind.CaughtOverPocket or ReferenceEventKind.Nudged or ReferenceEventKind.Shifted;
        }

        return cushion ? ReferenceDifferenceKind.CushionBounce
            : collision ? ReferenceDifferenceKind.BallCollision
            : placement ? ReferenceDifferenceKind.Placement
            : ReferenceDifferenceKind.Rounding;
    }

    /// <summary>The collisions (<c>cb1</c>, <c>cb2</c>) and cushions (<c>clS</c>) the engine's tick resolved, from its log.</summary>
    private void ReadLog(PoolEngine engine)
    {
        _engineCushions.Clear();
        _engineCollisions.Clear();

        foreach (var line in engine.PhysicsLog)
        {
            if (line.StartsWith("clS Ball ", StringComparison.Ordinal))
            {
                var number = line.IndexOf(" num ", StringComparison.Ordinal) + " num ".Length;
                var obstacle = int.Parse(line.AsSpan(number, line.IndexOf(' ', number) - number), CultureInfo.InvariantCulture);
                _engineCushions.Add((BallIn(line, 0), _obstacleIndex[obstacle]));
            }
            else if (line.StartsWith("cb1Ball ", StringComparison.Ordinal))
            {
                var first = BallIn(line, 0);
                var second = BallIn(line, line.IndexOf("cb2", StringComparison.Ordinal));
                _engineCollisions.Add((Math.Min(first, second), Math.Max(first, second)));
            }
        }
    }

    /// <summary>The index of the first ball written (<c>Ball n(</c>) in <paramref name="line"/> from <paramref name="from"/>.</summary>
    private static int BallIn(string line, int from)
    {
        var start = line.IndexOf("Ball ", from, StringComparison.Ordinal) + "Ball ".Length;

        return int.Parse(line.AsSpan(start, line.IndexOf('(', start) - start), CultureInfo.InvariantCulture);
    }

    private static HashSet<int> Balls(ReferenceTable reference, ReferenceEventKind kind)
    {
        var balls = new HashSet<int>();

        foreach (var happened in reference.Events)
        {
            if (happened.Kind == kind)
            {
                balls.Add(happened.Ball);
            }
        }

        return balls;
    }

    private HashSet<int> Balls(string prefix)
    {
        var balls = new HashSet<int>();

        foreach (var (ball, what) in _engineEvents)
        {
            if (what.StartsWith(prefix, StringComparison.Ordinal))
            {
                balls.Add(ball);
            }
        }

        return balls;
    }

    private static string Describe(ReferenceTable reference)
    {
        var text = new StringBuilder();

        foreach (var happened in reference.Events)
        {
            text.Append(CultureInfo.InvariantCulture, $"{(text.Length == 0 ? "" : ", ")}{happened.Kind} {happened.Ball}");

            if (happened.Other >= 0)
            {
                text.Append(CultureInfo.InvariantCulture, $"/{happened.Other}");
            }
        }

        return text.ToString();
    }

    /// <summary>The engine's tick: what it resolved, then what it moved or dropped (its candidates left out).</summary>
    private string DescribeEngine() => string.Join(", ", _engineCollisions.Select(pair => $"BallCollision {pair.First}/{pair.Second}")
        .Concat(_engineCushions.Select(hit => $"Cushion {hit.Ball}/{hit.Cushion}"))
        .Concat(_engineEvents.Where(happened => happened.What is not "cushion" && !happened.What.StartsWith("collision", StringComparison.Ordinal))
            .Select(happened => $"{happened.What} {happened.Ball}")));
}
