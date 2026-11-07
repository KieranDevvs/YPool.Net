namespace YPool.Common.Tests.Fuzz;

/// <summary>What a fuzzed shot must never do.</summary>
public enum FuzzViolationKind
{
    /// <summary>A ball moved further in a tick than its speed could carry it (a teleport).</summary>
    Jump,

    /// <summary>Two balls on the table overlapping.</summary>
    Overlap,

    /// <summary>A ball on the table outside it: past the cushions, and not in a pocket's mouth.</summary>
    OffTable,

    /// <summary>A ball faster than the strike could make anything go (its spin counted).</summary>
    SpeedUp,

    /// <summary>The balls still moving after <see cref="ShotBatch.MaxTicks"/> ticks.</summary>
    NeverStopped,

    /// <summary>The same shot played again went differently.</summary>
    Nondeterministic,
}
