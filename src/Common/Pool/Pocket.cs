using YPool.Common.Numerics;
namespace YPool.Common.Pool;

/// <summary>Port of <c>common.po.Slot</c>: a pocket (centre in 16.16, radius <see cref="Radius"/>).</summary>
public sealed class Pocket : YIPoint
{
    /// <summary>The pull strength (6/65536).</summary>
    public static readonly Fixed Pull = Fixed.FromRaw(6);

    /// <summary>The extra capture margin (2/65536).</summary>
    public static readonly Fixed Margin = Fixed.FromRaw(2);

    public Pocket(int index, int[] row)
    {
        X = Fixed.FromInt(row[0]);
        Y = Fixed.FromInt(row[1]);
        Radius = Fixed.FromInt(row[2]);
        Index = index;
    }

    public int Index { get; }

    /// <summary>Java <c>c</c>.</summary>
    public Fixed Radius { get; }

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
    public bool Captures(Fixed x, Fixed y) => Distance(x, y) < Radius - Fixed.Epsilon;

    /// <summary>Java <c>Qy</c>.</summary>
    public bool Captures(YIPoint point) => Captures(point.X, point.Y);
}
