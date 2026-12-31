namespace YPool.Common.Pool.Kernel;

/// <summary>A hand's hold on one of the controls.</summary>
/// <param name="Grip">What the hand is doing.</param>
/// <param name="Hand">Which hand: each finger, and each button of the mouse, has a number of its own.</param>
/// <param name="Finger">It is a finger, not the mouse.</param>
/// <param name="From">Where it took hold.</param>
/// <param name="Last">Turning: from the ball to where the finger last was.</param>
/// <param name="Was">Where what it holds was then: the cue, the spin mark or the ball.</param>
/// <param name="Pull">The pull there was then.</param>
/// <param name="Moved">It has moved far enough not to be a click or a tap.</param>
/// <param name="Ball">The ball that a tap would put the cue on, or -1.</param>
/// <param name="Pocket">The pocket that a click or a tap would call, or -1.</param>
public readonly record struct Hold(Grip Grip, int Hand, bool Finger, Vec From, Vec Last, Vec Was, int Pull, bool Moved, int Ball, int Pocket);
