namespace YPool.Common.Tests.Fuzz;

/// <summary>One shot of a <see cref="ShotBatch"/>: its rows are <see cref="Start"/> to <see cref="Start"/> + <see cref="Length"/>.</summary>
public sealed record BatchShot(FuzzShot Shot, int Start, int Length, bool Stopped);
