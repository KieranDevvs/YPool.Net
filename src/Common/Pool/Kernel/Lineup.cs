namespace YPool.Common.Pool.Kernel;

/// <summary>What the controls go by of the game, as the screen last heard of it.</summary>
/// <param name="Shot">The number of the shot, if it is this player's to make and their clock still runs, or 0.</param>
/// <param name="AnyBall">Training: they may strike any ball on the table.</param>
/// <param name="Movable">The balls they may move, as a <see cref="BallSet"/>.</param>
/// <param name="BehindLine">It must stay behind the line.</param>
/// <param name="Calls">They may call a pocket.</param>
/// <param name="Target">The ball that must be hit first, or -1: a cue is laid to point at it.</param>
public readonly record struct Lineup(int Shot, bool AnyBall, uint Movable, bool BehindLine, bool Calls, int Target);
