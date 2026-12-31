namespace YPool.Original.Pool;

/// <summary>What hit what, for the sounds.</summary>
public enum CollisionKind
{
    /// <summary>Two balls, hard.</summary>
    Ball = 0,

    /// <summary>Two balls, gently.</summary>
    SoftBall = 1,
    Cushion = 2,

    /// <summary>The cue struck the cue ball.</summary>
    Cue = 3,

    /// <summary>A ball dropped into a pocket (the client's drawing reports it).</summary>
    Pocket = 4,
}
