using System;
using System.Linq;
using YPool.Original.Numerics;
namespace YPool.Original.Pool;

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
        WholePocketBoxes = PoolLayout.WholePocketBoxes.Select(box => FixedRectangle.FromPixels(box[0], box[1], box[2], box[3])).ToArray();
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
    /// Let two balls a hair apart and closing, whose time to meet is too small to be one, pass through each other, as
    /// before. Off (the default), they collide at once, as balls already overlapping do (<see cref="LegacyOverlapPassThrough"/>).
    /// <para>
    /// Balls just touching (a rack, a ball at rest against another) met at a time below the smallest there is, which
    /// came out as none, so the engine took no collision: the ball went on into the other, 15 pixels deep before they
    /// collided (docs/divergences.md row 57). Only the comparisons with the original and the replays of recordings
    /// made before turn this on.
    /// </para>
    /// </summary>
    public bool LegacyTouchingPassThrough { get; set; }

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

    /// <summary>
    /// Separate balls left overlapping when the table stops as the original did: each pushed towards the table's centre
    /// until it's clear of every other ball. Off (the default), they're nudged apart along the line between their
    /// centres first, and only what that can't part is pushed.
    /// <para>
    /// Balls come to rest touching, a hundredth of a pixel inside one another (the steps round); pushed towards the
    /// centre until clear of every ball, one in a cluster went through the cluster to its far side, 50 to 130 pixels,
    /// as the table settled (docs/divergences.md row 56). Only the comparisons with the original (the golden traces,
    /// the recorded sessions) turn this on.
    /// </para>
    /// </summary>
    public bool LegacySettleSeparation { get; set; }

    /// <summary>
    /// Look for pockets only where a ball is, as the original did. Off (the default), a ball whose path in a step
    /// passed over a pocket, close enough to its centre to drop, is caught there.
    /// <para>
    /// A ball going fast (a break, a hard shot at a corner) crossed a pocket's mouth in one step: it was in front of
    /// the pocket, then past it, never where the pocket looked. Past both cushions in the corner, it was pushed back
    /// towards the centre, 40 pixels at once, rather than dropping (docs/divergences.md row 58). Only the comparisons
    /// with the original (the golden traces, the recorded sessions) turn this on.
    /// </para>
    /// </summary>
    public bool LegacyPocketSweep { get; set; }

    /// <summary>
    /// Find a cushion hit only where a ball's path in a tick crosses the cushion's line, as the original did. Off (the
    /// default), a ball heading into a cushion whose centre is on its line, or a hair past it, hits it now.
    /// <para>
    /// A tick can end with a ball exactly on a cushion's line: the crossing then falls at the very end of that tick's
    /// path (rounded just past it) and before the start of the next's, so neither tick found it, and the ball rolled
    /// on into the cushion: into a pocket's jaw, past the cushion, it wandered there until it was put back on the
    /// table, 10 to 25 pixels at once (docs/divergences.md row 59). Only the comparisons with the original (the
    /// golden traces, the recorded sessions) turn this on.
    /// </para>
    /// </summary>
    public bool LegacyCushionCrossing { get; set; }

    /// <summary>
    /// Trade a sliding ball's velocity and roll as the original did. Off (the default), a trade never carries them
    /// past each other, and a roll turned along the velocity keeps its speed.
    /// <para>
    /// Below 3.3 pixels a tick each trade was a whole friction's worth, more than a slow ball has, so its velocity and
    /// roll swapped over and grew: a ball tapped at a tenth of a pixel a tick came back at 0.8. And a roll turned
    /// along the velocity was made a pixel a tick when slower, speeding the ball up (docs/divergences.md row 60).
    /// Only the comparisons with the original (the golden traces, the recorded sessions) turn this on.
    /// </para>
    /// </summary>
    public bool LegacySpinTransfer { get; set; }

    /// <summary>
    /// Count a crossing of a cushion only strictly within its ends, as the original did. Off (the default), a crossing
    /// up to 1/64 of a pixel past either end counts too.
    /// <para>
    /// A ball whose path went through the point where two cushions meet (a pocket's jaw and the pocket's side) had
    /// the crossing rounded just past the end of both, so neither was hit: the ball went on behind the jaw until it
    /// was put back on the table, 14 pixels at once (docs/divergences.md row 61). Only the comparisons with the
    /// original (the golden traces, the recorded sessions) turn this on.
    /// </para>
    /// </summary>
    public bool LegacyCushionEnds { get; set; }

    /// <summary>
    /// Go by the original's pocket boxes. Off (the default), the bottom left pocket's box takes in the whole of its
    /// jaws, as the other pockets' do.
    /// <para>
    /// The bottom left pocket's box started a pixel lower than the bottom right's, leaving a stretch of the pocket's
    /// lower jaw outside both the box and the area inside the cushions: a ball touching it there was taken to be
    /// through the cushion and put back on the table, up to 9 pixels at once, its velocity turned round
    /// (docs/divergences.md row 62). Only the comparisons with the original (the golden traces, the recorded sessions)
    /// turn this on.
    /// </para>
    /// </summary>
    public bool LegacyPocketBoxes { get; set; }

    /// <summary>
    /// Leave out the original's area when looking for pockets. Off (the default), the area left out is one no pocket
    /// reaches (<see cref="TableGeometry.ClearOfPocketsArea"/>).
    /// <para>
    /// The original's area took in a corner of each corner pocket's reach: a ball rolled gently at a corner could stop
    /// there, 12 pixels from the pocket's centre, and stay up, and a slow one dropped only once it was through it
    /// (docs/divergences.md row 63). Only the comparisons with the original (the golden traces, the recorded sessions)
    /// turn this on.
    /// </para>
    /// </summary>
    public bool LegacyPocketArea { get; set; }

    /// <summary>
    /// Slow a ball rolling towards the aimer's hint as the original did. Off (the default), turning it towards the hint
    /// keeps its speed.
    /// <para>
    /// Each tick the ball was turned towards the first contact the aimer worked out, at its speed rounded down to
    /// 1/256 of a pixel: a sixth more than the friction took off it. A soft shot aimed at a ball stopped a fifth short
    /// of the same shot aimed at nothing (docs/divergences.md row 64). Only the comparisons with the original (the
    /// golden traces, the recorded sessions) turn this on.
    /// </para>
    /// </summary>
    public bool LegacyHintRoll { get; set; }

    /// <summary>
    /// Let a slow ball slide for ever as the original did. Off (the default), one whose sliding goes round the same states
    /// rolls instead, and stops.
    /// <para>
    /// Sliding brings a ball's velocity and roll together a little every tick. For a very slow ball that little could
    /// round to nothing, or go round the same few values: it crawled on at the same speed, in one case for 227 seconds,
    /// until it met a cushion or a pocket (docs/divergences.md row 65). Only the comparisons with the original (the
    /// golden traces, the recorded sessions) turn this on.
    /// </para>
    /// </summary>
    public bool LegacySlideCrawl { get; set; }

    /// <summary>
    /// Rack 9-ball on exactly the same spots every game as the original did. Off (the default), the server gives each
    /// ball of a game's rack a place up to a tenth of a pixel right of and below its spot (<see cref="PoolGame.VaryRack"/>).
    /// <para>
    /// The shuffle only changes the numbers on the balls, never the 1 in front or the 9 in the middle, so the same break
    /// did the same thing every game: about one full break in 80 potted the 9 and won at once, whatever the shuffle
    /// (docs/divergences.md row 66). Only the comparisons with the original (the golden traces, the recorded sessions)
    /// turn this on.
    /// </para>
    /// </summary>
    public bool LegacyExactRack { get; set; }

    /// <summary>
    /// Leave the break's power to the shooter's client as the original did. Off (the default), the server draws how a
    /// game's break varies as the game starts (<see cref="PoolGame.DrawBreakPower"/>), and every table applies it.
    /// <para>
    /// The original's client varied it before sending the strike, so a changed client could leave that out and play
    /// the same break, and the same win, every game (docs/divergences.md row 67). Only the comparisons with the original
    /// (the golden traces, the recorded sessions: their strikes were varied already) turn this on.
    /// </para>
    /// </summary>
    public bool LegacyBreakPower { get; set; }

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

    /// <summary>
    /// The pocket boxes taking in the whole of each pocket's jaws (<see cref="PoolLayout.WholePocketBoxes"/>). Not a
    /// table's state: fixed, so not in its snapshots (one saved before it came would empty it).
    /// </summary>
    [SnapshotIgnore]
    internal FixedRectangle[] WholePocketBoxes;

    /// <summary>The pocket boxes the engine goes by: the original's with <see cref="LegacyPocketBoxes"/>.</summary>
    internal FixedRectangle[] PocketBoxesInUse => LegacyPocketBoxes ? PocketBoxes : WholePocketBoxes;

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

    /// <summary>Where pockets aren't looked for: the original's with <see cref="LegacyPocketArea"/>.</summary>
    internal YRectangle PocketAreaInUse => LegacyPocketArea ? PocketArea : Geometry.ClearOfPocketsArea;
}
