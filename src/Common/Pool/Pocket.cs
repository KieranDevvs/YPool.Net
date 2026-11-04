namespace YPool.Common.Pool;

/// <summary>Port of <c>common.po.Slot</c>: a pocket (centre in 16.16, radius <see cref="Radius"/>).</summary>
public sealed class Pocket : YIPoint
{
    /// <summary>Java <c>Slot.e</c>: pull strength (raw int, i.e. 6/65536).</summary>
    public const int Pull = 6;

    /// <summary>Java <c>Slot.f</c>: extra capture margin (raw int).</summary>
    public const int Margin = 2;

    public Pocket(int index, int[] row)
    {
        X = PoolMath.IntToFixed(row[0]);
        Y = PoolMath.IntToFixed(row[1]);
        Radius = PoolMath.IntToFixed(row[2]);
        Index = index;
    }

    public int Index { get; }

    /// <summary>Java <c>c</c>.</summary>
    public int Radius { get; }

    // Scratch for AddPullTo. Each table has its own geometry (and so its own pockets), and the physics of one
    // table runs on one thread at a time, so it is never shared. Pockets aren't part of the snapshot.
    private readonly YIVector _pull = new();

    /// <summary>
    /// Java <c>My</c> (the pull is only applied when <see cref="IsNear"/>): adds a small pull towards the pocket
    /// centre to <paramref name="velocity"/>. Uses a reused vector instead of a new one each sub-step; the vector is
    /// fully reset first (both cache flags dirty), so the result is the same as Java's fresh one.
    /// </summary>
    public void AddPullTo(YIVector velocity, YIPoint point)
    {
        _pull.SetFrom(point, this);
        _pull.Normalize();
        _pull.Multiply(Pull);
        velocity.Add(_pull);
    }

    /// <summary>Java <c>Ny</c>.</summary>
    public sbyte IndexByte => (sbyte)Index;

    /// <summary>Java <c>Oy</c>.</summary>
    public bool IsNear(YIPoint point) => Distance(point) <= Radius + Margin;

    /// <summary>Java <c>Py</c>.</summary>
    public bool Captures(int x, int y) => Distance(x, y) < Radius - 1;

    /// <summary>Java <c>Qy</c>.</summary>
    public bool Captures(YIPoint point) => Captures(point.X, point.Y);
}
