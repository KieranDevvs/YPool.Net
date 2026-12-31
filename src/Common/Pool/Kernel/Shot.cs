namespace YPool.Common.Pool.Kernel;

/// <summary>What happened in a shot, once every ball is still.</summary>
/// <param name="FirstHit">The first ball the struck ball touched, or -1.</param>
/// <param name="Cushion">Any ball touched a cushion.</param>
/// <param name="Potted">The balls that dropped.</param>
/// <param name="EightPocket">The pocket the 8 dropped in, if it did.</param>
/// <param name="RackUntouched">Every ball but the cue ball is still where it was racked.</param>
public readonly record struct Shot(int FirstHit, bool Cushion, uint Potted, int EightPocket, bool RackUntouched);
