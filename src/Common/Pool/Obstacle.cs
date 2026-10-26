using System;
namespace YPool.Common.Pool;

/// <summary>
/// Port of <c>common.po.Obstacle</c>: a cushion segment (or, unused in practice, a fixed ball).
/// Row format: <c>{kind, x1, y1, x2, y2, nx, ny, corner}</c>; the normal is the segment rotated by π/2,
/// flipped to face <c>(nx, ny)</c>.
/// </summary>
public sealed class Obstacle
{
    private readonly int _far = PoolMath.IntToFixed(1000);
    private readonly LineSegment _path = new();
    private readonly YIPoint _hit = new();

    public Obstacle(PoolContext context, int[] row)
    {
        Row = (int[])row.Clone();

        if (row[0] == 0)
        {
            IsBall = true;
            Ball = new PoolBall(row[1], row[2], row[3]);
        }
        else
        {
            Segment = new LineSegment(PoolMath.IntToFixed(row[1]), PoolMath.IntToFixed(row[2]), PoolMath.IntToFixed(row[3]), PoolMath.IntToFixed(row[4]));
            var normal = new YIVector(Segment.X2 - Segment.X1, Segment.Y2 - Segment.Y1);
            normal.Rotate(PoolMath.HalfPi);
            var facing = new YIVector(PoolMath.IntToFixed(row[5]), PoolMath.IntToFixed(row[6]));

            if (normal.AngleTo(facing) > PoolMath.HalfPi)
            {
                normal.Negate2();
            }

            Normal = normal;
            Normal.Normalize();
        }

        Number = context.NextObstacleNumber++;
    }

    /// <summary>Java <c>pocket</c>.</summary>
    public LineSegment? Segment { get; }

    /// <summary>Java <c>c</c>: unit normal of the cushion.</summary>
    public YIVector? Normal { get; }

    public bool IsBall { get; }

    public PoolBall? Ball { get; }

    public int Number { get; }

    public int[] Row { get; }

    /// <summary>Java <c>Rl</c>: the bounce normal for <paramref name="ball"/>.</summary>
    public YIVector NormalFor(PoolBall ball) => IsBall ? new YIVector(Ball!, ball) : Normal!;

    /// <summary>Java <c>Ul</c>: time (fraction of a tick, 16.16) until <paramref name="ball"/> hits this obstacle.</summary>
    public int TimeToHit(PoolBall ball) => IsBall ? ball.TimeToBall(Ball!) : TimeToSegment(ball);

    /// <summary>Java <c>Wl</c>.</summary>
    private int TimeToSegment(PoolBall ball)
    {
        var time = _far;
        var x = ball.X;
        var y = ball.Y;
        var velocity = ball.Velocity;
        _path.Set(x, y, x + velocity.X, y + velocity.Y);

        if (velocity.Dot(Normal!) > 0L)
        {
            return time;
        }

        time /= 10;

        if (Segment!.Intersect(_path, _hit))
        {
            var distance = ball.Distance(_hit);
            time = PoolMath.Divide(distance, velocity.Abs());
        }

        return time;
    }

    public override string ToString() => IsBall
        ? FormattableString.Invariant($"num {Number} (({PoolMath.FixedToFloat(Ball!.X)},{PoolMath.FixedToFloat(Ball.Y)}) {PoolMath.FixedToFloat(Ball.Radius)})")
        : $"num {Number} ({Segment})";
}
