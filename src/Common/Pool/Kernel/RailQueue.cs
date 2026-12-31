using System.Runtime.CompilerServices;

namespace YPool.Common.Pool.Kernel;

/// <summary>The balls waiting to be let onto the rail. The last one goes first.</summary>
[InlineArray(16)]
public struct RailQueue
{
    private int _first;
}
