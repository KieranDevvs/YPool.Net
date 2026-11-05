using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace YPool.FontAtlas;

/// <summary>
/// A bitmap font in Adobe's Glyph Bitmap Distribution Format (BDF 2.1), which bitmap font editors (FontForge,
/// Bits'N'Picas, gbdfed) open and save: one face at one pixel size, its glyphs with their advances.
/// </summary>
internal sealed class BdfFont
{
    public BdfFont(string face, int size, int ascent, int descent, IReadOnlyList<string> comments, IReadOnlyList<BdfGlyph> glyphs)
    {
        Face = face;
        Size = size;
        Ascent = ascent;
        Descent = descent;
        Comments = comments;
        Glyphs = glyphs;
    }

    /// <summary>The bundled font file's name (LiberationSans-Regular).</summary>
    public string Face { get; }

    /// <summary>The pixel size.</summary>
    public int Size { get; }

    public int Ascent { get; }

    public int Descent { get; }

    public IReadOnlyList<string> Comments { get; }

    public IReadOnlyList<BdfGlyph> Glyphs { get; }

    /// <summary>
    /// Reads <paramref name="path"/>, named "face-size.bdf" (LiberationSans-Regular-12.bdf): its comments and its
    /// glyphs with Unicode encodings (characters beyond 16 bits, and unencoded glyphs, are left out).
    /// </summary>
    public static BdfFont Read(string path)
    {
        var (face, size) = FaceAndSize(path);
        var comments = new List<string>();
        var glyphs = new List<BdfGlyph>();
        var ascent = 0;
        var descent = 0;
        var lines = File.ReadAllLines(path);

        for (var index = 0; index < lines.Length; index++)
        {
            var (keyword, value) = Split(lines[index]);

            switch (keyword)
            {
                case "COMMENT":
                    comments.Add(value);
                    break;
                case "PIXEL_SIZE" when Number(value, path, index) != size:
                    throw new InvalidDataException($"{path} line {index + 1}: PIXEL_SIZE {value}, but the file is named for size {size}");
                case "FONT_ASCENT":
                    ascent = Number(value, path, index);
                    break;
                case "FONT_DESCENT":
                    descent = Number(value, path, index);
                    break;
                case "STARTCHAR":
                    var glyph = ReadGlyph(lines, ref index, path);

                    if (glyph is not null)
                    {
                        glyphs.Add(glyph);
                    }

                    break;
            }
        }

        return new BdfFont(face, size, ascent, descent, comments, glyphs);
    }

