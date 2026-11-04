using YPool.Common.Numerics;

namespace YPool.Common.Pool;

/// <summary>Port of <c>common.po.PoolMath2</c>: the 64-bit helpers behind <see cref="PoolMath"/>.</summary>
public static class PoolMath64
{
    public const long Pi = 0x3243fL;
    public const long Two = 0x20000L;
    public const long One = 0x10000L;
    public const long Four = 0x40000L;

    /// <summary>
    /// Fixed-point division on longs. Division by zero returns <c>long.MaxValue</c> (the Java prints a
    /// warning and does the same). Overflow wraps like Java.
    /// </summary>
    public static long Divide(long dividend, long divisor)
    {
        if (divisor == 0L)
        {
            return long.MaxValue;
        }

        var sign = (dividend >= 0L || divisor <= 0L) && (dividend <= 0L || divisor >= 0L) ? 1 : -1;

        return WrappingMath.Abs(WrappingMath.Divide(dividend << 16, divisor)) * sign;
    }

    public static long Multiply(long left, long right) => (left * right) >> 16;

    /// <summary>Bitwise integer square root on the 16.16 value (result shifted back by 8).</summary>
    public static long Sqrt(long value)
    {
        if (value == 0L)
        {
            return 0L;
        }

        var result = 0L;
        var bit = 0x100000L;

        do
        {
            result ^= bit;

            if (result * result > value)
            {
                result ^= bit;
            }
        }
        while ((bit >>= 1) != 0L);

        return result << 8;
    }

    public static int ToInt(long value) => (int)value;
}
