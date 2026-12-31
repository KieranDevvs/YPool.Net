namespace YPool.Common.Pool.Kernel;

/// <summary>The shot being played, or the last one.</summary>
/// <param name="Boost">The break's extra power.</param>
/// <param name="Report">What has happened in the shot so far.</param>
/// <param name="Struck">The ball the cue struck.</param>
/// <param name="Tick">The number of the next tick.</param>
public readonly record struct Stroke(Boost Boost, Report Report, int Struck, int Tick);