    /// <summary>The face and size a file's name ("face-size.bdf") is for.</summary>
    public static (string Face, int Size) FaceAndSize(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        var dash = name.LastIndexOf('-');

        if (dash <= 0 || !int.TryParse(name[(dash + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var size))
        {
            throw new InvalidDataException($"{path}: expected a name like LiberationSans-Regular-12.bdf (face-size)");
        }

        return (name[..dash], size);
    }

    /// <summary>Writes the font to <paramref name="path"/>, its glyphs in character order.</summary>
    public void Write(string path)
    {
        var text = new StringBuilder();
        // Not named Liberation: the licence reserves the name for the unmodified fonts.
        var family = $"YPool {Face.Split('-')[0].Replace("Liberation", "", StringComparison.Ordinal)}";
        var style = Face.Contains('-') ? Face[(Face.IndexOf('-') + 1)..] : "Regular";
        var weight = style.Contains("Bold") ? "Bold" : "Medium";
        var slant = style.Contains("Italic") ? "I" : "R";
        var spacing = Face.StartsWith("LiberationMono", StringComparison.Ordinal) ? "M" : "P";
        var inked = Glyphs.Where(glyph => glyph.Glyph.Width > 0).Select(glyph => glyph.Glyph).ToList();
        var left = inked.Count == 0 ? 0 : inked.Min(glyph => glyph.Left);
        var right = inked.Count == 0 ? 0 : inked.Max(glyph => glyph.Left + glyph.Width);
        var top = inked.Count == 0 ? 0 : inked.Max(glyph => glyph.Top);
        var bottom = inked.Count == 0 ? 0 : inked.Min(glyph => glyph.Top - glyph.Rows);

        text.Append("STARTFONT 2.1\n");

        foreach (var comment in Comments)
        {
            text.Append($"COMMENT {comment}\n");
        }

        text.Append($"FONT -YPool-{family.Replace(" ", "", StringComparison.Ordinal)}-{weight}-{slant}-Normal-{style}-{Size}-{Size * 10}-72-72-{spacing}-0-ISO10646-1\n");
        text.Append($"SIZE {Size} 72 72\n");
        text.Append($"FONTBOUNDINGBOX {right - left} {top - bottom} {left} {bottom}\n");
        text.Append("STARTPROPERTIES 12\n");
        text.Append($"FAMILY_NAME \"{family}\"\n");
        text.Append($"WEIGHT_NAME \"{weight}\"\n");
        text.Append($"SLANT \"{slant}\"\n");
        text.Append($"ADD_STYLE_NAME \"{style}\"\n");
        text.Append($"PIXEL_SIZE {Size}\n");
        text.Append($"POINT_SIZE {Size * 10}\n");
        text.Append("RESOLUTION_X 72\n");
        text.Append("RESOLUTION_Y 72\n");
        text.Append($"SPACING \"{spacing}\"\n");
        text.Append("CHARSET_REGISTRY \"ISO10646\"\n");
        text.Append($"FONT_ASCENT {Ascent}\n");
        text.Append($"FONT_DESCENT {Descent}\n");
        text.Append("ENDPROPERTIES\n");
        text.Append($"CHARS {Glyphs.Count}\n");

        foreach (var glyph in Glyphs.OrderBy(glyph => glyph.Character))
        {
            var bitmap = glyph.Glyph;
            var stride = (bitmap.Width + 7) / 8;
            text.Append($"STARTCHAR uni{(int)glyph.Character:X4}\n");
            text.Append($"ENCODING {(int)glyph.Character}\n");
            text.Append($"SWIDTH {(int)Math.Round(glyph.Advance * 1000.0 / Size)} 0\n");
            text.Append($"DWIDTH {glyph.Advance} 0\n");
            text.Append(bitmap.Width == 0 ? "BBX 0 0 0 0\n" : $"BBX {bitmap.Width} {bitmap.Rows} {bitmap.Left} {bitmap.Top - bitmap.Rows}\n");
            text.Append("BITMAP\n");

            for (var row = 0; row < bitmap.Rows; row++)
            {
                text.Append(Convert.ToHexString(bitmap.Bits, row * stride, stride)).Append('\n');
            }

            text.Append("ENDCHAR\n");
        }

        text.Append("ENDFONT\n");
        File.WriteAllText(path, text.ToString());
    }

    /// <summary>The glyph from STARTCHAR to ENDCHAR (leaving <paramref name="index"/> on ENDCHAR), or null if it has no 16-bit encoding.</summary>
    private static BdfGlyph? ReadGlyph(string[] lines, ref int index, string path)
    {
        var start = index + 1;
        var encoding = -1;
        int? advance = null;
        int[]? box = null;
        var pixels = new List<(int X, int Y)>();

        for (index++; index < lines.Length; index++)
        {
            var (keyword, value) = Split(lines[index]);

            switch (keyword)
            {
                case "ENCODING":
                    encoding = Number(value.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0], path, index);
                    break;
                case "DWIDTH":
                    advance = Number(value.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0], path, index);
                    break;
                case "BBX":
                    var line = index;
                    box = [.. value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(number => Number(number, path, line))];

                    if (box.Length != 4)
                    {
                        throw new InvalidDataException($"{path} line {index + 1}: BBX needs width, height, x and y offsets");
                    }

                    break;
                case "BITMAP":
                    if (advance is null || box is null)
                    {
                        throw new InvalidDataException($"{path} line {start}: a glyph needs DWIDTH and BBX before its BITMAP");
                    }

                    // BBX: width, height, and the box's offsets from the pen (x) and the baseline (y, to its bottom).
                    for (var row = 0; row < box[1]; row++)
                    {
                        index++;
                        var hex = index < lines.Length ? lines[index].Trim() : "";

                        if (hex.Length < (box[0] + 7) / 8 * 2 || !hex.All(Uri.IsHexDigit))
                        {
                            throw new InvalidDataException($"{path} line {index + 1}: \"{hex}\" isn't a row of {box[0]} pixels in hex");
                        }

                        var bytes = Convert.FromHexString(hex[..((hex.Length / 2) * 2)]);

                        for (var column = 0; column < box[0]; column++)
                        {
                            if ((bytes[column / 8] & (0x80 >> (column % 8))) != 0)
                            {
                                // FreeType's rows: y counts up to a row's top edge, so the row just above the baseline is 1.
                                pixels.Add((box[2] + column, box[3] + box[1] - row));
                            }
                        }
                    }

                    break;
                case "ENDCHAR":
                    if (encoding is < 0 or > 0xffff)
                    {
                        return null;
                    }

                    if (advance is null)
                    {
                        throw new InvalidDataException($"{path} line {start}: a glyph without DWIDTH");
                    }

                    return new BdfGlyph((char)encoding, advance.Value, MonochromeGlyph.Of(pixels), start);
            }
        }

        throw new InvalidDataException($"{path} line {start}: STARTCHAR without ENDCHAR");
    }

    private static (string Keyword, string Value) Split(string line)
    {
        line = line.Trim();
        var space = line.IndexOf(' ');

        return space < 0 ? (line, "") : (line[..space], line[(space + 1)..].Trim());
    }

    private static int Number(string text, string path, int index) =>
        int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
            ? number
            : throw new InvalidDataException($"{path} line {index + 1}: \"{text}\" isn't a number");
}
