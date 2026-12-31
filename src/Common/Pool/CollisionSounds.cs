using YPool.Common.Pool.Kernel;

namespace YPool.Common.Pool;

/// <summary>Which collisions are heard, and how loud.</summary>
public static class CollisionSounds
{
    /// <summary>How fast a ball must go for a loud hit, and to be heard on a cushion.</summary>
    private const int LoudHit = 5 << 16;
    private const int LoudCushion = 2 << 16;

    /// <summary>The sound of <paramref name="contact"/>, or null for none. (A ball that drops sounds as it is drawn.)</summary>
    /// <param name="contact">What touched what.</param>
    /// <param name="speed">How fast the faster of the balls went, in 1/65536 pixels a tick.</param>
    public static CollisionKind? Of(Contact contact, int speed) => contact.Kind switch
    {
        ContactKind.Pocket => null,
        ContactKind.Cushion => speed > LoudCushion ? CollisionKind.Cushion : null,
        _ => speed > LoudHit ? CollisionKind.Ball : CollisionKind.SoftBall,
    };
}
