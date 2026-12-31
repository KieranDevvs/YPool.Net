using System;
namespace YPool.Original.Numerics;

/// <summary>
/// The original's numeric semantics where they differ from C#'s. The pool physics depends on these exactly:
/// <list type="bullet">
/// <item>The absolute value of <c>int.MinValue</c> is <c>int.MinValue</c> (C#'s <c>Math.Abs</c> throws).</item>
/// <item><c>long.MinValue / -1</c> wraps (C# division throws <see cref="OverflowException"/>).</item>
/// <item>Rounding is half-up (towards +infinity), not banker's rounding.</item>
/// </list>
/// Float-to-integer casts saturate (NaN becomes 0) in .NET 9+ as they did in the original, so plain C# casts are used.
/// </summary>
public static class WrappingMath
{
    public static int Abs(int value) => value < 0 ? -value : value;

    public static long Abs(long value) => value < 0 ? -value : value;

    public static float Abs(float value) => Math.Abs(value);

    public static double Abs(double value) => Math.Abs(value);

    /// <summary>Truncating division that wraps on <c>MinValue / -1</c>.</summary>
    public static int Divide(int dividend, int divisor)
    {
        if (divisor == 0)
        {
            throw new DivideByZeroException();
        }

        return divisor == -1 ? -dividend : dividend / divisor;
    }

    /// <summary>Truncating division that wraps on <c>MinValue / -1</c>.</summary>
    public static long Divide(long dividend, long divisor)
    {
        if (divisor == 0)
        {
            throw new DivideByZeroException();
        }

        return divisor == -1 ? -dividend : dividend / divisor;
    }

    /// <summary>Truncating remainder that gives 0 on <c>MinValue % -1</c> instead of throwing.</summary>
    public static int Rem(int dividend, int divisor)
    {
        if (divisor == 0)
        {
            throw new DivideByZeroException();
        }

        return divisor == -1 ? 0 : dividend % divisor;
    }

    /// <summary>
    /// The largest whole number whose square is no more than <paramref name="value"/> (0 for zero or less), for values
    /// below 2^62. The double's root is within a step or two of it, and is corrected, so it is the same everywhere.
    /// </summary>
    public static long IntegerRoot(long value)
    {
        if (value <= 0L)
        {
            return 0L;
        }

        var root = (long)Math.Sqrt(value);

        while (root * root > value)
        {
            root--;
        }

        while ((root + 1L) * (root + 1L) <= value)
        {
            root++;
        }

        return root;
    }

    /// <summary>Rounds half up: floor(x + 1/2) evaluated exactly, saturating to long; NaN gives 0.</summary>
    public static long RoundHalfUp(double value)
    {
        if (double.IsNaN(value))
        {
            return 0;
        }

        var floor = Math.Floor(value);
        var result = value - floor >= 0.5 ? floor + 1.0 : floor;

        return (long)result;
    }

    /// <summary>Rounds half up: floor(x + 1/2) evaluated exactly, saturating to int; NaN gives 0.</summary>
    public static int RoundHalfUp(float value)
    {
        if (float.IsNaN(value))
        {
            return 0;
        }

        var floor = MathF.Floor(value);
        var result = value - floor >= 0.5f ? floor + 1.0f : floor;

        return (int)result;
    }
}
