using System;
using YPool.Original.Numerics;

namespace YPool.Original.Pool;

/// <summary>
/// The physics' table trigonometry, on <see cref="Fixed"/> angles in radians. Angles are converted to table
/// units (128 per π) to index the cosine, tangent and arc-cosine tables. Clients and server simulate shots
/// independently and must agree, so every step is exact integer arithmetic.
/// </summary>
public static partial class PoolMath
{
    /// <summary>π/180, for degrees.</summary>
    public static readonly Fixed PiOver180 = Fixed.Pi / Fixed.FromInt(180);

    // A quarter turn and a half turn, in table units.
    private const int QuarterTurnUnits = 0x400000;
    private const long HalfTurnUnits = 0x800000L;

    /// <summary>The angle whose tangent is <paramref name="tan"/>: a binary search of the tangent table.</summary>
    public static Fixed TanToAngle(Fixed tan)
    {
        int low;
        int high;

        if (tan >= Fixed.Zero)
        {
            low = 0;
            high = 127;
        }
        else
        {
            low = 128;
            high = 255;
        }

        int middle;
        int delta;

        do
        {
            middle = (int)((uint)(low + high) >> 1);
            delta = tan.Raw - TanTable[middle];

            if (delta > 0)
            {
                low = middle + 1;
            }
            else if (delta < 0)
            {
                high = middle - 1;
            }
        }
        while (low <= high && delta != 0);

        if (tan >= Fixed.Zero)
        {
            return TableUnitsToAngle(Fixed.FromRaw(middle << 15));
        }

        return TableUnitsToAngle(Fixed.FromRaw((int)(-8388608L + ((long)middle << 15))));
    }

    /// <summary>
    /// The arc-cosine of <paramref name="value"/> (in [-1, 1]), from the table. (It was called arctan in the
    /// original; the name is kept for the callers.)
    /// </summary>
    public static Fixed Arctan(Fixed value)
    {
        if (value.Raw - int.MinValue + 0x10000 > unchecked((int)0x80020000))
        {
            throw new ArgumentOutOfRangeException(nameof(value), $"fixed variable {value} out of bounds.");
        }

        return TableUnitsToAngle(Fixed.FromRaw(AcosTable[(value.Raw + 0x10000 + 127) >> 8]));
    }

    /// <summary>The two-argument arctangent of (<paramref name="y"/>, <paramref name="x"/>), in radians.</summary>
    public static Fixed Arctan(Fixed y, Fixed x)
    {
        if (x == Fixed.Zero)
        {
            if (y == Fixed.Zero)
            {
                return Fixed.Zero;
            }

            return TableUnitsToAngle(Fixed.FromRaw(y >= Fixed.Zero ? QuarterTurnUnits : -QuarterTurnUnits));
        }

        var angle = y / x;

        if (angle == Fixed.Zero && y.Abs() > x.Abs())
        {
            return TableUnitsToAngle(Fixed.FromRaw(y >= Fixed.Zero ? QuarterTurnUnits : -QuarterTurnUnits));
        }

        angle = AngleToTableUnits(TanToAngle(angle));

        if ((angle > Fixed.Zero && y < Fixed.Zero) || (angle < Fixed.Zero && y > Fixed.Zero))
        {
            angle = -angle;
        }

        if (x >= Fixed.Zero)
        {
            return TableUnitsToAngle(angle);
        }

        angle = Fixed.FromRaw((int)(y >= Fixed.Zero ? angle.Raw + HalfTurnUnits : angle.Raw - HalfTurnUnits));
        angle = TableUnitsToAngle(angle);

        return angle >= Fixed.Zero ? Fixed.Pi * 2 - angle : Fixed.Pi * -2 - angle;
    }

    public static Fixed Cos(Fixed angle) => Fixed.FromRaw(CosTable[(int)(((AngleToTableUnits(angle).Raw + 16384L) >> 15) & 511L)]);

    public static Fixed Sin(Fixed angle) =>
        Fixed.FromRaw(CosTable[(int)((uint)(AngleToTableUnits(angle).Raw - QuarterTurnUnits + 16384) >> 15) & 0x1ff]);

    /// <summary>Radians to table units (128 per π).</summary>
    public static Fixed AngleToTableUnits(Fixed angle) => angle * Fixed.FromInt(128) / Fixed.Pi;

    /// <summary>Table units to radians.</summary>
    public static Fixed TableUnitsToAngle(Fixed units) => units / Fixed.FromInt(128) * Fixed.Pi;
}
