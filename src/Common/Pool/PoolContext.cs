using System;
using System.Linq;
namespace YPool.Common.Pool;

/// <summary>
/// State that the Java code kept in <b>static</b> fields of <c>PoolBall</c>, <c>PoolEngine</c>,
/// <c>PoolSetup</c> and <c>Obstacle</c>. In Java this state was shared by every table in the JVM
/// (so on the server, concurrent tables could disturb each other's opening-break boost);
/// here each table owns one. A context lives as long as a JVM would have: several consecutive
/// games on one table share it, exactly as consecutive games shared the Java statics.
/// </summary>
public sealed class PoolContext
{
    /// <summary>Default context factory: a fresh context per table.</summary>
    public PoolContext(Func<double>? mathRandom = null)
    {
        MathRandom = mathRandom ?? Random.Shared.NextDouble;
        PocketBoxes = PoolLayout.PocketBoxes
            .Select(box => new YRectangle(PoolMath.IntToFixed(box[0]), PoolMath.IntToFixed(box[1]), PoolMath.IntToFixed(box[2]), PoolMath.IntToFixed(box[3])))
            .ToArray();
        Geometry = new TableGeometry(this);
    }

    /// <summary>Replacement for Java <c>Math.random()</c> (9-ball rack shuffle and training pocket choice).</summary>
    public Func<double> MathRandom { get; set; }

    /// <summary>
    /// Diagnostics only (no effect on the game): called when the engine moves a ball directly rather than by its
    /// velocity: the out-of-bounds fix-up in <see cref="PoolBall.Advance"/> (<c>"out-of-bounds fix"</c>), the
    /// separation of overlapping balls when the table settles (<c>"shift from intersect (was overlapping ball n)"</c>),
    /// and placement clear of other balls (<c>"placed clear of overlap"</c>); also collisions, cushions and pockets.
    /// Arguments: the ball, what happened, and where the ball was before (16.16).
    /// </summary>
    public Action<PoolBall, string, int, int>? Diagnostic { get; set; }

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

    public TableGeometry Geometry { get; }

    /// <summary>Java <c>Obstacle.m</c>: running obstacle number (debug only).</summary>
    internal int NextObstacleNumber = 1;

    /// <summary>Java <c>PoolEngine.obstacles</c> (static, set by <c>initialize</c>).</summary>
    internal Obstacle[]? EngineObstacles;

    // ---- Java PoolBall statics ----

    /// <summary>Java <c>PoolBall.e1</c>: last opening-break direction (written, never read for physics).</summary>
    internal YIVector BreakDirection = new(PoolMath.One, 0);

    /// <summary>Java <c>PoolBall.N</c>: point near the rack's back corner used by the break boost.</summary>
    internal static readonly YIPoint BreakBoostCenter = new(PoolMath.IntToFixed(431), PoolMath.IntToFixed(172));

    /// <summary>Java <c>PoolBall.O</c>: opening-break speed multiplier set by <see cref="PoolBall.SetBreakBoost"/>.</summary>
    internal int BreakBoost = 0x13880;

    /// <summary>Java <c>PoolBall.P</c>: an opening break is in progress and its boost is not computed yet.</summary>
    internal bool BreakBoostPending;

    /// <summary>Java <c>PoolBall.slot[]</c>: pocket bounding boxes (16.16).</summary>
    internal YRectangle[] PocketBoxes;

    /// <summary>Java <c>PoolBall.aa</c>: the parameters below have been loaded from the first pool.</summary>
    internal bool BallParametersLoaded;

    internal YRectangle InArea = null!;
    internal int LinearFriction;
    internal int SlideFrictionFactor;
    internal int SpinTransferFactor;
    internal int RotationFriction;
    internal int SideRotationFriction;
    internal int CushionRollLossFactor;
    internal int CushionSpinFactor;
    internal int Half;
    internal int Tenth;
    internal int Quarter;
    internal YRectangle BounceArea = null!;
    internal YRectangle PocketArea = null!;
}
