namespace YPool.Common.Pool.Kernel;

/// <summary>What has happened in a shot so far.</summary>
/// <param name="FirstHit">The first ball the struck ball touched, or -1.</param>
/// <param name="Cushion">Any ball touched a cushion.</param>
/// <param name="Potted">The balls that dropped.</param>
/// <param name="EightPocket">The pocket the 8 dropped in, or -1.</param>
public readonly record struct Report(int FirstHit, bool Cushion, uint Potted, int EightPocket);
