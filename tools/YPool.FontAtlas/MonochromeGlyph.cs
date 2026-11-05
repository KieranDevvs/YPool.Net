using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace YPool.FontAtlas;

/// <summary>A monochrome glyph: rows of whole bytes (high bit first), placed from the pen (left) and above the baseline (top).</summary>
internal sealed record MonochromeGlyph(int Width, int Rows, int Left, int Top, byte[] Bits)
{
    private int Stride => (Width + 7) / 8;

    public bool IsSet(int x, int y) => (Bits[y * Stride + x / 8] & (0x80 >> (x % 8))) != 0;

    /// <summary>The inked pixels, from the pen (x right) and the baseline (y up).</summary>
    public HashSet<(int X, int Y)> Pixels()
    {
        var pixels = new HashSet<(int, int)>();

        for (var y = 0; y < Rows; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                if (IsSet(x, y))
                {
                    pixels.Add((Left + x, Top - y));
                }
            }
        }

        return pixels;
    }

    public bool SamePixels(MonochromeGlyph other) => Pixels().SetEquals(other.Pixels());

    /// <summary>The glyph of <paramref name="pixels"/> (from the pen and the baseline), trimmed to its ink.</summary>
    public static MonochromeGlyph Of(IReadOnlyCollection<(int X, int Y)> pixels)
    {
        if (pixels.Count == 0)
        {
            return new MonochromeGlyph(0, 0, 0, 0, []);
        }

        var left = pixels.Min(pixel => pixel.X);
        var right = pixels.Max(pixel => pixel.X);
        var top = pixels.Max(pixel => pixel.Y);
        var bottom = pixels.Min(pixel => pixel.Y);
        var width = right - left + 1;
        var rows = top - bottom + 1;
        var stride = (width + 7) / 8;
        var bits = new byte[stride * rows];

        foreach (var (x, y) in pixels)
        {
            var column = x - left;
            bits[(top - y) * stride + column / 8] |= (byte)(0x80 >> (column % 8));
        }

        return new MonochromeGlyph(width, rows, left, top, bits);
    }

    public void Write(BinaryWriter writer)
    {
        writer.Write(Program.Byte(Width));
        writer.Write(Program.Byte(Rows));
        writer.Write(Program.SignedByte(Left));
        writer.Write(Program.SignedByte(Top));
        writer.Write(Bits);
    }
}
