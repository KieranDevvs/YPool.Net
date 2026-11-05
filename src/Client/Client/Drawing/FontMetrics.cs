using System;
using System.Collections.Concurrent;
using SkiaSharp;

namespace YPool.Client.Drawing;

/// <summary>
/// A font's metrics as the original applet's canvas returned them: its rounding of the font's design ascent,
/// descent and leading, and integer hinted advances with fractional metrics off. They come from the
/// <see cref="GlyphAtlas"/> (FreeType's, as the original's), so they are the same on every platform and match the
/// original exactly (see the font metrics tests); a size the atlas hasn't, and characters the bundled font hasn't,
/// are measured with Skia.
/// </summary>
public sealed class FontMetrics
{
    private static readonly ConcurrentDictionary<Font, FontMetrics> Cache = new();

    private readonly SKFont _font;
    private readonly short[] _latin = new short[0x250];
    private readonly ConcurrentDictionary<char, int> _other = new();
    private readonly GlyphAtlas.FaceSize? _atlas;

    private FontMetrics(Font font)
    {
        Font = font;
        _font = CreateSkiaFont(font.Typeface, font.Size);
        Array.Fill(_latin, (short)-1);
        _atlas = font.Atlas;

        if (_atlas is not null)
        {
            Ascent = _atlas.Ascent;
            Descent = _atlas.Descent;
            Leading = _atlas.Leading;

            return;
        }

        var metrics = _font.Metrics;
        var ascent = -metrics.Ascent;
        var descent = metrics.Descent;
        var leading = metrics.Leading;
        Ascent = (int)(0.95f + ascent);
        Descent = (int)(0.95f + descent);
        Leading = (int)(0.95f + descent + leading) - (int)(0.95f + descent);
    }

    /// <summary>Metrics for <paramref name="font"/> (shared, thread-safe).</summary>
    public static FontMetrics For(Font font) => Cache.GetOrAdd(font, key => new FontMetrics(key));

    /// <summary>A Skia font set up like the original's text rendering: hinted, integer advances, no subpixel positioning.</summary>
    internal static SKFont CreateSkiaFont(SKTypeface typeface, float size) => new(typeface, size)
    {
        Hinting = SKFontHinting.Full,
        Subpixel = false,
        LinearMetrics = false,
        Edging = SKFontEdging.Alias,
    };

    public Font Font { get; }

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
            character = ' '; // The original shows control characters as missing glyphs; they don't occur in practice.
        }

        if (_atlas?.Advance(character) is >= 0 and var advance)
        {
            return advance;
        }

        var glyph = Font.Typeface.GetGlyph(character);

        if (glyph != 0)
        {
            return (int)MathF.Round(_font.GetGlyphWidths([glyph])[0]);
        }

        var fallback = Fonts.Fallback(Font.Typeface, character);

        if (fallback is null)
        {
            return _atlas?.MissingAdvance ?? (int)MathF.Round(_font.GetGlyphWidths([(ushort)0])[0]);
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
