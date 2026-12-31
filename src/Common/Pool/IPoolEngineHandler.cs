using YPool.Common.Numerics;
using YPool.Common.Pool.Kernel;

namespace YPool.Common.Pool;

/// <summary>What a <see cref="PoolEngine"/> tells its game.</summary>
public interface IPoolEngineHandler
{
    /// <summary>A ball touched another or a cushion, or dropped. The balls are already where the tick left them.</summary>
    /// <param name="contact">What touched what.</param>
    /// <param name="speed">How fast the faster of the balls went, in 1/65536 pixels a tick (for the sound).</param>
    void HandleContact(Contact contact, int speed);

    /// <summary>A tick in which balls moved is over.</summary>
    void HandleIterate();

    /// <summary>A ball is somewhere else. <paramref name="roll"/> and <paramref name="spin"/> are how it turned on the way there.</summary>
    void HandleSetPosition(int index, BallPositionKind kind, Fixed x, Fixed y, Vec roll, int spin);

    /// <summary>Every ball is still.</summary>
    void HandleStop();
}
