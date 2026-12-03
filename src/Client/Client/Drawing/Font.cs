using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using SkiaSharp;

namespace YPool.Client.Drawing;

/// <summary>
/// A font: one of the logical fonts the applet used. They map to the bundled Liberation fonts, which have
/// Arial's, Times New Roman's and Courier New's metrics (what the original applet got for them on Windows).
/// </summary>
public sealed class Font : IEquatable<Font>
{
    /// <summary><c>Toolkit.getFontList()</c>.</summary>
    public static IReadOnlyList<string> FontList { get; } = ["Dialog", "SansSerif", "Serif", "Monospaced", "DialogInput"];

    public Font(string name, FontStyle style, int size)
    {
        Name = name;
        Style = style & (FontStyle.Bold | FontStyle.Italic);
        Size = size;
    }

    public string Name { get; }

    public FontStyle Style { get; }

    public int Size { get; }

    public bool IsBold => (Style & FontStyle.Bold) != 0;

    public bool IsItalic => (Style & FontStyle.Italic) != 0;

    /// <summary>The bundled typeface this font draws with.</summary>
    public SKTypeface Typeface => Fonts.Get(Name, Style);

    /// <summary>This font's metrics and glyphs in the <see cref="GlyphAtlas"/>, if it has this size.</summary>
    public GlyphAtlas.FaceSize? Atlas => (_atlas ??= new(GlyphAtlas.Find(Fonts.FileName(Name, Style), Size))).Value;

    private StrongBox<GlyphAtlas.FaceSize?>? _atlas;

    public bool Equals(Font? other) => other is not null && other.Name == Name && other.Style == Style && other.Size == Size;

    public override bool Equals(object? obj) => Equals(obj as Font);

    public override int GetHashCode() => HashCode.Combine(Name, Style, Size);

    public override string ToString() => $"Font(Name={Name}, Style={Style}, Size={Size})";
}
