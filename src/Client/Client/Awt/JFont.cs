using System;
using System.Collections.Generic;
using SkiaSharp;

namespace YPool.Client.Awt;

/// <summary>
/// <c>java.awt.Font</c> for the logical fonts the applet used. They map to the bundled Liberation fonts, which have
/// Arial's, Times New Roman's and Courier New's metrics (what Java used for them on Windows).
/// </summary>
public sealed class JFont : IEquatable<JFont>
{
    public const int Plain = 0;
    public const int Bold = 1;
    public const int Italic = 2;

    /// <summary><c>Toolkit.getFontList()</c>.</summary>
    public static IReadOnlyList<string> FontList { get; } = ["Dialog", "SansSerif", "Serif", "Monospaced", "DialogInput"];

    public JFont(string name, int style, int size)
    {
        Name = name;
        Style = style & 3;
        Size = size;
    }

    public string Name { get; }

    public int Style { get; }

    public int Size { get; }

    public bool IsBold => (Style & Bold) != 0;

    public bool IsItalic => (Style & Italic) != 0;

    /// <summary>The bundled typeface this font draws with.</summary>
    public SKTypeface Typeface => Fonts.Get(Name, Style);

    public bool Equals(JFont? other) => other is not null && other.Name == Name && other.Style == Style && other.Size == Size;

    public override bool Equals(object? obj) => Equals(obj as JFont);

    public override int GetHashCode() => HashCode.Combine(Name, Style, Size);

    public override string ToString() => $"java.awt.Font[family={Name},style={Style},size={Size}]";
}
