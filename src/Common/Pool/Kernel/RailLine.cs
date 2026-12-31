using System.Runtime.CompilerServices;

namespace YPool.Common.Pool.Kernel;

/// <summary>The balls on the rail, in the order they were let onto it.</summary>
[InlineArray(16)]
public struct RailLine
{
    private RailBall _first;
}
