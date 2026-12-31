using YPool.Original.Pool;

namespace YPool.Original;

/// <summary>
/// The physics recordings were made on: tests replaying a recording (a session, a scenario's transcript) play its
/// shots as they were played then, with the switches of the fixes made since turned on (see docs/divergences.md).
/// </summary>
public static class RecordedPhysics
{
    /// <summary>Before the fixes the physics fuzzer led to (docs/divergences.md rows 54 to 67).</summary>
    public static void BeforeFuzzing(PoolContext context)
    {
        context.LegacyTouchingPassThrough = true;
        context.LegacyOutOfBoundsFix = true;
        context.LegacyCushionBounce = true;
        context.LegacySettleSeparation = true;
        context.LegacyPocketSweep = true;
        context.LegacyCushionCrossing = true;
        context.LegacySpinTransfer = true;
        context.LegacyCushionEnds = true;
        context.LegacyPocketBoxes = true;
        context.LegacyPocketArea = true;
        context.LegacyHintRoll = true;
        context.LegacySlideCrawl = true;
        context.LegacyExactRack = true;
        context.LegacyBreakPower = true;
    }

    /// <summary>
    /// The sessions of 25 October 2026 (the reference sessions' server): before that too, before balls already
    /// overlapping and closing collided (row 44).
    /// </summary>
    public static void October2026Sessions(PoolContext context)
    {
        BeforeFuzzing(context);
        context.LegacyOverlapPassThrough = true;
    }
}
