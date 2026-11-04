using YPool.Common.Pool;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Games;

/// <summary>
/// Port of <c>common.yutils._cls159</c>: a hand-rolled copy of the <c>java.util.Random</c> LCG that the
/// game uses (seeded from the table timestamp) to pick who breaks first.
/// </summary>
[SnapshotState(Kind = 10)]
public sealed partial class TurnRandom : IWireSerializable
{
    private const long Multiplier = 0x5DEECE66DL;
    private const long Mask = 0xFFFFFFFFFFFFL;

    private long _seed;

    public TurnRandom(long seed) => SetSeed(seed);

    /// <summary>Java: <c>hy(long)</c>.</summary>
    public void SetSeed(long seed) => _seed = (seed ^ Multiplier) & Mask;

    /// <summary>Java: <c>dy(int)</c>.</summary>
    private int Next(int bits)
    {
        var next = (_seed * Multiplier + 11L) & Mask;
        _seed = next;

        return (int)((ulong)next >> (48 - bits));
    }

    /// <summary>Java: <c>fy()</c>.</summary>
    public int NextInt() => Next(32);

    /// <summary>Java: <c>cy(int)</c> — note this is a plain modulo, not <c>Random.nextInt(bound)</c>.</summary>
    public int NextIndex(int bound) => (NextInt() & 0x7fffffff) % bound;

    public void Read(WireReader input) => _seed = input.ReadLong();

    public void Write(WireWriter output) => output.WriteLong(_seed);
}
