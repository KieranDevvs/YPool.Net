using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using YPool.Common.Numerics;

namespace YPool.Common.Tests;

/// <summary>
/// <see cref="Fixed"/> and <see cref="Fixed64"/> against the formulas the physics used when its numbers were raw
/// ints. The reference formulas are copied here, frozen, so these keep checking the types after the physics has
/// moved onto them. Edge values and many random ones; any difference in any bit fails.
/// </summary>
public sealed class FixedTests
{
    // ---- the reference: the raw-int formulas, as they were ----

    private static long ReferenceAbs(long value) => value < 0 ? -value : value;

    private static long ReferenceDivideLong(long dividend, long divisor) => divisor == -1 ? -dividend : dividend / divisor;

    private static long ReferenceDivide64(long dividend, long divisor)
    {
        if (divisor == 0L)
        {
            return long.MaxValue;
        }

        var sign = (dividend >= 0L || divisor <= 0L) && (dividend <= 0L || divisor >= 0L) ? 1 : -1;

        return ReferenceAbs(ReferenceDivideLong(dividend << 16, divisor)) * sign;
    }

    private static long ReferenceMultiply64(long left, long right) => (left * right) >> 16;

    private static long ReferenceSqrt64(long value)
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

    private static int ReferenceDivide(int dividend, int divisor)
    {
        var result = ReferenceDivide64(dividend, divisor);

        return result > int.MaxValue ? int.MaxValue : result < int.MinValue ? int.MinValue : (int)result;
    }

    private static int ReferenceMultiply(int left, int right) => (int)(((long)left * right) >> 16);

    // ---- values ----

    private static readonly int[] EdgeInts =
    [
        0, 1, -1, 2, -2, 0x7fff, 0x8000, 0xffff, 0x10000, -0x10000, 0x10001, 0x3243f, 0x19220, 0x640000,
        int.MaxValue, int.MinValue, int.MaxValue - 1, int.MinValue + 1, 0x7fffffff >> 8, -(0x7fffffff >> 8),
        1 << 20, -(1 << 20), 1 << 30, -(1 << 30), 46340, -46340, 46341 << 8, 1000, -1000,
    ];

    private static IEnumerable<int> Ints(int seed, int count)
    {
        var random = new Random(seed);

        foreach (var value in EdgeInts)
        {
            yield return value;
        }

        for (var i = 0; i < count; i++)
        {
            // A mix of magnitudes: physics values are mostly small, but the edges matter too.
            yield return (i % 4) switch
            {
                0 => random.Next(int.MinValue, int.MaxValue),
                1 => random.Next(-0x100000, 0x100000),
                2 => random.Next(-0x10000000, 0x10000000),
                _ => random.Next(-300, 300),
            };
        }
    }

    private static IEnumerable<(int Left, int Right)> Pairs(int seed, int count)
    {
        var right = Ints(seed + 1, count).ToArray();

        foreach (var (left, index) in Ints(seed, count).Select((value, index) => (value, index)))
        {
            yield return (left, right[index]);
        }

        foreach (var left in EdgeInts)
        {
            foreach (var edge in EdgeInts)
            {
                yield return (left, edge);
            }
        }
    }

    // ---- Fixed ----

    [Fact]
    public void ArithmeticMatchesTheRawFormulas()
    {
        foreach (var (left, right) in Pairs(1, 400_000))
        {
            var first = Fixed.FromRaw(left);
            var second = Fixed.FromRaw(right);

            Assert.Equal(unchecked(left + right), (first + second).Raw);
            Assert.Equal(unchecked(left - right), (first - second).Raw);
            Assert.Equal(ReferenceMultiply(left, right), (first * second).Raw);
            Assert.Equal(ReferenceDivide(left, right), (first / second).Raw);
            Assert.Equal(unchecked(left * right), (first * right).Raw);
            Assert.Equal(unchecked(right * left), (right * first).Raw);
            Assert.Equal(left.CompareTo(right), first.CompareTo(second));
            Assert.Equal(left < right, first < second);
            Assert.Equal(left <= right, first <= second);
            Assert.Equal(left == right, first == second);
            Assert.Equal(Math.Min(left, right), Fixed.Min(first, second).Raw);
            Assert.Equal(Math.Max(left, right), Fixed.Max(first, second).Raw);

            if (right != 0)
            {
                Assert.Equal(right == -1 ? unchecked(-left) : left / right, (first / right).Raw);
            }
        }
    }

    [Fact]
    public void UnaryOperationsMatchTheRawFormulas()
    {
        foreach (var raw in Ints(2, 400_000))
        {
            var value = Fixed.FromRaw(raw);

            Assert.Equal(unchecked(-raw), (-value).Raw);
            Assert.Equal(raw < 0 ? unchecked(-raw) : raw, value.Abs().Raw);
            Assert.Equal((int)ReferenceSqrt64(raw), value.Sqrt().Raw);
            Assert.Equal(raw & unchecked((int)0xffffff00), value.Truncate8().Raw);
            Assert.Equal(raw >> 16, value.ToInt());
            Assert.Equal(BitConverter.SingleToInt32Bits((float)(raw / 65536D)), BitConverter.SingleToInt32Bits(value.ToFloat()));
            Assert.Equal((long)raw, ((Fixed64)value).Raw);
            Assert.Equal(raw.ToString(System.Globalization.CultureInfo.InvariantCulture), value.ToString());
        }
    }

