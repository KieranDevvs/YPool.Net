namespace YPool.Common.Pool.Kernel;

/// <summary>A ball as a screen draws it: where it is to be seen, and its centre there.</summary>
public readonly record struct DrawnBall(Whereabouts Where, Vec Centre);
