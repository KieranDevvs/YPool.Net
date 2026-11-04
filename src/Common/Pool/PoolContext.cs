using System;
using System.Linq;
using YPool.Common.Numerics;
namespace YPool.Common.Pool;

/// <summary>
/// State that the Java code kept in <b>static</b> fields of <c>PoolBall</c>, <c>PoolEngine</c>,
/// <c>PoolSetup</c> and <c>Obstacle</c>. In Java this state was shared by every table in the JVM
/// (so on the server, concurrent tables could disturb each other's opening-break boost);
/// here each table owns one. A context lives as long as a JVM would have: several consecutive
/// games on one table share it, exactly as consecutive games shared the Java statics.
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

    /// <summary>Replacement for Java <c>Math.random()</c> (9-ball rack shuffle and training pocket choice).</summary>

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
    /// Only the Java comparisons (the golden traces) turn this on.
    /// </para>
    /// </summary>
    public bool LegacySettleTiming { get; set; }

    [SnapshotIgnore]
    public TableGeometry Geometry { get; }

    /// <summary>Java <c>Obstacle.m</c>: running obstacle number (debug only).</summary>
    internal int NextObstacleNumber = 1;

    /// <summary>Java <c>PoolEngine.obstacles</c> (static, set by <c>initialize</c>).</summary>

    [SnapshotIgnore]
    internal Obstacle[]? EngineObstacles;

    // ---- Java PoolBall statics ----

    /// <summary>Java <c>PoolBall.e1</c>: last opening-break direction (written, never read for physics).</summary>
    internal YIVector BreakDirection = new(Fixed.One, Fixed.Zero);

    /// <summary>Java <c>PoolBall.N</c>: point near the rack's back corner used by the break boost.</summary>
    internal static readonly YIPoint BreakBoostCenter = new(Fixed.FromInt(431), Fixed.FromInt(172));

    /// <summary>Java <c>PoolBall.O</c>: opening-break speed multiplier set by <see cref="PoolBall.SetBreakBoost"/>.</summary>
    internal Fixed BreakBoost = Fixed.FromRaw(0x13880);

    /// <summary>Java <c>PoolBall.P</c>: an opening break is in progress and its boost is not computed yet.</summary>
    internal bool BreakBoostPending;

    /// <summary>Java <c>PoolBall.slot[]</c>: pocket bounding boxes (16.16).</summary>
    internal FixedRectangle[] PocketBoxes;

    /// <summary>Java <c>PoolBall.aa</c>: the parameters below have been loaded from the first pool.</summary>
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
