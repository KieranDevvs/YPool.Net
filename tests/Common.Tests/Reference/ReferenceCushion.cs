using System;

namespace YPool.Common.Tests.Reference;

/// <summary>
/// A cushion segment (<c>Obstacle</c> with a <c>LineSegment</c>): its ends, ordered so that X1 &lt;= X2 as the engine's
/// segment orders them, and its unit normal facing the table.
/// </summary>
public sealed class ReferenceCushion
{
    /// <summary>How far in front of the line (on the table's side) a ball's centre is on it: 1/16 of a pixel.</summary>
    private const double InFront = 4096.0 / 65536;

    /// <summary>How far past the line (into the cushion) a ball's centre is still on it: 2 pixels.</summary>
    private const double Past = 2;

    /// <summary>A path steeper than this is taken as vertical (<c>LineSegment.Intersect</c>'s steepAsVertical).</summary>
    private const double Steep = 1024;

    /// <summary>
    /// How far past either end of the cushion (in x; in y for a vertical one) a crossing still counts: 1/64 of a pixel
    /// (<c>Obstacle.EndSlack</c>), so a path through the joint of a jaw and the pocket's wall hits one of them.
    /// </summary>
    private const double EndSlack = 1024.0 / 65536;

    public ReferenceCushion(int index, double x1, double y1, double x2, double y2, double facingX, double facingY)
    {
        Index = index;
        (X1, Y1, X2, Y2) = x1 <= x2 ? (x1, y1, x2, y2) : (x2, y2, x1, y1);

        // The segment turned a quarter turn, then flipped to face the table (the engine's angle to the facing is more
        // than a quarter turn exactly when the dot product is negative), then made a unit vector.
        var normal = new ReferenceVector(-(Y2 - Y1), X2 - X1);

        if (normal.Dot(new ReferenceVector(facingX, facingY)) < 0)
        {
            normal = -normal;
        }

        Normal = normal.Unit;
    }

    public int Index { get; }

    public double X1 { get; }

    public double Y1 { get; }

    public double X2 { get; }

    public double Y2 { get; }

    public ReferenceVector Normal { get; }

    /// <summary>
    /// The time (fraction of a tick) until <paramref name="ball"/> hits this cushion (<c>Obstacle.TimeToSegment</c>):
    /// 1000 heading away, 0 on the line and heading in (once a tick: it sets the ball's <c>HitOnLine</c>), the time
    /// to where this tick's path crosses the segment, or 100 if it doesn't.
    /// </summary>
    public double TimeToHit(ReferenceBall ball)
    {
        var velocity = ball.Velocity;
        var heading = velocity.Dot(Normal);

        if (heading > 0)
        {
            return 1000;
        }

        if (!ball.HitOnLine && heading < 0 && IsOnLine(ball.X, ball.Y))
        {
            ball.HitOnLine = true;

            return 0;
        }

        if (Intersect(ball.X, ball.Y, ball.X + velocity.X, ball.Y + velocity.Y, out var hitX, out var hitY))
        {
            var deltaX = hitX - ball.X;
            var deltaY = hitY - ball.Y;

            return Math.Sqrt(deltaX * deltaX + deltaY * deltaY) / velocity.Length;
        }

        return 100;
    }

    /// <summary>A ball's centre at (x, y) is on this cushion's line: 1/16 pixel in front of it to 2 pixels past it, along its length.</summary>
    private bool IsOnLine(double x, double y)
    {
        var lineX = X2 - X1;
        var lineY = Y2 - Y1;
        var fromStartX = x - X1;
        var fromStartY = y - Y1;
        var inFront = fromStartX * Normal.X + fromStartY * Normal.Y;

        if (inFront > InFront || inFront < -Past)
        {
            return false;
        }

        var along = fromStartX * lineX + fromStartY * lineY;

        return along >= 0 && along <= lineX * lineX + lineY * lineY;
    }

    /// <summary>
    /// Where the path from (startX, startY) to (endX, endY) crosses this segment (<c>LineSegment.Intersect</c>, with
    /// steepAsVertical and the end slack): by slopes and intercepts, branch for branch as the engine finds it.
    /// </summary>
    private bool Intersect(double startX, double startY, double endX, double endY, out double hitX, out double hitY)
    {
        hitX = 0;
        hitY = 0;
        var (pathX1, pathY1, pathX2, pathY2) = startX <= endX ? (startX, startY, endX, endY) : (endX, endY, startX, startY);

        var left = X1 - EndSlack;
        var right = X2 + EndSlack;

        if (pathX2 < left || pathX1 > right)
        {
            return false;
        }

        var deltaX = X2 - X1;
        var pathDeltaX = pathX2 - pathX1;

        // A 16.16 workaround (its slope wrapped round), but a branch of the algorithm all the same: a path steeper than
        // 1024 to 1 is taken as vertical, at its left end's x (less than 1/1024 of its height off).
        if (pathDeltaX != 0 && Math.Abs(pathY2 - pathY1) > Math.Abs(pathDeltaX) * Steep)
        {
            pathDeltaX = 0;
        }

        if (pathDeltaX != 0 && deltaX != 0)
        {
            var slope = (Y2 - Y1) / deltaX;
            var pathSlope = (pathY2 - pathY1) / pathDeltaX;
            var intercept = Y1 - slope * X1;
            var pathIntercept = pathY2 - pathSlope * pathX2;
            var slopeDelta = slope - pathSlope;

            if (slopeDelta == 0)
            {
                return false;
            }

            var x = (pathIntercept - intercept) / slopeDelta;

            if (x < left || x > right || x < pathX1 || x > pathX2)
            {
                return false;
            }

            hitX = x;
            hitY = slope * x + intercept;

            return true;
        }

        if (pathDeltaX == 0)
        {
            if (deltaX == 0)
            {
                return false;
            }

            var x = pathX1;
            var slope = (Y2 - Y1) / deltaX;
            var y = slope * x + (Y1 - slope * X1);

            if (y < Math.Min(pathY1, pathY2) || y > Math.Max(pathY1, pathY2) || x < left || x > right)
            {
                return false;
            }

            hitX = x;
            hitY = y;

            return true;
        }

        {
            var x = X1;
            var slope = (pathY2 - pathY1) / pathDeltaX;
            var y = slope * x + (pathY1 - slope * pathX1);

            if (y < Math.Min(Y1, Y2) - EndSlack || y > Math.Max(Y1, Y2) + EndSlack || x < pathX1 || x > pathX2)
            {
                return false;
            }

            hitX = x;
            hitY = y;

            return true;
        }
    }
}
