namespace YPool.Common.Pool.Kernel;

/// <summary>A message from the player's screen. What it doesn't need is 0.</summary>
/// <param name="Kind">What the message is.</param>
/// <param name="Shot">The number of the shot it is for.</param>
/// <param name="Ball">The ball that was struck or placed.</param>
/// <param name="At">Where the cue's tip is, from that ball's centre; or where the ball was put.</param>
/// <param name="Spin">Where on the ball the tip strikes, from the middle.</param>
/// <param name="Hint">The first ball the shot leads to, or -1.</param>
/// <param name="Pocket">The pocket that is called.</param>
/// <param name="View">The cue and the mark, for the other screens.</param>
public readonly record struct Sent(SentKind Kind, int Shot, int Ball, Vec At, Vec Spin, int Hint, int Pocket, CueView View);
