using System;
using YPool.Original.Numerics;

namespace YPool.Original.Pool;

/// <summary>A rectangle in fixed point (table areas the physics tests ball centres against).</summary>
[SnapshotState(Kind = 11)]
public sealed partial class FixedRectangle
{
    public Fixed Left;
    public Fixed Top;
    public Fixed Width;
    public Fixed Height;

    public FixedRectangle(Fixed left, Fixed top, Fixed width, Fixed height)
    {
        Left = left;
        Top = top;
        Width = width;
        Height = height;
    }

    /// <summary>The rectangle of whole pixels <paramref name="left"/>, <paramref name="top"/>, <paramref name="width"/> by <paramref name="height"/>.</summary>
    public static FixedRectangle FromPixels(int left, int top, int width, int height) =>
        new(Fixed.FromInt(left), Fixed.FromInt(top), Fixed.FromInt(width), Fixed.FromInt(height));

    /// <summary>Whether the point is inside (the right and bottom edges are outside). The differences wrap.</summary>
    public bool ContainsPoint(Fixed x, Fixed y) => x >= Left && x - Left < Width && y >= Top && y - Top < Height;

    public override bool Equals(object? obj) =>
        obj is FixedRectangle other && Left == other.Left && Top == other.Top && Width == other.Width && Height == other.Height;

    public override int GetHashCode() => HashCode.Combine(Left, Top, Width, Height);

    public override string ToString() => $"({Left},{Top} {Width} {Height}";
}
