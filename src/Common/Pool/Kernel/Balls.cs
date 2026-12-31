using System.Runtime.CompilerServices;

namespace YPool.Common.Pool.Kernel;

/// <summary>The balls, by number. The cue ball is 0.</summary>
[InlineArray(16)]
public struct Balls
{
    private Ball _first;
}
