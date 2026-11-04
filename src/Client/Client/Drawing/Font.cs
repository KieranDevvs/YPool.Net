using System;
using System.Collections.Generic;
using SkiaSharp;

namespace YPool.Client.Drawing;

/// <summary>
/// <c>java.awt.Font</c> for the logical fonts the applet used. They map to the bundled Liberation fonts, which have
/// Arial's, Times New Roman's and Courier New's metrics (what Java used for them on Windows).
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

    public bool Equals(Font? other) => other is not null && other.Name == Name && other.Style == Style && other.Size == Size;

    public override bool Equals(object? obj) => Equals(obj as Font);

    public override int GetHashCode() => HashCode.Combine(Name, Style, Size);

    public override string ToString() => $"java.awt.Font[family={Name},style={(int)Style},size={Size}]";
}
