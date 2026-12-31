using System;
namespace YPool.Original.Numerics;

/// <summary>
/// Bit-exact 48-bit linear congruential generator (multiplier 0x5DEECE66D, addend 11), the original's standard
/// random number generator. Used wherever the original relied on seeded randomness, so a given seed produces the
/// same sequence as the original client and server. There is no Gaussian draw: the original computed it with
/// fdlibm's <c>log</c>, which .NET does not reproduce bit-for-bit, and nothing in the game uses it.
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

    /// <summary>A value in [0, <paramref name="bound"/>), including the rejection loop for non-powers of two.</summary>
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
