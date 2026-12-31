using YPool.Original.Numerics;
namespace YPool.Original.Pool;

/// <summary>A pocket (centre in 16.16, radius <see cref="Radius"/>).</summary>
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

    public Fixed Radius { get; }

    // Scratch for AddPullTo. Each table has its own geometry (and so its own pockets), and the physics of one
    // table runs on one thread at a time, so it is never shared. Pockets aren't part of the snapshot.
    private readonly YIVector _pull = new();

    /// <summary>
    /// Adds a small pull towards the pocket
    /// centre to <paramref name="velocity"/>. Uses a reused vector instead of a new one each sub-step; the vector is
    /// fully reset first (both cache flags dirty), so the result is the same as the original's fresh one.
    /// </summary>
    public void AddPullTo(YIVector velocity, YIPoint point)
    {
        _pull.SetFrom(point, this);
        _pull.Normalize();
        _pull.Multiply(Pull);
        velocity.Add(_pull);
    }

    public sbyte IndexByte => (sbyte)Index;

    public bool IsNear(YIPoint point) => Distance(point) <= Radius + Margin;

    public bool Captures(Fixed x, Fixed y) => Distance(x, y) < Radius - Fixed.Epsilon;

    public bool Captures(YIPoint point) => Captures(point.X, point.Y);
}
