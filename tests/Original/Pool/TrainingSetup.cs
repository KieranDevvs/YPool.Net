namespace YPool.Original.Pool;

/// <summary>
/// 8-ball practice. Its white ball was never assigned in the original,
/// so <see cref="WhiteBall"/> is always null and any ball may be struck or placed.
/// </summary>
[SnapshotState]
public sealed partial class TrainingSetup : PoolSetup
{
    internal static readonly YIPoint[] InitialPositions = SixteenBallRack();

    public TrainingSetup(PoolGame pool) : base(pool)
    {
    }

    public override FixedRectangle GetAimBallInitialArea() => Pool.Context.Geometry.AimBallInitialArea;

    public override int BallCount => 16;

    public override YIPoint GetInitialPosition(int index) => index >= InitialPositions.Length ? new YIPoint() : InitialPositions[index];

    public override int GetSlotIndex() => TrainingSlotIndex(Pool);

    /// <summary>
    /// Shared by both training setups. The original computed <c>(int) random() * 6 + 1</c>, which is always 1
    /// (the cast binds first); the random number is still drawn, as in the original.
    /// </summary>
    internal static int TrainingSlotIndex(PoolGame pool)
    {
        var group = pool.Turn != 0 ? pool.Group1 : pool.Group0;

        if (group == 0)
        {
            return -1;
        }

        var onTable = pool.GetBallsInPlayArea();

        for (var j = 0; j < onTable.Count; j++)
        {
            if (onTable[j].Group == group)
            {
                return -1;
            }
        }

        return (int)pool.Context.MathRandom() * 6 + 1;
    }

    public override RulesVerdict JudgeShot()
    {
        TurnChanged = false;
        return RulesVerdict.Continue;
    }

    public override PoolBall? WhiteBall => null;

    public override bool IsFoul() => TrainingIsFoul(Pool);

    internal static bool TrainingIsFoul(PoolGame pool)
    {
        if (pool.FirstCollidedBall is null)
        {
            return true;
        }

        var group = pool.Turn != 0 ? pool.Group1 : pool.Group0;

        if (group == 0)
        {
            return false;
        }

        return pool.FirstCollidedBall.Group != group;
    }

    public override bool IsWhiteBall(PoolBall ball) => true;

    public override bool RestrictsBreakPlacement() => false;

    public override bool CanPlaceBall(PoolBall ball) => true;

    // The original checked whether the (always null) white ball was among this turn's pocketed balls: always false.
    public override bool WhiteBallPocketed() => false;
}
