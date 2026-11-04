using System;
using System.Globalization;

namespace YPool.Common.Numerics;

/// <summary>
/// A 16.16 fixed-point number in a <see cref="long"/>: the wide intermediate of the physics (squared lengths, dot
/// products, distances). As with <see cref="Fixed"/>, every operation is defined exactly:
/// <list type="bullet">
/// <item><c>+</c>, <c>-</c> wrap; <c>a * b</c> is <c>a * b &gt;&gt; 16</c> on the raw values (the product wraps in 64
/// bits).</item>
/// <item><c>a / b</c> is <c>|(a &lt;&lt; 16) / b|</c> with the sign of the quotient applied afterwards; dividing by zero
/// gives <see cref="MaxValue"/>.</item>
/// </list>
/// </summary>
public readonly struct Fixed64 : IEquatable<Fixed64>, IComparable<Fixed64>, IFormattable
{
    public Fixed64(long raw) => Raw = raw;

    /// <summary>The value times 65536.</summary>
    public long Raw { get; }

    public static Fixed64 Zero => default;

    public static Fixed64 One => new(0x10000L);

    public static Fixed64 Two => new(0x20000L);

    public static Fixed64 Four => new(0x40000L);

    public static Fixed64 MaxValue => new(long.MaxValue);

    /// <summary>
    /// The square root, bit by bit: the largest r below 2^21 with r·r ≤ <see cref="Raw"/>, shifted left by 8 (so the
    /// result is in 16.16 again). 0 for zero or less.
    /// </summary>
    public Fixed64 Sqrt()
    {
        var value = Raw;

        if (value == 0L)
        {
            return Zero;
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

        return new Fixed64(result << 8);
    }

    public static Fixed64 operator +(Fixed64 left, Fixed64 right) => new(left.Raw + right.Raw);

    public static Fixed64 operator -(Fixed64 left, Fixed64 right) => new(left.Raw - right.Raw);

    public static Fixed64 operator -(Fixed64 value) => new(-value.Raw);

    public static Fixed64 operator *(Fixed64 left, Fixed64 right) => new((left.Raw * right.Raw) >> Fixed.FractionBits);

    public static Fixed64 operator /(Fixed64 dividend, Fixed64 divisor)
    {
        if (divisor.Raw == 0L)
        {
            return MaxValue;
        }

        long left = dividend.Raw, right = divisor.Raw;
        var sign = (left >= 0L || right <= 0L) && (left <= 0L || right >= 0L) ? 1 : -1;

        return new Fixed64(WrappingMath.Abs(WrappingMath.Divide(left << Fixed.FractionBits, right)) * sign);
    }

    // Temporary, while the physics moves onto Fixed64 (see Fixed.Multiply).
    public static Fixed64 Multiply(Fixed64 left, Fixed64 right) => left * right;

    public static Fixed64 Divide(Fixed64 dividend, Fixed64 divisor) => dividend / divisor;

    public static bool operator ==(Fixed64 left, Fixed64 right) => left.Raw == right.Raw;

    public static bool operator !=(Fixed64 left, Fixed64 right) => left.Raw != right.Raw;

    public static bool operator <(Fixed64 left, Fixed64 right) => left.Raw < right.Raw;

    public static bool operator >(Fixed64 left, Fixed64 right) => left.Raw > right.Raw;

    public static bool operator <=(Fixed64 left, Fixed64 right) => left.Raw <= right.Raw;

    public static bool operator >=(Fixed64 left, Fixed64 right) => left.Raw >= right.Raw;

    public bool Equals(Fixed64 other) => Raw == other.Raw;

    public override bool Equals(object? obj) => obj is Fixed64 other && Raw == other.Raw;

    public override int GetHashCode() => Raw.GetHashCode();

    public int CompareTo(Fixed64 other) => Raw.CompareTo(other.Raw);

    public override string ToString() => Raw.ToString(CultureInfo.InvariantCulture);

    public string ToString(string? format, IFormatProvider? formatProvider) => Raw.ToString(format, formatProvider);
}
