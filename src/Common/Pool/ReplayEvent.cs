using System.Globalization;
using YPool.Common.Numerics;

namespace YPool.Common.Pool;

/// <summary>Something the engine did during a replayed shot.</summary>
/// <param name="Tick">The 15 ms step it happened in (1 = the first step after the strike).</param>
/// <param name="Ball">The ball concerned.</param>
/// <param name="What">"collision with ball 3", "cushion", "pocketed", or "jump" (a move bigger than any ball's speed).</param>
/// <param name="X">Where the step left the ball (for a jump: where it was before; 16.16).</param>
/// <param name="Y">See <paramref name="X"/>.</param>
/// <param name="Distance">For a jump: how far the ball was moved, in pixels.</param>
public sealed record ReplayEvent(int Tick, int Ball, string What, Fixed X, Fixed Y, double Distance = 0)
{
    /// <summary>A ball moved without its velocity carrying it there (a teleport, as seen on the table).</summary>
    public bool IsSuspicious => What == "jump";

    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"tick {Tick}: ball {Ball} {What} at ({X.ToFloat():0.###},{Y.ToFloat():0.###}){(Distance > 0 ? $", moved {Distance:0.###} px" : "")}");
}
