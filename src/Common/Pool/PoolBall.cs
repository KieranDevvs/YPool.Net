using System;
using YPool.Common.Numerics;
using YPool.Common.Pool.Kernel;

namespace YPool.Common.Pool;

/// <summary>A ball as the screens see it. The <see cref="PoolEngine"/> keeps where it is up to date.</summary>
public sealed class PoolBall
{
    // Each ball's bit flag and group, for 8-ball and 9-ball.
    private static readonly int[] EightBallBits = [0x0001, 0x0010, 0x0020, 0x0008, 0x0004, 0x0040, 0x0002, 0x0020, 0x0080, 0x0010, 0x0008, 0x0004, 0x0100, 0x0100, 0x0080, 0x0040];
    private static readonly BallGroup[] EightBallGroups = [BallGroup.None, BallGroup.Solids, BallGroup.Stripes, BallGroup.Solids, BallGroup.Stripes, BallGroup.Solids, BallGroup.None, BallGroup.Solids, BallGroup.Solids, BallGroup.Stripes, BallGroup.Stripes, BallGroup.Solids, BallGroup.Stripes, BallGroup.Solids, BallGroup.Stripes, BallGroup.Stripes];
    private static readonly int[] NineBallBits = [0x0001, 0x0010, 0x0008, 0x0004, 0x0100, 0x0020, 0x0040, 0x0080, 0x0002, 0x0010];
    private static readonly BallGroup[] NineBallGroups = [BallGroup.None, BallGroup.None, BallGroup.None, BallGroup.None, BallGroup.None, BallGroup.None, BallGroup.None, BallGroup.None, BallGroup.None, BallGroup.Stripes];

    private PoolBall(int index, int colourBit, BallGroup group)
    {
        Index = index;
        ColourBit = colourBit;
        Group = group;
    }

    public int Index { get; }

    /// <summary>The bit of its colour: 1 white, 2 black, 4 red and so on (the original's <c>Pool._d</c> and <c>nineBallD</c>).</summary>
    public int ColourBit { get; }

    /// <summary>Its group; the 9 of 9-ball is a stripe.</summary>
    public BallGroup Group { get; }

    public Fixed Radius { get; } = Fixed.FromInt(10);

    /// <summary>Its centre (16.16 pixels).</summary>
    public Fixed X { get; private set; }
    public Fixed Y { get; private set; }

    /// <summary>Where it is racked.</summary>
    public Fixed X0 { get; internal set; }
    public Fixed Y0 { get; internal set; }

    /// <summary>Pocket index, or -1 while on the table.</summary>
    public sbyte PocketIndex { get; internal set; } = -1;

    public Motion Motion { get; internal set; }

    public float FloatX => X.ToFloat();

    public float FloatY => Y.ToFloat();

    public bool InSlot => PocketIndex >= 0;

    public bool IsMoving => !Vectors.IsZero(Motion.Velocity);

    public bool IsStripe => Group == BallGroup.Stripes;

    /// <summary>The balls a game is played with, by their index. Where they are is for whoever racks them.</summary>
    public static PoolBall[] SetFor(GameKind kind)
    {
        var (bits, groups) = kind == GameKind.NineBall ? (NineBallBits, NineBallGroups) : (EightBallBits, EightBallGroups);
        var balls = new PoolBall[bits.Length];

        for (var index = 0; index < balls.Length; index++)
        {
            balls[index] = new PoolBall(index, bits[index], groups[index]);
        }

        return balls;
    }

    internal void SetCoordinates(Fixed x, Fixed y)
    {
        X = x;
        Y = y;
    }

    public override string ToString() => FormattableString.Invariant(
        $"ball {Index} at ({X.ToFloat()},{Y.ToFloat()}){(InSlot ? $" in pocket {PocketIndex}" : "")}");
}
