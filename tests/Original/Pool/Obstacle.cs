using System;
using YPool.Original.Numerics;
namespace YPool.Original.Pool;

/// <summary>
/// A cushion segment (or, unused in practice, a fixed ball).
/// Row format: <c>{kind, x1, y1, x2, y2, nx, ny, corner}</c>; the normal is the segment rotated by π/2,
/// flipped to face <c>(nx, ny)</c>.
/// </summary>
public sealed class Obstacle
{
    private readonly Fixed _far = Fixed.FromInt(1000);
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
            Segment = new LineSegment(Fixed.FromInt(row[1]), Fixed.FromInt(row[2]), Fixed.FromInt(row[3]), Fixed.FromInt(row[4]));
            var normal = new YIVector(Segment.X2 - Segment.X1, Segment.Y2 - Segment.Y1);
            normal.Rotate(Fixed.HalfPi);
            var facing = new YIVector(Fixed.FromInt(row[5]), Fixed.FromInt(row[6]));

            if (normal.AngleTo(facing) > Fixed.HalfPi)
            {
                normal.Negate2();
            }

            Normal = normal;
            Normal.Normalize();
        }

        Number = context.NextObstacleNumber++;
    }

    public LineSegment? Segment { get; }

    /// <summary>Unit normal of the cushion.</summary>
    public YIVector? Normal { get; }

    public bool IsBall { get; }

    public PoolBall? Ball { get; }

    public int Number { get; }

    public int[] Row { get; }

    /// <summary>The bounce normal for <paramref name="ball"/>.</summary>
    public YIVector NormalFor(PoolBall ball) => IsBall ? new YIVector(Ball!, ball) : Normal!;

    /// <summary>Time (fraction of a tick, 16.16) until <paramref name="ball"/> hits this obstacle.</summary>
    public Fixed TimeToHit(PoolBall ball) => IsBall ? ball.TimeToBall(Ball!) : TimeToSegment(ball);

    private Fixed TimeToSegment(PoolBall ball)
    {
        var time = _far;
        var x = ball.X;
        var y = ball.Y;
        var velocity = ball.Velocity;
        _path.Set(x, y, x + velocity.X, y + velocity.Y);

        if (velocity.Dot(Normal!) > Fixed64.Zero)
        {
            return time;
        }

        // On the cushion's line already, or a hair past it, and heading in (not along it: rolling along a cushion isn't
        // hitting it): it hits now (docs/divergences.md row 59).
        if (!ball.HitOnLine && !ball.GameContext.LegacyCushionCrossing && velocity.Dot(Normal!) < Fixed64.Zero && IsOnLine(x, y))
        {
            ball.HitOnLine = true;

            return Fixed.Zero;
        }

        time /= 10;

        var context = ball.GameContext;

        if (Segment!.Intersect(_path, _hit, steepAsVertical: !context.LegacyCushionCrossing, context.LegacyCushionEnds ? Fixed.Zero : EndSlack))
        {
            var distance = ball.Distance(_hit);
            time = distance / velocity.Abs();
        }

        return time;
    }

    /// <summary>How far past either end of a cushion a crossing still hits it (1/64 of a pixel; docs/divergences.md row 61).</summary>
    private static readonly Fixed EndSlack = Fixed.FromRaw(1024);

    /// <summary>How far past a cushion's line (into the cushion) a ball's centre may be and still be on it.</summary>
    private static readonly Fixed64 Past = Fixed.Two;

    /// <summary>How far in front of the line a ball's centre is on it.</summary>
    private static readonly Fixed64 InFront = Fixed.FromRaw(4096);

    /// <summary>
    /// A ball's centre at (x, y) is on this cushion's line (within 1/16 of a pixel in front of it, or 2 pixels past
    /// it), along its length. A tick can end with a ball exactly on the line, the crossing then falling at the very
    /// end of one tick's path and before the start of the next's, so neither finds it: the ball went through.
    /// </summary>
    private bool IsOnLine(Fixed x, Fixed y)
    {
        var segment = Segment!;
        Fixed64 lineX = segment.X2 - segment.X1;
        Fixed64 lineY = segment.Y2 - segment.Y1;
        Fixed64 fromStartX = x - segment.X1;
        Fixed64 fromStartY = y - segment.Y1;

        // In front of the line (on the table's side) by the normal's measure: the normal is a unit vector.
        var inFront = fromStartX * Normal!.X + fromStartY * Normal.Y;

        if (inFront > InFront || inFront < -Past)
        {
            return false;
        }

        var along = fromStartX * lineX + fromStartY * lineY;

        return along >= Fixed64.Zero && along <= lineX * lineX + lineY * lineY;
    }

    public override string ToString() => IsBall
        ? FormattableString.Invariant($"num {Number} (({(Ball!.X).ToFloat()},{Ball.Y.ToFloat()}) {Ball.Radius.ToFloat()})")
        : $"num {Number} ({Segment})";
}
