using System;
namespace YPool.Common.Pool;

/// <summary>Port of <c>common.po.YRectangle</c> (integer rectangle; used both in pixels and in 16.16).</summary>
[SnapshotState(Kind = 3)]
public sealed partial class YRectangle
{
    public int Left;
    public int Top;
    public int Width;
    public int Height;

    public YRectangle() : this(0, 0, 0, 0)
    {
    }

    public YRectangle(int left, int top, int width, int height)
    {
        Left = left;
        Top = top;
        Width = width;
        Height = height;
    }

    public YRectangle(YRectangle source) : this(source.Left, source.Top, source.Width, source.Height)
    {
    }

    public bool ContainsPoint(int x, int y) => x >= Left && x - Left < Width && y >= Top && y - Top < Height;

    public override bool Equals(object? obj) =>
        obj is YRectangle other && Left == other.Left && Top == other.Top && Width == other.Width && Height == other.Height;

    public override int GetHashCode() => HashCode.Combine(Left, Top, Width, Height);

    public override string ToString() => $"({Left},{Top} {Width} {Height}";
}
