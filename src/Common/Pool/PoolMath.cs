using System;
using YPool.Common.Numerics;

namespace YPool.Common.Pool;

/// <summary>
/// Port of <c>common.po.PoolMath</c>: 16.16 fixed-point arithmetic and table trigonometry.
/// Every operation must match the Java bit-for-bit, because clients and server simulate shots
/// independently and must agree. All arithmetic wraps like Java <c>int</c>.
/// </summary>
public static partial class PoolMath
{
    /// <summary>π in 16.16 (Java <c>pi</c>).</summary>
    public const int Pi = 0x3243f;

    /// <summary>π/2 in 16.16 (Java <c>c</c>).</summary>
    public const int HalfPi = 0x19220;

    /// <summary>1.0 (Java <c>n_1</c>).</summary>
    public const int One = 0x10000;

    /// <summary>2.0 (Java <c>n_2</c>).</summary>
    public const int Two = 0x20000;

    /// <summary>4.0 (Java <c>four</c>).</summary>
    public const int Four = 0x40000;

    /// <summary>5.0 (Java <c>n_5</c>).</summary>
    public const int Five = 0x50000;

    /// <summary>100.0 (Java <c>n_100</c>).</summary>
    public const int Hundred = 0x640000;

    /// <summary>π/180 (Java <c>pi_180</c>).</summary>
    public static readonly int PiOver180 = Divide(Pi, IntToFixed(180));

    /// <summary>Java <c>Aa</c>: binary-search the tangent table and return the angle (in table units → radians).</summary>
    public static int TanToAngle(int tan)
    {
        int low, high;

        if (tan >= 0)
        {
            low = 0;
            high = 127;
        }
        else
        {
            low = 128;
            high = 255;
        }

        int middle, delta;

        do
        {
            middle = (int)((uint)(low + high) >> 1);
            delta = tan - TanTable[middle];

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

        if (tan >= 0)
        {
            return TableUnitsToAngle(middle << 15);
        }

        return TableUnitsToAngle((int)(-8388608L + ((long)middle << 15)));
    }

    public static int Add(int left, int right) => left + right;

    /// <summary>Java <c>arctan(int)</c>: arc-cosine of a value in [-1, 1] via the table (name kept from Java).</summary>
    public static int Arctan(int value)
    {
        if (value - int.MinValue + 0x10000 > unchecked((int)0x80020000))
        {
            throw new ArgumentOutOfRangeException(nameof(value), $"fixed variable {value} out of bounds.");
        }

        return TableUnitsToAngle(AcosTable[(value + 0x10000 + 127) >> 8]);
    }

    /// <summary>Java <c>arctan(int, int)</c>: two-argument arctangent (y, x) in 16.16 radians.</summary>
    public static int Arctan(int y, int x)
    {
        if (x == 0)
        {
            if (y == 0)
            {
                return 0;
            }

            return TableUnitsToAngle(y >= 0 ? 0x400000 : -0x400000);
        }

        var angle = Divide(y, x);

        if (angle == 0 && WrappingMath.Abs(y) > WrappingMath.Abs(x))
        {
            return TableUnitsToAngle(y >= 0 ? 0x400000 : -0x400000);
        }

        angle = AngleToTableUnits(TanToAngle(angle));

        if ((angle > 0 && y < 0) || (angle < 0 && y > 0))
        {
            angle = -angle;
        }

        if (x >= 0)
        {
            return TableUnitsToAngle(angle);
        }

        if (y >= 0)
        {
            angle = (int)(angle + 0x800000L);
        }
        else
        {
            angle = (int)(angle - 0x800000L);
        }

        angle = TableUnitsToAngle(angle);

        if (angle >= 0)
        {
            angle = 2 * Pi - angle;
        }
        else
        {
            angle = -2 * Pi - angle;
        }

        return angle;
    }

    public static int Cos(int angle) => CosTable[(int)(((AngleToTableUnits(angle) + 16384L) >> 15) & 511L)];

    public static int Sin(int angle) => CosTable[(int)((uint)(AngleToTableUnits(angle) - 0x400000 + 16384) >> 15) & 0x1ff];

    /// <summary>Fixed-point division, saturated to the int range.</summary>
    public static int Divide(int dividend, int divisor)
    {
        var result = PoolMath64.Divide(dividend, divisor);

        if (result > int.MaxValue)
        {
            result = int.MaxValue;
        }
        else if (result < int.MinValue)
        {
            result = int.MinValue;
        }

        return (int)result;
    }

    /// <summary>Java <c>floatToYInt</c>: <c>(int)(f * 65536F)</c>, computed in single precision and saturated.</summary>
    public static int FloatToFixed(float value) => (int)(value * 65536F);

    /// <summary>Java <c>Ga</c>: radians to table units (128 per π).</summary>
    public static int AngleToTableUnits(int angle) => Divide(Multiply(angle, IntToFixed(128)), Pi);

    /// <summary>Java <c>Ha</c>: clear the low 8 bits.</summary>
    public static int Truncate8(int value) => value & unchecked((int)0xffffff00);

    public static int IntToFixed(int value) => value << 16;

    public static int Multiply(int left, int right) => (int)(((long)left * right) >> 16);

    public static int Sqrt(int value) => (int)PoolMath64.Sqrt(value);

    /// <summary>Java <c>ua</c>: table units to radians.</summary>
    public static int TableUnitsToAngle(int units) => Multiply(Divide(units, IntToFixed(128)), Pi);

    /// <summary>Java <c>yintToFloat</c>.</summary>
    public static float FixedToFloat(int value) => (float)(value / 65536D);

    /// <summary>Java <c>yintToInt</c>.</summary>
    public static int FixedToInt(int value) => value >> 16;
}
