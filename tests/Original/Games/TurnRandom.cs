using YPool.Common.Protocol.Wire;
using YPool.Original.Pool;

namespace YPool.Original.Games;

/// <summary>
/// A hand-rolled copy of the 48-bit LCG (as in <c>Lcg48Random</c>) that the
/// game uses (seeded from the table timestamp) to pick who breaks first.
/// </summary>
[SnapshotState(Kind = 10)]
public sealed partial class TurnRandom : IWireSerializable
{
    private const long Multiplier = 0x5DEECE66DL;
    private const long Mask = 0xFFFFFFFFFFFFL;

    private long _seed;

    public TurnRandom(long seed) => SetSeed(seed);

    public void SetSeed(long seed) => _seed = (seed ^ Multiplier) & Mask;

    private int Next(int bits)
    {
        var next = (_seed * Multiplier + 11L) & Mask;
        _seed = next;

        return (int)((ulong)next >> (48 - bits));
    }

    public int NextInt() => Next(32);

    /// <summary>A value in [0, <paramref name="bound"/>): note this is a plain modulo, without the rejection loop of <c>Lcg48Random.NextInt(int)</c>.</summary>
    public int NextIndex(int bound) => (NextInt() & 0x7fffffff) % bound;

    public void Read(IWireReader input) => _seed = input.ReadInt64() & Mask;

    // The state is 48 random bits: nothing for a compact encoding to save.
    public void Write(IWireWriter output) => output.WriteInt64(_seed);
}
