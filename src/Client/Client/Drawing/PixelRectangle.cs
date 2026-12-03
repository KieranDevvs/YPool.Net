using System;

namespace YPool.Client.Drawing;

public readonly record struct PixelRectangle(int X, int Y, int Width, int Height)
{
    public bool IsEmpty => Width <= 0 || Height <= 0;

    public PixelRectangle Intersect(PixelRectangle other)
    {
        var x1 = Math.Max(X, other.X);
        var y1 = Math.Max(Y, other.Y);
        var x2 = Math.Min(X + Width, other.X + other.Width);
        var y2 = Math.Min(Y + Height, other.Y + other.Height);

        return new PixelRectangle(x1, y1, Math.Max(0, x2 - x1), Math.Max(0, y2 - y1));
    }
}
