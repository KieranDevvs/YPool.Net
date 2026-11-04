namespace YPool.Common.Pool;

/// <summary>
/// Port of <c>common.po.TrainingSetup</c> (8-ball practice). Its white ball is never assigned in Java,
/// so <see cref="GetWhiteBall"/> is always null and any ball may be struck or placed.
/// </summary>
[SnapshotState]
public sealed partial class TrainingSetup : PoolSetup
{
    internal static readonly YIPoint[] InitialPositions = SixteenBallRack();

    public TrainingSetup(PoolGame pool) : base(pool)
    {
    }

    public override FixedRectangle GetAimBallInitialArea() => Pool.Context.Geometry.AimBallInitialArea;

    public override int GetBallCount() => 16;

    public override YIPoint GetInitialPosition(int index) => index >= InitialPositions.Length ? new YIPoint() : InitialPositions[index];

    public override int GetSlotIndex() => TrainingSlotIndex(Pool);

    /// <summary>
    /// Shared by both training setups. Java computes <c>(int) Math.random() * 6 + 1</c>, which is always 1
    /// (the cast binds first); the random number is still drawn, as in Java.
    /// </summary>
    internal static int TrainingSlotIndex(PoolGame pool)
    {
        var group = pool.Turn != 0 ? pool.Type1 : pool.Type0;

        if (group == 0)
        {
            return -1;
        }

        var onTable = pool.GetBallsInPlayArea();

        for (var j = 0; j < onTable.Count; j++)
        {
            if (onTable[j].Type == group)
            {
                return -1;
            }
        }

        return (int)pool.Context.MathRandom() * 6 + 1;
    }

    public override int GetState()
    {
        TurnChanged = false;
        return 0;
    }

    public override PoolBall? GetWhiteBall() => null;

    public override bool IsFoul() => TrainingIsFoul(Pool);

    internal static bool TrainingIsFoul(PoolGame pool)
    {
        if (pool.FirstCollidedBall is null)
        {
            return true;
        }

        var group = pool.Turn != 0 ? pool.Type1 : pool.Type0;

        if (group == 0)
        {
            return false;
        }

        return pool.FirstCollidedBall.Type != group;
    }

    public override bool IsWhiteBall(PoolBall ball) => true;

    public override bool RestrictsBreakPlacement() => false;

    public override bool CanPlaceBall(PoolBall ball) => true;

    // Java: turnPocketed.contains(whiteBall) with whiteBall == null, which is always false.
    public override bool WhiteBallPocketed() => false;
}
