using System.Collections.Concurrent;
using System.IO;
using SkiaSharp;

namespace YPool.Client.Drawing;

/// <summary>The bundled fonts (embedded resources).</summary>
public static class Fonts
{
    private static readonly string[] StyleNames = ["Regular", "Bold", "Italic", "BoldItalic"];
    private static readonly ConcurrentDictionary<(string, int), SKTypeface> Cache = new();

    /// <summary>Liberation family for a logical (or physical) font name as the applet gave it.</summary>
    public static string FileFamily(string name) => name.ToLowerInvariant() switch
    {
        "serif" or "timesroman" or "times new roman" => "LiberationSerif",
        "monospaced" or "courier" or "courier new" or "dialoginput" => "LiberationMono",
        _ => "LiberationSans",
    };

    /// <summary>The bundled font file (without its extension) for a font name and style.</summary>
    public static string FileName(string name, FontStyle style) => $"{FileFamily(name)}-{StyleNames[(int)style & 3]}";

    /// <summary>A bundled font's file.</summary>
    public static byte[] FileOf(string name, FontStyle style)
    {
        using var stream = typeof(Fonts).Assembly.GetManifestResourceStream($"YPool.Client.Assets.Fonts.{FileName(name, style)}.ttf")!;
        var file = new byte[stream.Length];
        stream.ReadExactly(file);

        return file;
    }

    public static SKTypeface Get(string name, FontStyle style) => Cache.GetOrAdd((FileFamily(name), (int)style & 3), key =>
    {
        var resource = $"YPool.Client.Assets.Fonts.{key.Item1}-{StyleNames[key.Item2]}.ttf";
        using var stream = typeof(Fonts).Assembly.GetManifestResourceStream(resource);

        if (stream is null)
        {
            throw new FileNotFoundException($"missing embedded font {resource}");
        }

        return SKTypeface.FromStream(stream) ?? throw new InvalidDataException($"bad font {resource}");
    });

    /// <summary>A typeface with a glyph for <paramref name="character"/> when the bundled one has none (system fonts).</summary>
    internal static SKTypeface? Fallback(SKTypeface primary, char character) =>
        SKFontManager.Default.MatchCharacter(primary.FamilyName, primary.FontStyle, null, character);
}
