using System;

namespace YPool.Client.Awt;

/// <summary><c>java.awt.Rectangle</c> (only what the client needs).</summary>
public readonly record struct JRectangle(int X, int Y, int Width, int Height)
{
    public bool IsEmpty => Width <= 0 || Height <= 0;

    public JRectangle Intersect(JRectangle other)
    {
        int x1 = Math.Max(X, other.X), y1 = Math.Max(Y, other.Y);
        int x2 = Math.Min(X + Width, other.X + other.Width), y2 = Math.Min(Y + Height, other.Y + other.Height);

        return new JRectangle(x1, y1, Math.Max(0, x2 - x1), Math.Max(0, y2 - y1));
    }
}
