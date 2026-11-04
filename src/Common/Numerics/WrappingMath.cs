using System;
namespace YPool.Common.Numerics;

/// <summary>
/// Java numeric semantics that differ from C#. The pool physics depends on these exactly:
/// <list type="bullet">
/// <item><c>Math.abs(int.MinValue)</c> returns <c>int.MinValue</c> in Java but throws in C#.</item>
/// <item><c>long.MinValue / -1</c> wraps in Java but throws <see cref="OverflowException"/> in C#.</item>
/// <item><c>Math.round</c> is half-up (towards +infinity) in Java, not banker's rounding.</item>
/// </list>
/// Float-to-integer casts saturate (NaN becomes 0) in both Java and .NET 9+, so plain C# casts are used.
/// </summary>
public static class WrappingMath
{
    public static int Abs(int value) => value < 0 ? -value : value;

    public static long Abs(long value) => value < 0 ? -value : value;

    public static float Abs(float value) => Math.Abs(value);

    public static double Abs(double value) => Math.Abs(value);

    /// <summary>Java <c>int / int</c>: truncating division that wraps on <c>MinValue / -1</c>.</summary>
    public static int Divide(int dividend, int divisor)
    {
        if (divisor == 0)
        {
            throw new DivideByZeroException();
        }

        return divisor == -1 ? -dividend : dividend / divisor;
    }

    /// <summary>Java <c>long / long</c>: truncating division that wraps on <c>MinValue / -1</c>.</summary>
    public static long Divide(long dividend, long divisor)
    {
        if (divisor == 0)
        {
            throw new DivideByZeroException();
        }

        return divisor == -1 ? -dividend : dividend / divisor;
    }

    /// <summary>Java <c>int % int</c> (no exception on <c>MinValue % -1</c>).</summary>
    public static int Rem(int dividend, int divisor)
    {
        if (divisor == 0)
        {
            throw new DivideByZeroException();
        }

        return divisor == -1 ? 0 : dividend % divisor;
    }

    /// <summary>Java <c>Math.round(double)</c>: floor(x + 1/2) evaluated exactly, saturating to long; NaN gives 0.</summary>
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

    /// <summary>Java <c>Math.round(float)</c>: floor(x + 1/2) evaluated exactly, saturating to int; NaN gives 0.</summary>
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
