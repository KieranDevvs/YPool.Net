using System.Collections.Generic;

namespace YPool.Original.Pool;

/// <summary>What a ball needs from its game.</summary>
public interface IPoolParams
{
    PoolContext Context { get; }

    /// <summary>A <b>copy</b> of the engine's on-table list.</summary>
    List<PoolBall> GetBallsInPlayArea();
}
