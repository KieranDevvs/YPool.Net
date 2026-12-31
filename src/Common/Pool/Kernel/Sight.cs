namespace YPool.Common.Pool.Kernel;

/// <summary>What lies ahead of a ball along a line: the first ball it would touch, or none, and where its centre is by then.</summary>
public readonly record struct Sight(int Ball, Vec End);
