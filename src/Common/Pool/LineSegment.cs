using System;

namespace YPool.Common.Pool;

/// <summary>
/// Port of <c>common.po.PoolPocket</c>, which is not a pocket but a fixed-point line segment
/// (Java fields a,b,c,d), normalised so that X1 &lt;= X2.
/// </summary>
public sealed class LineSegment
{
    public int X1;
    public int Y1;
    public int X2;
    public int Y2;

    public LineSegment() => Set(0, 0, 0, 0);

    public LineSegment(int x1, int y1, int x2, int y2) => Set(x1, y1, x2, y2);

    /// <summary>Java <c>Iw</c>.</summary>
    public void Set(int x1, int y1, int x2, int y2)
    {
        if (x1 <= x2)
        {
            X1 = x1;
            Y1 = y1;
            X2 = x2;
            Y2 = y2;
        }
        else
        {
            X1 = x2;
            Y1 = y2;
            X2 = x1;
            Y2 = y1;
        }
    }

    /// <summary>Java <c>sw</c>: intersect with <paramref name="other"/>; writes the hit point and returns true on success.</summary>
    public bool Intersect(LineSegment other, YIPoint hit)
    {
        var deltaX = X2 - X1;
        var odx = other.X2 - other.X1;

        if (odx != 0 && deltaX != 0)
        {
            var slope = PoolMath.Divide(Y2 - Y1, deltaX);
            var otherSlope = PoolMath.Divide(other.Y2 - other.Y1, odx);
            var intercept = Y1 - PoolMath64.Multiply(slope, X1);
            var otherIntercept = other.Y2 - PoolMath64.Multiply(otherSlope, other.X2);
            var slopeDelta = slope - otherSlope;

            if (slopeDelta == 0)
            {
                return false;
            }

            var x = (int)PoolMath64.Divide(otherIntercept - intercept, slopeDelta);

            if (x < X1 || x > X2 || x < other.X1 || x > other.X2)
            {
                return false;
            }

            hit.X = x;
            hit.Y = (int)(PoolMath64.Multiply(slope, x) + intercept);

            return true;
        }

        if (odx == 0)
        {
            if (deltaX == 0)
            {
                return false;
            }

            var x = other.X1;
            var slope = PoolMath.Divide(Y2 - Y1, deltaX);
            var intercept = Y1 - PoolMath64.Multiply(slope, X1);
            var y = PoolMath64.Multiply(slope, x) + intercept;
            var minY = other.Y2 < other.Y1 ? other.Y2 : other.Y1;
            var maxY = other.Y2 < other.Y1 ? other.Y1 : other.Y2;

            if (y < minY || y > maxY || x < X1 || x > X2)
            {
                return false;
            }

            hit.X = x;
            hit.Y = (int)y;

            return true;
        }

        {
            var x = X1;
            long slope = PoolMath.Divide(other.Y2 - other.Y1, odx);
            var intercept = other.Y1 - PoolMath64.Multiply(slope, other.X1);
            var y = PoolMath64.Multiply(slope, x) + intercept;
            var minY = Y2 < Y1 ? Y2 : Y1;
            var maxY = Y2 < Y1 ? Y1 : Y2;

            if (y < minY || y > maxY || x < other.X1 || x > other.X2)
            {
                return false;
            }

            hit.X = x;
            hit.Y = (int)y;

            return true;
        }
    }

    public override string ToString() => FormattableString.Invariant(
        $"({PoolMath.FixedToFloat(X1)},{PoolMath.FixedToFloat(Y1)}  {PoolMath.FixedToFloat(X2)},{PoolMath.FixedToFloat(Y2)})");
}
