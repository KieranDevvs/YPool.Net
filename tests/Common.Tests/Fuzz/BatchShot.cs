namespace YPool.Common.Tests.Fuzz;

/// <summary>
/// One shot of a <see cref="ShotBatch"/>: its rows are <see cref="Start"/> to <see cref="Start"/> + <see cref="Length"/>.
/// <see cref="StrikeSpeed"/> is the fastest any ball can come to go (pixels a tick): the fastest just after the strike,
/// counting what its spin adds once it rolls.
/// </summary>
public sealed record BatchShot(FuzzShot Shot, int Start, int Length, bool Stopped, float StrikeSpeed);
