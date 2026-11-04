using System;
using System.Globalization;

namespace YPool.Common.Numerics;

/// <summary>
/// A 16.16 fixed-point number: <see cref="Raw"/> / 65536, in an <see cref="int"/>. The pool physics runs on these,
/// and its results must stay bit-exact, so every operation is defined exactly:
/// <list type="bullet">
/// <item><c>+</c>, <c>-</c> and negation wrap on overflow (the project is unchecked), as the 32-bit arithmetic did.</item>
/// <item><c>a * b</c> multiplies in 64 bits and shifts back: <c>(long)a * b &gt;&gt; 16</c>, truncated to 32 bits.</item>
/// <item><c>a / b</c> divides in 64 bits with its own sign handling and saturates to the 32-bit range; dividing by
/// zero gives <see cref="MaxValue"/>.</item>
/// <item><c>a * n</c> with an <see cref="int"/> scales the raw value (wrapping), so <c>Pi * 2</c> is 2π.</item>
/// </list>
/// <see cref="ToString()"/> is the raw value, so diagnostics read as they did when these were plain ints.
/// </summary>
public readonly struct Fixed : IEquatable<Fixed>, IComparable<Fixed>, IFormattable
{
    public const int FractionBits = 16;

    private const float FloatScale = 65536F;
    private const double DoubleScale = 65536D;

    private Fixed(int raw) => Raw = raw;

    /// <summary>The value times 65536.</summary>
    public int Raw { get; }

    public static Fixed Zero => default;

    /// <summary>The smallest step (1/65536).</summary>
    public static Fixed Epsilon => new(1);

    public static Fixed One => new(0x10000);

    public static Fixed Two => new(0x20000);

    public static Fixed Four => new(0x40000);

    public static Fixed Five => new(0x50000);

    public static Fixed Hundred => new(0x640000);

    /// <summary>π to 16 bits (0x3243f).</summary>
    public static Fixed Pi => new(0x3243f);

    /// <summary>π/2 to 16 bits (0x19220).</summary>
    public static Fixed HalfPi => new(0x19220);

    public static Fixed MaxValue => new(int.MaxValue);

    public static Fixed MinValue => new(int.MinValue);

    public static Fixed FromRaw(int raw) => new(raw);

    /// <summary>A whole number (wraps outside ±32768).</summary>
    public static Fixed FromInt(int value) => new(value << FractionBits);

    /// <summary><c>(int)(value * 65536F)</c>, computed in single precision and saturated.</summary>
    public static Fixed FromFloat(float value) => new((int)(value * FloatScale));

    /// <summary>The value in single precision (converted through double, so it is exact before rounding to float).</summary>
    public float ToFloat() => (float)(Raw / DoubleScale);

    /// <summary>The value in double precision (exact: every raw value divided by 2^16 is representable).</summary>
    public double ToDouble() => Raw / DoubleScale;

    /// <summary>The whole part, rounded down (towards negative infinity).</summary>
    public int ToInt() => Raw >> FractionBits;

    /// <summary>The absolute value; <see cref="MinValue"/> stays <see cref="MinValue"/> (it has no positive counterpart).</summary>
    public Fixed Abs() => new(WrappingMath.Abs(Raw));

    /// <summary>The square root (computed on the 64-bit value; see <see cref="Fixed64.Sqrt"/>).</summary>
    public Fixed Sqrt() => (Fixed)new Fixed64(Raw).Sqrt();

    /// <summary>With the low 8 bits cleared (to 1/256), as the coarse comparisons use.</summary>
    public Fixed Truncate8() => new(Raw & unchecked((int)0xffffff00));

    public static implicit operator Fixed64(Fixed value) => new(value.Raw);

    public static Fixed operator +(Fixed left, Fixed right) => new(left.Raw + right.Raw);

    public static Fixed operator -(Fixed left, Fixed right) => new(left.Raw - right.Raw);

    public static Fixed operator -(Fixed value) => new(-value.Raw);

    public static Fixed operator *(Fixed left, Fixed right) => new((int)(((long)left.Raw * right.Raw) >> FractionBits));

    /// <summary>Scales by a whole number (the raw value times <paramref name="factor"/>, wrapping).</summary>
    public static Fixed operator *(Fixed value, int factor) => new(value.Raw * factor);

    /// <summary>Scales by a whole number (the raw value times <paramref name="factor"/>, wrapping).</summary>
    public static Fixed operator *(int factor, Fixed value) => new(value.Raw * factor);

    /// <summary>Divides in 64 bits, saturated to the 32-bit range (dividing by zero gives <see cref="MaxValue"/>).</summary>
    public static Fixed operator /(Fixed dividend, Fixed divisor) => Saturate(new Fixed64(dividend.Raw) / new Fixed64(divisor.Raw));

    /// <summary>Divides the raw value by a whole number, truncating (and wrapping on <c>MinValue / -1</c>).</summary>
    public static Fixed operator /(Fixed dividend, int divisor) => new(WrappingMath.Divide(dividend.Raw, divisor));

    public static bool operator ==(Fixed left, Fixed right) => left.Raw == right.Raw;

    public static bool operator !=(Fixed left, Fixed right) => left.Raw != right.Raw;

    public static bool operator <(Fixed left, Fixed right) => left.Raw < right.Raw;

    public static bool operator >(Fixed left, Fixed right) => left.Raw > right.Raw;

    public static bool operator <=(Fixed left, Fixed right) => left.Raw <= right.Raw;

    public static bool operator >=(Fixed left, Fixed right) => left.Raw >= right.Raw;

    /// <summary>Truncates a 64-bit value to 32 bits (keeps the low 32 bits of the raw value).</summary>
    public static explicit operator Fixed(Fixed64 value) => new((int)value.Raw);

    // Temporary, while the physics moves onto Fixed: only Fixed arguments are accepted, so every call site is
    // checked by the compiler before it becomes an operator.
    public static Fixed Multiply(Fixed left, Fixed right) => left * right;

    public static Fixed Divide(Fixed dividend, Fixed divisor) => dividend / divisor;

    public static Fixed Min(Fixed left, Fixed right) => left.Raw <= right.Raw ? left : right;

    public static Fixed Max(Fixed left, Fixed right) => left.Raw >= right.Raw ? left : right;

    private static Fixed Saturate(Fixed64 value) =>
        new(value.Raw > int.MaxValue ? int.MaxValue : value.Raw < int.MinValue ? int.MinValue : (int)value.Raw);

    public bool Equals(Fixed other) => Raw == other.Raw;

    public override bool Equals(object? obj) => obj is Fixed other && Raw == other.Raw;

    public override int GetHashCode() => Raw;

    public int CompareTo(Fixed other) => Raw.CompareTo(other.Raw);

    /// <summary>The raw value, as when these were plain ints (the diagnostics print them so).</summary>
    public override string ToString() => Raw.ToString(CultureInfo.InvariantCulture);

    /// <summary>The raw value in <paramref name="format"/> (so <c>{value:x8}</c> prints the raw hex, as it did).</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => Raw.ToString(format, formatProvider);
}
