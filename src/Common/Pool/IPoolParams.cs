using System.Collections.Generic;

namespace YPool.Common.Pool;

/// <summary>Port of <c>common.po.PoolParams</c>: what a ball needs from its game.</summary>
public interface IPoolParams
{
    PoolContext Context { get; }

    /// <summary>Java <c>getBallInPlayArea</c>: a <b>copy</b> of the engine's on-table list.</summary>
    List<PoolBall> GetBallsInPlayArea();
}
