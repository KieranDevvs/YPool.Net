using YPool.Common.Protocol.Wire;

namespace YPool.Common.Pool;

/// <summary>The rules variant of a game.</summary>
public interface ISetup : IWireSerializable
{
    /// <summary>True for the 9-ball variants.</summary>
    bool IsNineBall { get; }

    FixedRectangle GetAimBallInitialArea();

    int BallCount { get; }

    YIPoint GetInitialPosition(int index);

    /// <summary>Pocket the current shooter must call, or -1.</summary>
    int GetSlotIndex();

    /// <summary>
    /// Apply the rules after a shot. 0 = play on, 1 = game over, 2 = shooter must choose a group.
    /// <b>Has side effects</b> (re-spots balls, sets <see cref="IsTurnChanged"/> and ball-in-hand).
    /// </summary>
    RulesVerdict JudgeShot();

    PoolBall? WhiteBall { get; }

    void InitializeWB();

    bool IsFoul();

    bool IsTurnChanged { get; }

    bool IsWhiteBall(PoolBall ball);

    /// <summary>The break must be taken from the kitchen.</summary>
    bool RestrictsBreakPlacement();

    /// <summary>The player may move this ball (ball in hand).</summary>
    bool CanPlaceBall(PoolBall ball);

    /// <summary>Called at every strike.</summary>
    void OnStrike();

    /// <summary>The ball that must be hit first (9-ball), or -1.</summary>
    int GetTargetBall();

    bool WhiteBallPocketed();

    /// <summary>Winner flag for <see cref="PoolGame.EndGame"/> (true: the shooter wins).</summary>
    bool GetWinFlag();
}
