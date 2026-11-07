namespace YPool.Common.Tests.Reference;

/// <summary>Why a tick of the engine differs from the reference's, in the order they're looked for.</summary>
public enum ReferenceDifferenceKind
{
    /// <summary>A ball dropped into a pocket in one and not the other.</summary>
    PocketedByOneOnly,

    /// <summary>A ball's path was caught over a pocket in one and not the other.</summary>
    CaughtByOneOnly,

    /// <summary>The balls that collided (and how often) differ.</summary>
    CollisionByOneOnly,

    /// <summary>The cushions hit (which ball, which cushion, how often) differ.</summary>
    CushionByOneOnly,

    /// <summary>A ball was put back inside a cushion in one and not the other.</summary>
    PutBackByOneOnly,

    /// <summary>The settle step moved balls in one and not the other.</summary>
    SettleByOneOnly,

    /// <summary>
    /// The ball's friction step made a decision nearer its threshold than 16.16 can tell
    /// (<see cref="ReferenceEventKind.SlideThreshold"/>), so the engine may have taken the other branch.
    /// </summary>
    FrictionThreshold,

    /// <summary>
    /// The ball's friction step tested the direction of a vector shorter than a quarter of a pixel
    /// (<see cref="ReferenceEventKind.SlideShortVector"/>), which 16.16 gets wrong, and so may have taken the other branch.
    /// </summary>
    ShortVectorDirection,

    /// <summary>A ball stopped (its velocity zero) in one and not the other: a speed threshold.</summary>
    StoppedByOneOnly,

    /// <summary>A ball stopped sliding in one and not the other: the 1/256 pixel grid of <c>EqualsCoarse</c>.</summary>
    SlidingByOneOnly,

    /// <summary>The same events; the ball that differs most bounced off a cushion (the table trigonometry).</summary>
    CushionBounce,

    /// <summary>The same events; the ball that differs most collided with another.</summary>
    BallCollision,

    /// <summary>The same events; the ball that differs most was put back, caught or settled.</summary>
    Placement,

    /// <summary>The same events, none of them the ball's: friction and the steps, rounded.</summary>
    Rounding,
}
