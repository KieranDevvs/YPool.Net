using System.Linq;
using YPool.Original.Numerics;
namespace YPool.Original.Pool;

/// <summary>
/// The table's geometry and physics constants:
/// play areas, frictions, cushions (obstacles) and pockets. In the original this was one global
/// <c>Hashtable</c>; here it belongs to a <see cref="PoolContext"/>.
/// </summary>
public sealed class TableGeometry
{
    private const int Margin = 10;
    private const int Width = 478;
    private const int Height = 228;

    public TableGeometry(PoolContext context)
    {
        var originX = PoolLayout.InitPoint[0];
        var originY = PoolLayout.InitPoint[1];

        PlayArea = new YRectangle(originX, originY, Width, Height);
        CenterPoint = new YIPoint(Fixed.FromInt(originX + Width / 2), Fixed.FromInt(originY + Height / 2));
        InArea = FixedRectangle.FromPixels(originX + 9, originY + 9, Width - 18, Height - 18);
        PlayAreaBalls = FixedRectangle.FromPixels(originX + 10, originY + Margin, Width - Margin * 2, Height - Margin * 2);
        PlayAreaAim = new YRectangle(originX + 10, originY + 10, Width - 20, Height - 20);

        var bounceCorner = new YPoint(originX + Margin + 1, originY + Margin + 1);
        OutOfBounceArea = new YRectangle((int)bounceCorner.X, (int)bounceCorner.Y, Width - (2 * Margin + 2), Height - (2 * Margin + 2));

        bounceCorner.SetCoordinates(originX + 6, originY + 6);
        OutOfPocketArea = new YRectangle((int)bounceCorner.X, (int)bounceCorner.Y, Width - 12, Height - 12);

        ClearOfPocketsArea = new YRectangle(originX + 8, originY + 8, Width - 16, Height - 16);

        var gravity = Fixed.FromFloat(0.157F) * Fixed.FromFloat(9.8F);
        LinearFriction = Fixed.FromFloat(0.191F) * gravity;
        RotationFriction = Fixed.FromFloat(0.008F) * gravity;
        SideRotationFriction = Fixed.FromFloat(0.0195F) * gravity;
        CushionFriction = Fixed.FromFloat(6F) * Fixed.FromFloat(0.157F);
        CushionSideFriction = Fixed.FromFloat(8F) * Fixed.FromFloat(0.157F);
        MomentumFriction = Fixed.FromFloat(0.001F) * gravity;

        AimBallInitialPoint = new YPoint(PoolLayout.AimBallInitPoint[0], PoolLayout.AimBallInitPoint[1]);
        AimBallInitial = new YPoint(PoolLayout.AimBallInitial[0], PoolLayout.AimBallInitial[1]);
        AimBallFinalPoint = new YPoint(PoolLayout.AimBallFinalPoint[0], PoolLayout.AimBallFinalPoint[1]);
        AimBallInitialArea = FixedRectangle.FromPixels(originX, originY, 119, 228);

        Obstacles = PoolLayout.Obstacles.Select(row => new Obstacle(context, row)).ToArray();
        Pockets = PoolLayout.Slots.Select((row, index) => new Pocket(index, row)).ToArray();
    }

    /// <summary>PLAY_AREA (pixels).</summary>
    public YRectangle PlayArea { get; }

    /// <summary>CENTER_POINT (16.16).</summary>
    public YIPoint CenterPoint { get; }

    /// <summary>IN_AREA.</summary>
    public FixedRectangle InArea { get; }

    /// <summary>PLAY_AREA_BALLS: where ball centres may be.</summary>
    public FixedRectangle PlayAreaBalls { get; }

    /// <summary>PLAY_AREA_AIM (pixels).</summary>
    public YRectangle PlayAreaAim { get; }

    /// <summary>OUT_OF_BOUNCE_AREA (pixels): inside it no cushion can be reached this tick.</summary>
    public YRectangle OutOfBounceArea { get; }

    /// <summary>
    /// OUT_OF_POCKET_AREA (pixels): where the original didn't look for pockets. Its corners are up to 3 pixels inside
    /// the corner pockets' reach (see <see cref="ClearOfPocketsArea"/>).
    /// </summary>
    public YRectangle OutOfPocketArea { get; }

    /// <summary>
    /// The area (pixels) no pocket reaches: a ball whose centre is in it can't be over a pocket, nor on a straight line
    /// between two points of it (docs/divergences.md row 63).
    /// </summary>
    public YRectangle ClearOfPocketsArea { get; }

    public Fixed LinearFriction { get; }

    public Fixed RotationFriction { get; }

    public Fixed SideRotationFriction { get; }

    public Fixed CushionFriction { get; }

    public Fixed CushionSideFriction { get; }

    public Fixed MomentumFriction { get; }

    public YPoint AimBallInitialPoint { get; }

    public YPoint AimBallInitial { get; }

    public YPoint AimBallFinalPoint { get; }

    /// <summary>AIM_BALL_INIT_AREA (16.16): the kitchen, where the cue ball may be placed for the break.</summary>
    public FixedRectangle AimBallInitialArea { get; }

    /// <summary>OBSTACLES: the 22 cushion segments.</summary>
    public Obstacle[] Obstacles { get; }

    /// <summary>SLOTS: the six pockets.</summary>
    public Pocket[] Pockets { get; }
}
