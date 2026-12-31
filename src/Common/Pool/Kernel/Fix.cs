using System;

namespace YPool.Common.Pool.Kernel;

/// <summary>
/// 16.16 fixed-point arithmetic on plain ints (a value is its raw number / 65536), as <c>Fixed</c> and <c>Fixed64</c> do it.
/// Nothing here wraps: each method says what it needs for that, and the proofs show that every caller keeps to it.
/// </summary>
public static class Fix
{
    public const int One = 0x10000;
    public const int MaxValue = 0x7fffffff;
    public const int MinValue = -0x7fffffff - 1;

    /// <summary>The largest root <see cref="Root"/> gives before shifting: 21 bits, all set.</summary>
    public const long MaxRoot = 0x1fffff;

    //@ requires value != MinValue
    //@ ensures result == Size(value)
    public static int Abs(int value) => value < 0 ? -value : value;

    public static int Least(int first, int second) => first <= second ? first : second;

    public static int Most(int first, int second) => first >= second ? first : second;

    /// <summary>The product, rounded down.</summary>
    //@ opaque
    //@ requires Fits(first, second)
    //@ ensures Within(result, 0x4000_0000)
    //@ ensures Within(first, One) ==> Within(result, Size(second))
    //@ ensures Within(second, One) ==> Within(result, Size(first))
    //@ ensures Within(first, 2 * One) ==> Within(result, 2 * Size(second))
    //@ ensures Within(second, 2 * One) ==> Within(result, 2 * Size(first))
    //@ ensures Within(first, 4 * One) ==> Within(result, 4 * Size(second))
    //@ ensures (first >= 0 && second >= 0) || (first <= 0 && second <= 0) ==> result >= 0
    //@ ensures (first >= 0 && second <= 0) || (first <= 0 && second >= 0) ==> result <= 0
    //@ by TimesBounds(first, second)
    public static int Times(int first, int second) => (int)(((long)first * second) >> 16);

    /// <summary>The product in 64 bits, rounded down.</summary>
    //@ opaque
    //@ requires Within(first, 0x8000_0000) && Within(second, 0x8000_0000)
    //@ ensures Within(result, 0x4000_0000_0000)
    //@ ensures Within(first, 2 * One) ==> Within(result, 2 * Size(second))
    //@ ensures Within(second, 2 * One) ==> Within(result, 2 * Size(first))
    //@ ensures (first >= 0 && second >= 0) || (first <= 0 && second <= 0) ==> result >= 0
    //@ ensures (first >= 0 && second <= 0) || (first <= 0 && second >= 0) ==> result <= 0
    //@ by WideBounds(first, second)
    public static long Times64(long first, long second) => (first * second) >> 16;

    /// <summary>The quotient, rounded towards zero and kept to 32 bits; by zero, the largest value.</summary>
    //@ opaque
    //@ ensures divisor != 0 && Size(value) <= Size(divisor) ==> Within(result, One)
    //@ ensures divisor != 0 && Size(value) <= 2 * Size(divisor) ==> Within(result, 2 * One)
    //@ ensures divisor != 0 && Size(value) <= 4 * Size(divisor) ==> Within(result, 4 * One)
    //@ ensures divisor > 0 && value >= 0 ==> result >= 0
    //@ ensures divisor > 0 && value <= 0 ==> result <= 0
    //@ by OverBounds(value, divisor)
    //@ assert divisor != 0 ==> Within(Cut(value * Unit, divisor), 0x8000_0000_0000)
    public static int Over(int value, int divisor)
    {
        if (divisor == 0)
        {
            return MaxValue;
        }

        var quotient = ((long)value << 16) / divisor;

        return quotient > MaxValue ? MaxValue : quotient < MinValue ? MinValue : (int)quotient;
    }

    /// <summary>
    /// The largest whole number whose square is no more than <paramref name="value"/>. The double's root is only a first
    /// guess: whatever it is, the answer is the same.
    /// </summary>
    //@ opaque
    //@ requires 0 <= value <= 0x7fff_ffff * 0x7fff_ffff
    //@ ensures IsRoot(result, value) && result <= 0x7fff_ffff
    public static long WholeRoot(long value) => RootFrom(value, (long)Math.Sqrt(value));

    //@ requires 0 <= value <= 0x7fff_ffff * 0x7fff_ffff
    //@ ensures IsRoot(result, value) && result <= 0x7fff_ffff
    public static long RootFrom(long value, long guess)
    {
        var root = guess < 0 ? 0 : guess > 0x7fffffff ? 0x7fffffff : guess;

        //@ requires 0 <= value <= 0x7fff_ffff * 0x7fff_ffff
        //@ invariant 0 <= root <= 0x7fff_ffff
        //@ ensures IsRoot(result, value) && result <= 0x7fff_ffff
        //@ decreases root
        //@ by RootsBelow(root)
        while (root * root > value)
        {
            root--;
        }

        //@ requires 0 <= value <= 0x7fff_ffff * 0x7fff_ffff
        //@ invariant 0 <= root <= 0x7fff_ffff && root * root <= value
        //@ ensures IsRoot(result, value) && result <= 0x7fff_ffff
        //@ decreases 0x7fff_ffff - root
        //@ by RootsBelow(root)
        while (root < 0x7fffffff && (root + 1) * (root + 1) <= value)
        {
            root++;
        }

        return root;
    }

    /// <summary>The square root of a 16.16 value, in 16.16: the largest root below 2^21, shifted up by 8 (0 for zero or less).</summary>
    //@ opaque
    //@ ensures 0 <= result <= 0x1fff_ff00
    //@ ensures result == 0 <==> value <= 0
    //@ ensures result % 256 == 0
    //@ ensures 0 <= value < 0x400_0000_0000 ==> IsRoot(result / 256, value)
    //@ ensures value >= 0x3ff_ffc0_0001 ==> result == 0x1fff_ff00
    public static int Root(long value)
    {
        if (value <= 0)
        {
            return 0;
        }

        if (value >= MaxRoot * MaxRoot)
        {
            return (int)(MaxRoot * 256);
        }

        var root = WholeRoot(value);

        //@ by RootUnder(root, value, MaxRoot)
        return (int)(root * 256);
    }

    /// <summary>The whole part, rounded down.</summary>
    public static int Whole(int value) => value >> 16;
}
