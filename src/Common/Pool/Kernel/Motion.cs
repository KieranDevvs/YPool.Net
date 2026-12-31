namespace YPool.Common.Pool.Kernel;

/// <summary>How a ball moves: its velocity a tick, the roll its velocity goes towards while it slides, and its side spin.</summary>
public readonly record struct Motion(Vec Velocity, Vec Roll, int Spin, bool Sliding);
