using System.Collections.Generic;
using Xunit;
using YPool.Client.Drawing;

namespace YPool.Client.Tests;

/// <summary>
/// The hand fixes to the glyphs Liberation's hinting rounds badly (tools/YPool.FontAtlas/Fixes): the client
/// draws them, the original's glyphs stay available for comparing with its pixels, and numbers read cleanly.
/// </summary>
public class GlyphFixTests
{
    /// <summary>The fonts the client draws numbers in whose digits are wide enough to keep apart (not Dialog 8's).</summary>
    public static readonly TheoryData<string, FontStyle, int> FontsWithSeparateDigits = new()
    {
        { "Dialog", FontStyle.Plain, 10 },
        { "Dialog", FontStyle.Plain, 12 },
        { "Dialog", FontStyle.Plain, 13 },
        { "Dialog", FontStyle.Italic, 13 },
        { "Dialog", FontStyle.Bold, 12 },
        { "Dialog", FontStyle.Bold, 14 },
        { "Serif", FontStyle.Plain, 13 },
        { "Monospaced", FontStyle.Plain, 12 },
    };

    /// <summary>No two digits touch, so numbers like 1800 don't run together (FreeType's 0 bulged into its neighbours).</summary>
    [Theory]
    [MemberData(nameof(FontsWithSeparateDigits))]
    public void DigitsDontTouch(string name, FontStyle style, int size)
    {
        var atlas = new Font(name, style, size).Atlas!;

        for (var first = '0'; first <= '9'; first++)
        {
            var left = Pixels(atlas.GlyphOf(first)!, 0);
            var advance = atlas.Advance(first);

            for (var second = '0'; second <= '9'; second++)
            {
                foreach (var (x, y) in Pixels(atlas.GlyphOf(second)!, advance))
                {
                    for (var deltaX = -1; deltaX <= 1; deltaX++)
                    {
                        for (var deltaY = -1; deltaY <= 1; deltaY++)
                        {
                            Assert.False(left.Contains((x + deltaX, y + deltaY)), $"{name} {style} {size}: \"{first}{second}\" touch");
                        }
                    }
                }
            }
        }
    }

    /// <summary>FreeType's own 0 is what made them touch: the fix is what keeps them apart.</summary>
    [Fact]
    public void TheOriginalZerosTouch()
    {
        var atlas = new Font("Dialog", FontStyle.Plain, 12).Atlas!;
        var original = atlas.GlyphOf('0', original: true)!;
        var advance = atlas.Advance('0');
        var left = Pixels(original, 0);
        var right = Pixels(original, advance);
        Assert.Contains('0', atlas.Fixed);
        Assert.Contains(right, pixel => left.Contains((pixel.X - 1, pixel.Y)));
    }

    /// <summary>Text draws with the fixes, and with the original's glyphs when the settings ask for them.</summary>
    [Fact]
    public void TextDrawsTheFixesUnlessTheOriginalGlyphsAreWanted()
    {
        static void Draw(Graphics graphics)
        {
            graphics.SetFont(new Font("Dialog", FontStyle.Plain, 12));
            graphics.SetColor(RgbColor.Black);
            graphics.DrawString("1800", 2, 14);
        }

        using var fixedText = Rendering.Render(40, 20, Draw, RenderSettings.Exact);
        using var originalText = Rendering.Render(40, 20, Draw, RenderSettings.Original);
        Assert.NotEqual(Ink(originalText), Ink(fixedText));

        // The 0s start at 2 + 7 + 7 and 2 + 7 + 7 + 7: the fixed ones leave a clear column between them.
        var between = 2 + 7 + 7 + 6;
        Assert.Contains(between, Columns(originalText));
        Assert.DoesNotContain(between, Columns(fixedText));
    }

    private static HashSet<(int X, int Y)> Pixels(GlyphAtlas.Glyph glyph, int pen)
    {
        var pixels = new HashSet<(int, int)>();

        for (var y = 0; y < glyph.Rows; y++)
        {
            for (var x = 0; x < glyph.Width; x++)
            {
                if (glyph.IsSet(x, y))
                {
                    pixels.Add((pen + glyph.Left + x, y - glyph.Top));
                }
            }
        }

        return pixels;
    }

    private static string Ink(SkiaSharp.SKBitmap bitmap)
    {
        var ink = new System.Text.StringBuilder();

        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                ink.Append(bitmap.GetPixel(x, y).Red < 128 ? '#' : '.');
            }

            ink.Append('\n');
        }

        return ink.ToString();
    }

    /// <summary>The columns with ink.</summary>
    private static HashSet<int> Columns(SkiaSharp.SKBitmap bitmap)
    {
        var columns = new HashSet<int>();

        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).Red < 128)
                {
                    columns.Add(x);
                }
            }
        }

        return columns;
    }
}
