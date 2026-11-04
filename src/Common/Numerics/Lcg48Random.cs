using System;
namespace YPool.Common.Numerics;

/// <summary>
/// Bit-exact port of <c>java.util.Random</c> (48-bit LCG). Used wherever the legacy code relied on
/// seeded Java randomness, so a given seed produces the same sequence as the Java client and server.
/// <c>nextGaussian</c> is intentionally omitted: Java computes it with fdlibm (<c>StrictMath.log</c>),
/// which .NET does not reproduce bit-for-bit, and nothing in the game uses it.
/// </summary>
public sealed class Lcg48Random
{
    private const long Multiplier = 0x5DEECE66DL;
    private const long Addend = 0xBL;
    private const long Mask = (1L << 48) - 1;
    private const double DoubleUnit = 1.0 / (1L << 53);
    private const float FloatUnit = 1.0f / (1 << 24);

    private long _seed;

    public Lcg48Random(long seed) => SetSeed(seed);

    public void SetSeed(long seed) => _seed = (seed ^ Multiplier) & Mask;

    private int Next(int bits)
    {
        _seed = (_seed * Multiplier + Addend) & Mask;
        return (int)((ulong)_seed >> (48 - bits));
    }

    public int NextInt() => Next(32);

    /// <summary>Java <c>nextInt(int bound)</c>, including its rejection loop for non-powers of two.</summary>
    public int NextInt(int bound)
    {
        if (bound <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bound), "bound must be positive");
        }

        var result = Next(31);
        var mask = bound - 1;

        if ((bound & mask) == 0)
        {
            return (int)((bound * (long)result) >> 31);
        }

        for (var candidate = result; candidate - (result = candidate % bound) + mask < 0; candidate = Next(31))
        {
        }

        return result;
    }

    public long NextLong() => ((long)Next(32) << 32) + Next(32);

    public bool NextBoolean() => Next(1) != 0;

    public float NextFloat() => Next(24) * FloatUnit;

    public double NextDouble() => (((long)Next(26) << 27) + Next(27)) * DoubleUnit;
}
