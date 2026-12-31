namespace YPool.Common.Pool.Kernel;

/// <summary>The balls of a table: where they are, where they were racked, and what goes with that.</summary>
public readonly record struct TableBalls(Balls Balls, Balls Racked, Deal Deal, Stroke Stroke);
