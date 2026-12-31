using YPool.Common.Numerics;
using YPool.Common.Pool.Kernel;

namespace YPool.Common.Pool;

/// <summary>For an engine whose balls nobody watches move.</summary>
public sealed class NullEngineHandler : IPoolEngineHandler
{
    public void HandleContact(Contact contact, int speed)
    {
    }

    public void HandleIterate()
    {
    }

    public void HandleSetPosition(int index, BallPositionKind kind, Fixed x, Fixed y, Vec roll, int spin)
    {
    }

    public void HandleStop()
    {
    }
}
