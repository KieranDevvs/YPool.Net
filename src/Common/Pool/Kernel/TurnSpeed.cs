namespace YPool.Common.Pool.Kernel;

/// <summary>How fast the arrow keys turn the cue, as the player set it.</summary>
/// <param name="Tap">The units a tap turns it: 0.00025 radians each.</param>
/// <param name="Most">The units each step turns it once the key has been down for long enough.</param>
/// <param name="Delay">When it starts to turn faster, in milliseconds.</param>
/// <param name="Ramp">How long after that it takes to reach the most.</param>
public readonly record struct TurnSpeed(int Tap, int Most, int Delay, int Ramp);