    [Fact]
    public void WholeNumbersAndFloatsConvertAsBefore()
    {
        var random = new Random(3);

        foreach (var whole in Ints(4, 200_000))
        {
            Assert.Equal(unchecked(whole << 16), Fixed.FromInt(whole).Raw);
        }

        float[] edges =
        [
            0f, -0f, 1f, -1f, 0.5f, 1.5f, 32767.99f, 32768f, -32768f, 1e10f, -1e10f, float.Epsilon, float.MaxValue,
            float.MinValue, float.PositiveInfinity, float.NegativeInfinity, float.NaN, 1f / 65536f, 0.1f, 3.14159f,
        ];

        foreach (var value in edges.Concat(Enumerable.Range(0, 200_000).Select(index => (float)((random.NextDouble() - 0.5) * (index % 2 == 0 ? 700 : 1e6)))))
        {
            Assert.Equal((int)(value * 65536F), Fixed.FromFloat(value).Raw);
        }
    }

    [Fact]
    public void TheConstantsAreTheOldOnes()
    {
        Assert.Equal(0x10000, Fixed.One.Raw);
        Assert.Equal(0x20000, Fixed.Two.Raw);
        Assert.Equal(0x40000, Fixed.Four.Raw);
        Assert.Equal(0x50000, Fixed.Five.Raw);
        Assert.Equal(0x640000, Fixed.Hundred.Raw);
        Assert.Equal(0x3243f, Fixed.Pi.Raw);
        Assert.Equal(0x19220, Fixed.HalfPi.Raw);
        Assert.Equal(1, Fixed.Epsilon.Raw);
        Assert.Equal(0, Fixed.Zero.Raw);
        Assert.Equal(int.MaxValue, Fixed.MaxValue.Raw);
        Assert.Equal(int.MinValue, Fixed.MinValue.Raw);
    }

    // ---- Fixed64 ----

    private static IEnumerable<long> Longs(int seed, int count)
    {
        var random = new Random(seed);
        long[] edges = [0, 1, -1, 0x10000, -0x10000, long.MaxValue, long.MinValue, int.MaxValue, int.MinValue, 1L << 42, -(1L << 42), (1L << 47) - 1, 1L << 47];

        foreach (var value in edges)
        {
            yield return value;
        }

        foreach (var value in EdgeInts)
        {
            yield return value;
        }

        for (var i = 0; i < count; i++)
        {
            yield return (i % 3) switch
            {
                0 => random.NextInt64(),
                1 => random.NextInt64(-(1L << 44), 1L << 44),
                _ => random.Next(int.MinValue, int.MaxValue),
            };
        }
    }

    [Fact]
    public void WideArithmeticMatchesTheRawFormulas()
    {
        var right = Longs(6, 300_000).ToArray();
        var index = 0;

        foreach (var left in Longs(5, 300_000))
        {
            var other = right[index++ % right.Length];
            Fixed64 first = new(left);
            Fixed64 second = new(other);

            Assert.Equal(unchecked(left + other), (first + second).Raw);
            Assert.Equal(unchecked(left - other), (first - second).Raw);
            Assert.Equal(unchecked(-left), (-first).Raw);
            Assert.Equal(ReferenceMultiply64(left, other), (first * second).Raw);
            Assert.Equal(ReferenceDivide64(left, other), (first / second).Raw);
            Assert.Equal(ReferenceDivide64(left, 0), (first / Fixed64.Zero).Raw);
            Assert.Equal(left.CompareTo(other), first.CompareTo(second));
            Assert.Equal(unchecked((int)left), ((Fixed)first).Raw);

            if (left >= 0)
            {
                Assert.Equal(ReferenceSqrt64(left), first.Sqrt().Raw);
            }
        }
    }

    [Fact]
    public void TheSquareRootOfEveryPerfectSquareAndItsNeighbours()
    {
        // The bit-by-bit root saturates at 0x1FFFFF; check around every square up to past that.
        for (long root = 0; root <= 0x200001; root++)
        {
            foreach (var value in new[] { root * root - 1, root * root, root * root + 1 })
            {
                if (value >= 0)
                {
                    Assert.Equal(ReferenceSqrt64(value), new Fixed64(value).Sqrt().Raw);
                }
            }
        }
    }

    [Fact]
    public void TheSquareRootMatchesTheBitByBitOneEverywhere()
    {
        var random = new Random(0x5A1);
        var values = new List<long> { long.MinValue, long.MinValue + 1, -1, 0, 1, 2, 3, long.MaxValue, long.MaxValue - 1 };
        const long cap = 0x1FFFFFL * 0x1FFFFFL;

        for (var offset = -5000L; offset <= 5000; offset++)
        {
            values.Add(cap + offset);
        }

        for (var i = 0; i < 1_000_000; i++)
        {
            // Every magnitude: a random 64-bit value shifted down by a random amount, either sign.
            var value = random.NextInt64(long.MinValue, long.MaxValue) >> random.Next(64);
            values.Add(value);
        }

        foreach (var value in values)
        {
            var expected = value < 0 ? 0L : ReferenceSqrt64(value);
            Assert.Equal(expected, new Fixed64(value).Sqrt().Raw);
        }
    }
}
