using System.Collections.Immutable;

namespace YPool.Common.Pool.Kernel;

/// <summary>A result that somebody hasn't heard yet.</summary>
/// <param name="Result">What there is to tell.</param>
/// <param name="Who">Who still has to be told.</param>
public readonly record struct Untold(Result Result, ImmutableHashSet<int> Who);
