namespace YPool.Common.Pool.Kernel;

/// <summary>
/// The potted balls, on the rail under the table. Every table works it out in the same way from the same order of pots, so it is
/// the same on all of them.
/// </summary>
/// <param name="Line">The balls on the rail.</param>
/// <param name="Out">How many balls of <paramref name="Line"/> count.</param>
/// <param name="Queue">The balls that wait.</param>
/// <param name="Waiting">How many balls of <paramref name="Queue"/> count.</param>
/// <param name="Ticks">Since a ball was last let out, or the last strike: the next goes at <see cref="Rail.Interval"/>.</param>
public readonly record struct RailState(RailLine Line, int Out, RailQueue Queue, int Waiting, int Ticks);
