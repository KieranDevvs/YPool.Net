namespace YPool.Common.Pool.Kernel;

/// <summary>What else a move says.</summary>
/// <param name="Tip">Where the cue's tip is, from the ball's centre.</param>
/// <param name="Offset">Where on the ball it strikes, from the middle (the spin).</param>
/// <param name="Hint">The first ball it leads to, or <see cref="Aiming.NoBall"/>.</param>
/// <param name="Place">Where a ball is put.</param>
public readonly record struct Aim(Vec Tip, Vec Offset, int Hint, Vec Place);
