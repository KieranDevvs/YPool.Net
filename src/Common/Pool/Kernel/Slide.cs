namespace YPool.Common.Pool.Kernel;

/// <summary>
/// What a slide looked like: how many ticks nothing else has changed it for, what its last tick left, and what its 1st, 2nd,
/// 4th, 8th tick and so on left (docs/divergences.md row 65).
/// </summary>
public readonly record struct Slide(int Ticks, int NextMark, Vec LastVelocity, Vec LastRoll, Vec MarkVelocity, Vec MarkRoll);
