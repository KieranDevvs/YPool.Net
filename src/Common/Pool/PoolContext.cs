using System;
using System.Linq;
using YPool.Common.Numerics;
namespace YPool.Common.Pool;

/// <summary>
/// State that the original kept in <b>static</b> fields of <c>PoolBall</c>, <c>PoolEngine</c>,
/// <c>PoolSetup</c> and <c>Obstacle</c>. In the original this state was shared by every table in the process
/// (so on the server, concurrent tables could disturb each other's opening-break boost);
/// here each table owns one. A context lives as long as the original's process would have: several consecutive
/// games on one table share it, exactly as consecutive games shared the original's statics.
/// </summary>
[SnapshotState]
public sealed partial class PoolContext
{
    /// <summary>Default context factory: a fresh context per table.</summary>
    public PoolContext(Func<double>? mathRandom = null)
    {
        MathRandom = mathRandom ?? Random.Shared.NextDouble;
        PocketBoxes = PoolLayout.PocketBoxes.Select(box => FixedRectangle.FromPixels(box[0], box[1], box[2], box[3])).ToArray();
        Geometry = new TableGeometry(this);
    }

    /// <summary>Unseeded random doubles in [0, 1) (9-ball rack shuffle and training pocket choice).</summary>

    [SnapshotIgnore]
    public Func<double> MathRandom { get; set; }

    /// <summary>
    /// Diagnostics only (no effect on the game): called when the engine moves a ball directly rather than by its
    /// velocity: the out-of-bounds fix-up in <see cref="PoolBall.Advance"/> (<c>"out-of-bounds fix"</c>), the
    /// separation of overlapping balls when the table settles (<c>"shift from intersect (was overlapping ball n)"</c>),
    /// and placement clear of other balls (<c>"placed clear of overlap"</c>); also collisions, cushions and pockets.
    /// Arguments: the ball, what happened, and where the ball was before (16.16).
    /// </summary>

    [SnapshotIgnore]
    public Action<PoolBall, string, Fixed, Fixed>? Diagnostic { get; set; }

    /// <summary>
    /// When the table stops, separate balls left overlapping (closer than 20 px) at the original moment: one engine
    /// step after the stop is reported. Off (the default), they are separated just before the stop is reported.
    /// <para>
    /// The original timing put the tables out of step: the server builds its shot result when the stop is reported,
    /// so the result never had the separation, yet the server and the watchers separated the balls after applying it
    /// while the shooter, usually done first, separated them before it and was then put back. The shooter's table
    /// then differed from everyone else's, and its later shots ended with balls jumping to the server's positions.
    /// Separating before the stop puts the separation in the result, so every table agrees (docs/divergences.md).
    /// Only the comparisons with the original (the golden traces) turn this on.
    /// </para>
    /// </summary>
    public bool LegacySettleTiming { get; set; }

    /// <summary>
    /// Let two balls that are already touching or overlapping as a tick starts, and still closing, pass through each
    /// other, as the original did. Off (the default), they collide at once.
    /// <para>
    /// A collision is found by solving for when the gap closes; the original took only a time inside the tick
    /// (above zero). Rounding can leave a ball a hair inside another at the end of the tick before they would have
    /// met, and from then on the time is below zero, every tick: the ball slid through the other as if it weren't
    /// there (docs/divergences.md). Only the comparisons with the original (the golden traces) turn this on.
    /// </para>
    /// </summary>
    public bool LegacyOverlapPassThrough { get; set; }

    /// <summary>
    /// Run the rail (pocketed balls rolling onto it, one every 41 ticks) as the original did. Off (the default), two
    /// things differ, so every table agrees on it (docs/divergences.md):
    /// <list type="bullet">
    /// <item>The rail's 41-tick count starts again at every strike. The original counted every tick since the table
    /// was made, and the server ticks a table while its players aim but a client counts from when it opened the
    /// table, so each released pocketed balls at different moments: shots ended up to 40 ticks apart, and the
    /// server's result could arrive while a client's balls were still on their way to the rail.</item>
    /// <item>A shot result that puts a ball on the rail while it is still waiting for the rail or rolling along it
    /// puts it there for good, and the rail is put back in order. The original left it waiting (it later rolled in
    /// again, behind the balls pocketed after it) or rolling (it never arrived, so the next ball stopped on top of
    /// it).</item>
    /// </list>
    /// Only the comparisons with the original (the golden traces) turn this on.
    /// </summary>
    public bool LegacyRailTiming { get; set; }

