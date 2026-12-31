using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Xunit;
using YPool.Original.Games;
using YPool.Original.Numerics;
using YPool.Original.Pool;
using static YPool.Common.Tests.TestData;

namespace YPool.Common.Tests.Original;

/// <summary>The frozen copy's number types and trigonometry, against values recorded from the original runtime.</summary>
public class NumericsBaselineTests
{
    [Fact]
    public void TurnRandomMatchesBaseline()
    {
        foreach (var line in ReadLines(PathOf("java-compat", "golden.txt")).Where(entry => entry.StartsWith("turnrandom ", StringComparison.Ordinal)))
        {
            var parts = line.Split(' ');
            var random = new TurnRandom(Hex64(parts[1]));

            foreach (var token in parts.Skip(2))
            {
                var keyValue = token.Split(':');
                var expected = keyValue[0] == "n" ? Hex32(keyValue[1]) : int.Parse(keyValue[1], CultureInfo.InvariantCulture);
                var actual = keyValue[0] switch
                {
                    "n" => random.NextInt(),
                    "c2" => random.NextIndex(2),
                    "c7" => random.NextIndex(7),
                    _ => throw new InvalidDataException(token),
                };
                Assert.Equal(expected, actual);
            }
        }
    }

    [Fact]
    public void PoolMathMatchesBaseline()
    {
        var consts = Records().First(entry => entry.StartsWith("pm consts", StringComparison.Ordinal));
        var constants = consts.Split(' ');
        Assert.Equal(Hex32(constants[3]), Fixed.Pi.Raw);
        Assert.Equal(Hex32(constants[4]), PoolMath.PiOver180.Raw);
        Assert.Equal(Hex32(constants[5]), Fixed.HalfPi.Raw);

        var rows = 0;

        foreach (var line in Records().Where(entry => !entry.StartsWith("pm consts", StringComparison.Ordinal)))
        {
            var parts = line.Split(' ');
            var x = Hex32(parts[1]);
            var y = Hex32(parts[2]);
            var first = Fixed.FromRaw(x);
            var second = Fixed.FromRaw(y);
            var expectedValues = parts[4..];

            void Check(int column, string name, Func<long> actual, bool isLong = false)
            {
                if (expectedValues[column] == "-")
                {
                    return;
                }

                var expected = isLong ? Hex64(expectedValues[column]) : Hex32(expectedValues[column]);
                var got = actual();
                Assert.True(expected == got, $"{name}(x={x:x8}, y={y:x8}): expected {expected:x}, got {got:x}");
            }

            Check(0, "mul", () => (first * second).Raw);
            Check(1, "div", () => (first / second).Raw);
            Check(2, "sqrt", () => first.Sqrt().Raw);
            Check(3, "sin", () => PoolMath.Sin(first).Raw);
            Check(4, "cos", () => PoolMath.Cos(first).Raw);
            Check(5, "Ga", () => PoolMath.AngleToTableUnits(first).Raw);
            Check(6, "ua", () => PoolMath.TableUnitsToAngle(first).Raw);
            Check(7, "Aa", () => PoolMath.TanToAngle(first).Raw);
            Check(8, "arctan2", () => PoolMath.Arctan(first, second).Raw);
            Check(9, "arctan", () => PoolMath.Arctan(Fixed.FromRaw(x % 0x10001)).Raw);

            var longX = ((long)x << 7) ^ y;
            long longY = y;
            Fixed64 wideFirst = new(longX);
            Fixed64 wideSecond = new(longY);
            Check(10, "m2mul", () => (wideFirst * wideSecond).Raw, isLong: true);
            Check(11, "m2div", () => (wideFirst / wideSecond).Raw, isLong: true);
            Check(12, "m2sqrt", () => wideFirst.Sqrt().Raw, isLong: true);

            rows++;
        }

        Assert.Equal(4000, rows);
    }

    private static string[] Records() =>
        ReadLines(PathOf("java-compat", "golden.txt")).Where(line => line.StartsWith("pm ", StringComparison.Ordinal)).ToArray();
}
