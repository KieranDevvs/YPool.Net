namespace YPool.Original.Pool;

/// <summary>A ball's position, velocity and radius (raw 16.16) and whether it carries an aimer's hint, for the engine's pair test.</summary>
internal readonly record struct PairState(int X, int Y, int VelocityX, int VelocityY, int Radius, bool Hinted);
