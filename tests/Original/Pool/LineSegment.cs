using System;
using YPool.Original.Numerics;

namespace YPool.Original.Pool;

/// <summary>
/// A fixed-point line segment, normalised so that X1 &lt;= X2. (The original called it a pocket, which it is not:
/// the cushions are made of these.)
/// </summary>
[SnapshotState(Kind = 4)]
public sealed partial class LineSegment
{
    public Fixed X1;
    public Fixed Y1;
    public Fixed X2;
    public Fixed Y2;

    public LineSegment() => Set(Fixed.Zero, Fixed.Zero, Fixed.Zero, Fixed.Zero);

    public LineSegment(Fixed x1, Fixed y1, Fixed x2, Fixed y2) => Set(x1, y1, x2, y2);

    public void Set(Fixed x1, Fixed y1, Fixed x2, Fixed y2)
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

    /// <summary>Intersects with <paramref name="other"/>: writes the hit point and returns true if they cross.</summary>
    /// <remarks>
    /// The slopes are 32-bit and the intercepts 64-bit; where each value is widened decides the exact result.
    /// </remarks>
    public bool Intersect(LineSegment other, YIPoint hit) => Intersect(other, hit, steepAsVertical: false, Fixed.Zero);

    /// <summary>
    /// As <see cref="Intersect(LineSegment, YIPoint)"/>; with <paramref name="steepAsVertical"/>, <paramref name="other"/>
    /// steeper than 1 024 to 1 is taken as vertical (its x moves less than 1/1 000 of a pixel along its height): its
    /// slope is past what 16.16 holds, and wrapped round, it missed what it crossed (docs/divergences.md row 59).
    /// A crossing up to <paramref name="endSlack"/> past either end of this segment (in x, or in y when it's
    /// vertical) counts too: through the point where two cushions meet, the crossing rounded just past the end of
    /// both, and neither was hit (row 61).
    /// </summary>
    public bool Intersect(LineSegment other, YIPoint hit, bool steepAsVertical, Fixed endSlack)
    {
        var left = X1 - endSlack;
        var right = X2 + endSlack;

        // Every case below needs the crossing's x within both segments' x ranges: segments side by side never cross
        // (said first, for speed).
        if (other.X2 < left || other.X1 > right)
        {
            return false;
        }

        var deltaX = X2 - X1;
        var otherDeltaX = other.X2 - other.X1;

        if (steepAsVertical && otherDeltaX != Fixed.Zero
            && Math.Abs((long)(other.Y2 - other.Y1).Raw) > Math.Abs((long)otherDeltaX.Raw) * 1024)
        {
            otherDeltaX = Fixed.Zero;
        }

        if (otherDeltaX != Fixed.Zero && deltaX != Fixed.Zero)
        {
            var slope = (Y2 - Y1) / deltaX;
            var otherSlope = (other.Y2 - other.Y1) / otherDeltaX;
            var intercept = (Fixed64)Y1 - (Fixed64)slope * X1;
            var otherIntercept = (Fixed64)other.Y2 - (Fixed64)otherSlope * other.X2;
            var slopeDelta = slope - otherSlope;

            if (slopeDelta == Fixed.Zero)
            {
                return false;
            }

            var x = (Fixed)((otherIntercept - intercept) / slopeDelta);

            if (x < left || x > right || x < other.X1 || x > other.X2)
            {
                return false;
            }

            hit.X = x;
            hit.Y = (Fixed)((Fixed64)slope * x + intercept);

            return true;
        }

        if (otherDeltaX == Fixed.Zero)
        {
            if (deltaX == Fixed.Zero)
            {
                return false;
            }

            var x = other.X1;
            var slope = (Y2 - Y1) / deltaX;
            var intercept = (Fixed64)Y1 - (Fixed64)slope * X1;
            var y = (Fixed64)slope * x + intercept;
            var minY = other.Y2 < other.Y1 ? other.Y2 : other.Y1;
            var maxY = other.Y2 < other.Y1 ? other.Y1 : other.Y2;

            if (y < minY || y > maxY || x < left || x > right)
            {
                return false;
            }

            hit.X = x;
            hit.Y = (Fixed)y;

            return true;
        }

        {
            var x = X1;
            Fixed64 slope = (other.Y2 - other.Y1) / otherDeltaX;
            var intercept = (Fixed64)other.Y1 - slope * other.X1;
            var y = slope * x + intercept;
            var minY = (Y2 < Y1 ? Y2 : Y1) - endSlack;
            var maxY = (Y2 < Y1 ? Y1 : Y2) + endSlack;

            if (y < minY || y > maxY || x < other.X1 || x > other.X2)
            {
                return false;
            }

            hit.X = x;
            hit.Y = (Fixed)y;

            return true;
        }
    }

    public override string ToString() => FormattableString.Invariant($"({X1.ToFloat()},{Y1.ToFloat()}  {X2.ToFloat()},{Y2.ToFloat()})");
}
