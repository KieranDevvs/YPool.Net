using System;
using System.Collections.Concurrent;
using SkiaSharp;

namespace YPool.Client.Awt;

/// <summary>
/// <c>java.awt.FontMetrics</c> as an applet canvas returned it: Java's <c>FontDesignMetrics</c> rounding of the
/// font's ascent, descent and leading, and integer hinted advances with fractional metrics off. These match the
/// Java runtime exactly for the bundled fonts (see the font metrics tests).
/// </summary>
public sealed class JFontMetrics
{
    private static readonly ConcurrentDictionary<JFont, JFontMetrics> Cache = new();

    private readonly SKFont _font;
    private readonly short[] _latin = new short[0x250];
    private readonly ConcurrentDictionary<char, int> _other = new();

    private JFontMetrics(JFont font)
    {
        Font = font;
        _font = CreateSkiaFont(font.Typeface, font.Size);
        var metrics = _font.Metrics;
        float ascent = -metrics.Ascent, descent = metrics.Descent, leading = metrics.Leading;
        Ascent = (int)(0.95f + ascent);
        Descent = (int)(0.95f + descent);
        Leading = (int)(0.95f + descent + leading) - (int)(0.95f + descent);
        Array.Fill(_latin, (short)-1);
    }

    /// <summary>Metrics for <paramref name="font"/> (shared, thread-safe).</summary>
    public static JFontMetrics For(JFont font) => Cache.GetOrAdd(font, key => new JFontMetrics(key));

    /// <summary>A Skia font set up like Java's text rendering: hinted, integer advances, no subpixel positioning.</summary>
    internal static SKFont CreateSkiaFont(SKTypeface typeface, float size) => new(typeface, size)
    {
        Hinting = SKFontHinting.Full,
        Subpixel = false,
        LinearMetrics = false,
        Edging = SKFontEdging.Alias,
    };

    public JFont Font { get; }

    public int Ascent { get; }

    public int Descent { get; }

    public int Leading { get; }

    public int Height => Ascent + Descent + Leading;

    public int CharWidth(char character)
    {
        if (character < _latin.Length)
        {
            var width = _latin[character];

            if (width < 0)
            {
                _latin[character] = width = (short)Measure(character);
            }

            return width;
        }

        return _other.GetOrAdd(character, Measure);
    }

    private int Measure(char character)
    {
        lock (_font)
        {
            return MeasureCore(character);
        }
    }

    private int MeasureCore(char character)
    {
        if (character < 32)
        {
            character = ' '; // Java shows control characters as missing glyphs; they don't occur in practice.
        }

        var glyph = Font.Typeface.GetGlyph(character);

        if (glyph != 0)
        {
            return (int)MathF.Round(_font.GetGlyphWidths([glyph])[0]);
        }

        var fallback = Fonts.Fallback(Font.Typeface, character);

        if (fallback is null)
        {
            return (int)MathF.Round(_font.GetGlyphWidths([(ushort)0])[0]);
        }

        using var fallbackFont = CreateSkiaFont(fallback, Font.Size);

        return (int)MathF.Round(fallbackFont.GetGlyphWidths([fallback.GetGlyph(character)])[0]);
    }

    public int StringWidth(string text)
    {
        var width = 0;

        foreach (var character in text)
        {
            width += CharWidth(character);
        }

        return width;
    }

    public int CharactersWidth(char[] data, int offset, int length)
    {
        var width = 0;

        for (var i = offset; i < offset + length; i++)
        {
            width += CharWidth(data[i]);
        }

        return width;
    }
}
