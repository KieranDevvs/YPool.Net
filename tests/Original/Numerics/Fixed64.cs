using System;
using System.Globalization;

namespace YPool.Original.Numerics;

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

    /// <summary>The largest root <see cref="Sqrt"/> gives before shifting: 21 bits, all set.</summary>
    private const long MaxRoot = (1L << 21) - 1;

    /// <summary>
    /// The square root as the original computed it, bit by bit: the largest r below 2^21 with r·r ≤ <see cref="Raw"/>,
    /// shifted left by 8 (so the result is in 16.16 again). 0 for zero or less.
    /// <para>Computed as the integer square root, capped at 2^21 - 1, which is the same number: setting bits from the
    /// top while the square stays within the value finds the floor of the square root when it is below 2^21, and
    /// all 21 bits otherwise. The double's root is within one of it (the value is below 2^53 there, so exact), and
    /// is corrected.</para>
    /// </summary>
    public Fixed64 Sqrt()
    {
        var value = Raw;

        if (value <= 0L)
        {
            return Zero;
        }

        if (value >= MaxRoot * MaxRoot)
        {
            return new Fixed64(MaxRoot << 8);
        }

        var root = (long)Math.Sqrt(value);

        if (root * root > value)
        {
            root--;
        }
        else if ((root + 1) * (root + 1) <= value)
        {
            root++;
        }

        return new Fixed64(root << 8);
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

        var left = dividend.Raw;
        var right = divisor.Raw;
        var sign = (left >= 0L || right <= 0L) && (left <= 0L || right >= 0L) ? 1 : -1;

        return new Fixed64(WrappingMath.Abs(WrappingMath.Divide(left << Fixed.FractionBits, right)) * sign);
    }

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