    /// <summary>
    /// Put a ball that ends a tick inside a cushion (not over a pocket) back as the original did: pushed towards the
    /// table's centre, 2 pixels at a time, until it's in the play area and 20 pixels (a ball's width) clear of every
    /// other ball. Off (the default), it's put back just inside the cushion it went into, and what of its velocity
    /// was heading into the cushion bounces off it, as a cushion takes it (losing a quarter of it); only when a ball
    /// is already in that spot is it pushed towards the centre as before.
    /// <para>
    /// A ball rolling along a cushion and knocked further into it by another ball ends the tick inside the cushion
    /// (the cushion isn't looked for again in the rest of the tick). Pushed towards the centre, it went through the
    /// ball that knocked it there, to the far side of it: 40 pixels in one tick (docs/divergences.md). Only the
    /// comparisons with the original (the golden traces) turn this on.
    /// </para>
    /// </summary>
    public bool LegacyOutOfBoundsFix { get; set; }

    /// <summary>
    /// Bounce balls off the cushions exactly as the original did. Off (the default), a ball still heading into the
    /// cushion after the bounce has its velocity across the cushion reversed.
    /// <para>
    /// The bounce turns the velocity about the cushion's normal; for a ball moving all but along the cushion, the turn
    /// through nearly a right angle can round back to where it started, leaving the ball heading into the cushion. On
    /// the cushion's line, the tick then found it hitting the cushion again at the same instant, for ever: the table
    /// (and the server's game loop with it) hung (docs/divergences.md row 55). Only the comparisons with recordings
    /// of the original turn this on; ticks end either way (a tick's steps take some time after 64 that take none).
    /// </para>
    /// </summary>
    public bool LegacyCushionBounce { get; set; }

    [SnapshotIgnore]
    public TableGeometry Geometry { get; }

    /// <summary>Running obstacle number (debug only).</summary>
    internal int NextObstacleNumber = 1;

    /// <summary>The cushions, set by <c>PoolEngine.Initialize</c>.</summary>

    [SnapshotIgnore]
    internal Obstacle[]? EngineObstacles;

    // ---- Shared ball state ----

    /// <summary>Last opening-break direction (written, never read for physics).</summary>
    internal YIVector BreakDirection = new(Fixed.One, Fixed.Zero);

    /// <summary>Point near the rack's back corner used by the break boost.</summary>
    internal static readonly YIPoint BreakBoostCenter = new(Fixed.FromInt(431), Fixed.FromInt(172));

    /// <summary>Opening-break speed multiplier set by <see cref="PoolBall.SetBreakBoost"/>.</summary>
    internal Fixed BreakBoost = Fixed.FromRaw(0x13880);

    /// <summary>An opening break is in progress and its boost is not computed yet.</summary>
    internal bool BreakBoostPending;

    /// <summary>Pocket bounding boxes (16.16).</summary>
    internal FixedRectangle[] PocketBoxes;

    /// <summary>The parameters below have been loaded from the first pool.</summary>
    [SnapshotFormerName("BallParamsLoaded")]
    internal bool BallParametersLoaded;

    internal FixedRectangle InArea = null!;
    internal Fixed LinearFriction;

    [SnapshotFormerName("N04")]
    internal Fixed SlideFrictionFactor;

    [SnapshotFormerName("N03")]
    internal Fixed SpinTransferFactor;

    internal Fixed RotationFriction;
    internal Fixed SideRotationFriction;

    [SnapshotFormerName("N6")]
    internal Fixed CushionRollLossFactor;

    [SnapshotFormerName("N8")]
    internal Fixed CushionSpinFactor;

    internal Fixed Half;
    internal Fixed Tenth;
    internal Fixed Quarter;
    internal YRectangle BounceArea = null!;
    internal YRectangle PocketArea = null!;
}
