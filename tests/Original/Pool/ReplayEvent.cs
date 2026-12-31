using System;
using System.Globalization;
using YPool.Original.Numerics;

namespace YPool.Original.Pool;

/// <summary>Something the engine did during a replayed shot.</summary>
/// <param name="Tick">The 15 ms step it happened in (1 = the first step after the strike).</param>
/// <param name="Ball">The ball concerned.</param>
/// <param name="What">"collision with ball 3", "cushion", "pocketed", "out-of-bounds fix", "shift from intersect (was
/// overlapping ball 9)", "placed clear of overlap", or "jump" (a move bigger than any ball's speed, with no fix-up).</param>
/// <param name="X">Where the ball was (for a fix-up or jump: before it; 16.16).</param>
/// <param name="Y">See <paramref name="X"/>.</param>
/// <param name="Distance">For a fix-up or jump: how far the ball was moved, in pixels.</param>
public sealed record ReplayEvent(int Tick, int Ball, string What, Fixed X, Fixed Y, double Distance = 0)
{
    /// <summary>A ball moved without its velocity carrying it there (a teleport, as seen on the table).</summary>
    public bool IsSuspicious => IsFixUp(What) || What == "jump";

    /// <summary>One of the engine's own direct moves (see <see cref="PoolContext.Diagnostic"/>).</summary>
    public static bool IsFixUp(string what) =>
        what is "out-of-bounds fix" or "placed clear of overlap" || what.StartsWith("shift from intersect", StringComparison.Ordinal);

    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"tick {Tick}: ball {Ball} {What} at ({X.ToFloat():0.###},{Y.ToFloat():0.###}){(Distance > 0 ? $", moved {Distance:0.###} px" : "")}");
}
