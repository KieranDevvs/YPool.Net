using YPool.Common.Protocol.Wire;

namespace YPool.Common.Pool;

/// <summary>Port of <c>common.po.Setup</c>: the rules variant of a game.</summary>
public interface ISetup : IWireSerializable
{
    /// <summary>Java <c>ap</c>: true for the 9-ball variants.</summary>
    bool IsNineBall { get; }

    object? Get(string name);

    FixedRectangle GetAimBallInitialArea();

    int BallCount { get; }

    YIPoint GetInitialPosition(int index);

    /// <summary>Java <c>getSlotIndex</c>: pocket the current shooter must call, or -1.</summary>
    int GetSlotIndex();

    /// <summary>
    /// Java <c>getState</c>: apply the rules after a shot. 0 = play on, 1 = game over, 2 = shooter must choose a group.
    /// <b>Has side effects</b> (re-spots balls, sets <see cref="IsTurnChanged"/> and ball-in-hand).
    /// </summary>
    int GetState();

    PoolBall? WhiteBall { get; }

    void InitializeWB();

    /// <summary>Java <c>isFaul</c>.</summary>
    bool IsFoul();

    bool IsTurnChanged { get; }

    bool IsWhiteBall(PoolBall ball);

    /// <summary>Java <c>nl</c>: the break must be taken from the kitchen.</summary>
    bool RestrictsBreakPlacement();

    /// <summary>Java <c>ql</c>: the player may move this ball (ball in hand).</summary>
    bool CanPlaceBall(PoolBall ball);

    /// <summary>Java <c>So</c>: called at every strike.</summary>
    void OnStrike();

    /// <summary>Java <c>Uo</c>: the ball that must be hit first (9-ball), or -1.</summary>
    int GetTargetBall();

    bool WhiteBallPocketed();

    /// <summary>Java <c>Zo</c>: winner flag for <see cref="PoolGame.EndGame"/> (true: the shooter wins).</summary>
    bool GetWinFlag();
}
