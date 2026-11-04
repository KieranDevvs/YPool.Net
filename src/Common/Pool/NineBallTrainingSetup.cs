namespace YPool.Common.Pool;

/// <summary>Port of <c>common.po.NineBallTrainingSetup</c> (9-ball practice; same quirks as <see cref="TrainingSetup"/>).</summary>
[SnapshotState]
public sealed partial class NineBallTrainingSetup : PoolSetup
{
    private YIPoint[] _rackPositions;

    public NineBallTrainingSetup(PoolGame pool) : base(pool) =>
        _rackPositions = NineBallSetup.CreateRackPositions(pool.Context.MathRandom);

    public override bool IsNineBall => true;

    public override FixedRectangle GetAimBallInitialArea() => Pool.Context.Geometry.AimBallInitialArea;

    public override int BallCount => 10;

    public override YIPoint GetInitialPosition(int index) => index >= _rackPositions.Length ? new YIPoint() : _rackPositions[index];

    public override int GetSlotIndex() => TrainingSetup.TrainingSlotIndex(Pool);

    public override RulesVerdict JudgeShot()
    {
        TurnChanged = false;
        return RulesVerdict.Continue;
    }

    public override PoolBall? WhiteBall => null;

    public override bool IsFoul() => TrainingSetup.TrainingIsFoul(Pool);

    public override bool IsWhiteBall(PoolBall ball) => true;

    public override bool RestrictsBreakPlacement() => false;

    public override bool CanPlaceBall(PoolBall ball) => true;

    public override bool WhiteBallPocketed() => false;
}
