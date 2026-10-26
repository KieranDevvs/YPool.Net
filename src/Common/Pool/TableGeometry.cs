using System.Linq;
namespace YPool.Common.Pool;

/// <summary>
/// Port of the static property table built in <c>common.po.PoolSetup</c>'s static initialiser:
/// play areas, frictions, cushions (obstacles) and pockets. In Java this was one global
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
        CenterPoint = new YIPoint(PoolMath.IntToFixed(originX + Width / 2), PoolMath.IntToFixed(originY + Height / 2));
        InArea = new YRectangle(PoolMath.IntToFixed(originX + 9), PoolMath.IntToFixed(originY + 9), PoolMath.IntToFixed(Width - 18), PoolMath.IntToFixed(Height - 18));
        PlayAreaBalls = new YRectangle(PoolMath.IntToFixed(originX + 10), PoolMath.IntToFixed(originY + Margin), PoolMath.IntToFixed(Width - Margin * 2), PoolMath.IntToFixed(Height - Margin * 2));
        PlayAreaAim = new YRectangle(originX + 10, originY + 10, Width - 20, Height - 20);

        var bounceCorner = new YPoint(originX + Margin + 1, originY + Margin + 1);
        OutOfBounceArea = new YRectangle((int)bounceCorner.X, (int)bounceCorner.Y, Width - (2 * Margin + 2), Height - (2 * Margin + 2));

        bounceCorner.SetCoordinates(originX + 6, originY + 6);
        OutOfPocketArea = new YRectangle((int)bounceCorner.X, (int)bounceCorner.Y, Width - 12, Height - 12);

        var gravity = PoolMath.Multiply(PoolMath.FloatToFixed(0.157F), PoolMath.FloatToFixed(9.8F));
        LinearFriction = PoolMath.Multiply(PoolMath.FloatToFixed(0.191F), gravity);
        RotationFriction = PoolMath.Multiply(PoolMath.FloatToFixed(0.008F), gravity);
        SideRotationFriction = PoolMath.Multiply(PoolMath.FloatToFixed(0.0195F), gravity);
        CushionFriction = PoolMath.Multiply(PoolMath.FloatToFixed(6F), PoolMath.FloatToFixed(0.157F));
        CushionSideFriction = PoolMath.Multiply(PoolMath.FloatToFixed(8F), PoolMath.FloatToFixed(0.157F));
        MomentumFriction = PoolMath.Multiply(PoolMath.FloatToFixed(0.001F), gravity);

        AimBallInitialPoint = new YPoint(PoolLayout.AimBallInitPoint[0], PoolLayout.AimBallInitPoint[1]);
        AimBallInitial = new YPoint(PoolLayout.AimBallInitial[0], PoolLayout.AimBallInitial[1]);
        AimBallFinalPoint = new YPoint(PoolLayout.AimBallFinalPoint[0], PoolLayout.AimBallFinalPoint[1]);
        AimBallInitialArea = new YRectangle(PoolMath.IntToFixed(originX), PoolMath.IntToFixed(originY), PoolMath.IntToFixed(119), PoolMath.IntToFixed(228));

        Obstacles = PoolLayout.Obstacles.Select(row => new Obstacle(context, row)).ToArray();
        Pockets = PoolLayout.Slots.Select((row, index) => new Pocket(index, row)).ToArray();
    }

    /// <summary>PLAY_AREA (pixels).</summary>
    public YRectangle PlayArea { get; }

    /// <summary>CENTER_POINT (16.16).</summary>
    public YIPoint CenterPoint { get; }

    /// <summary>IN_AREA (16.16).</summary>
    public YRectangle InArea { get; }

    /// <summary>PLAY_AREA_BALLS (16.16): where ball centres may be.</summary>
    public YRectangle PlayAreaBalls { get; }

    /// <summary>PLAY_AREA_AIM (pixels).</summary>
    public YRectangle PlayAreaAim { get; }

    /// <summary>OUT_OF_BOUNCE_AREA (pixels): inside it no cushion can be reached this tick.</summary>
    public YRectangle OutOfBounceArea { get; }

    /// <summary>OUT_OF_POCKET_AREA (pixels): inside it no pocket can be reached.</summary>
    public YRectangle OutOfPocketArea { get; }

    public int LinearFriction { get; }

    public int RotationFriction { get; }

    public int SideRotationFriction { get; }

    public int CushionFriction { get; }

    public int CushionSideFriction { get; }

    public int MomentumFriction { get; }

    public YPoint AimBallInitialPoint { get; }

    public YPoint AimBallInitial { get; }

    public YPoint AimBallFinalPoint { get; }

    /// <summary>AIM_BALL_INIT_AREA (16.16): the kitchen, where the cue ball may be placed for the break.</summary>
    public YRectangle AimBallInitialArea { get; }

    /// <summary>OBSTACLES: the 22 cushion segments.</summary>
    public Obstacle[] Obstacles { get; }

    /// <summary>SLOTS: the six pockets.</summary>
    public Pocket[] Pockets { get; }

    /// <summary>The legacy string-keyed lookup (<c>PoolSetup.getProperty</c>), kept for code ported from the client.</summary>
    public object? Get(string name) => name switch
    {
        "PLAY_AREA" => PlayArea,
        "CENTER_POINT" => CenterPoint,
        "IN_AREA" => InArea,
        "PLAY_AREA_BALLS" => PlayAreaBalls,
        "PLAY_AREA_AIM" => PlayAreaAim,
        "OUT_OF_BOUNCE_AREA" => OutOfBounceArea,
        "OUT_OF_POCKET_AREA" => OutOfPocketArea,
        "linearFriction" => LinearFriction,
        "rotationFriction" => RotationFriction,
        "sideRotationFriction" => SideRotationFriction,
        "cushionFriction" => CushionFriction,
        "cushionSideFriction" => CushionSideFriction,
        "momentumFriction" => MomentumFriction,
        "AIM_BALL_INIT_POINT" => AimBallInitialPoint,
        "AIM_BALL_INITIAL" => AimBallInitial,
        "AIM_BALL_FINAL_POINT" => AimBallFinalPoint,
        "AIM_BALL_INIT_AREA" => AimBallInitialArea,
        "OBSTACLES" => Obstacles,
        "SLOTS" => Pockets,
        _ => null,
    };
}
