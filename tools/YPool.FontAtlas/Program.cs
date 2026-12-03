using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace YPool.FontAtlas;

/// <summary>
/// Writes the client's glyph atlas (src/Client/Client/Assets/Fonts/glyphs.bin) from the bundled Liberation fonts with
/// FreeType, which the original's runtime drew its text with: each font's ascent, descent and leading as the original
/// rounded them, every character's hinted advance (sizes 6 to 30), and the monochrome hinted glyphs of the sizes
/// the client draws text in. FreeType gives the same results on every platform, so the client draws the same pixels
/// everywhere without it. The atlas also carries the hand fixes in Fixes/ (beside this file: BDF files, see its
/// README), which redraw glyphs Liberation's hinting rounds badly; the client draws them instead of FreeType's.
/// </summary>
/// <remarks>
/// Usage: <c>dotnet run --project tools/YPool.FontAtlas [-- command]</c>, the commands: <c>generate</c> (the default)
/// writes the atlas; <c>export face size [file]</c> writes a whole size as BDF, fixes included, to edit in a bitmap
/// font editor; <c>trim</c> rewrites the fix files with only the glyphs that differ from FreeType's. The format is
/// read by <c>YPool.Client.Drawing.GlyphAtlas</c>: a gzip of
/// <c>"YPGA" version:int32 freetype:string faces:int32</c>, then per face <c>name:string count:int32
/// characters:uint16[count] sizes:int32</c>, then per size <c>size ascent descent leading missingAdvance:byte
/// advances:byte[count] glyphs:bool</c> and, with glyphs, the missing glyph then each character's
/// <c>width rows:byte left top:sbyte bits</c> (rows of whole bytes, high bit first), then <c>fixes:int32</c> and per
/// fix <c>character:uint16</c> and its glyph.
/// </remarks>
public static class Program
{
    /// <summary>The version of the format.</summary>
    private const int Version = 2;

    /// <summary>The sizes with advances and metrics: the original's measured range.</summary>
    private const int SmallestSize = 6;

    private const int LargestSize = 30;

    private static readonly string[] Families = ["LiberationSans", "LiberationSerif", "LiberationMono"];

    private static readonly string[] Styles = ["Regular", "Bold", "Italic", "BoldItalic"];

    /// <summary>The sizes with glyphs, by family: the sizes the client draws text in (and the Dialog sizes near them).</summary>
    private static readonly Dictionary<string, int[]> GlyphSizes = new()
    {
        ["LiberationSans"] = [8, 9, 10, 11, 12, 13, 14],
        ["LiberationSerif"] = [12, 13],
        ["LiberationMono"] = [12, 13],
    };

    /// <summary>The licence notice every BDF file derived from the bundled fonts carries.</summary>
    private static readonly string[] Licence =
    [
        "Derived from the Liberation fonts 2.1.5: copyright (c) 2012 Red Hat, Inc.; digitized data copyright (c) 2010",
        "Google Corporation. Licensed under the SIL Open Font License 1.1 (src/Client/Client/Assets/Fonts/OFL.txt).",
    ];

    private static string Root => field ??= FindRoot();

    private static string Fonts => Path.Combine(Root, "src", "Client", "Client", "Assets", "Fonts");

    private static string FixesDirectory => Path.Combine(Root, "tools", "YPool.FontAtlas", "Fixes");

    public static int Main(string[] arguments)
    {
        switch (arguments.FirstOrDefault() ?? "generate")
        {
            case "generate" when arguments.Length <= 1:
                Generate();
                break;
            case "export" when arguments.Length is 3 or 4 && int.TryParse(arguments[2], out var size):
                Export(arguments[1], size, arguments.Length == 4 ? arguments[3] : $"{arguments[1]}-{size}.bdf");
                break;
            case "trim" when arguments.Length == 1:
                Trim();
                break;
            default:
                Console.Error.WriteLine("usage: generate | export face size [file] | trim (see Fixes/README.md)");

                return 2;
        }

        return 0;
    }

    internal static byte Byte(int value) =>
        value is >= 0 and <= byte.MaxValue ? (byte)value : throw new InvalidDataException($"{value} doesn't fit a byte");

    internal static sbyte SignedByte(int value) =>
        value is >= sbyte.MinValue and <= sbyte.MaxValue ? (sbyte)value : throw new InvalidDataException($"{value} doesn't fit a signed byte");

    /// <summary>Writes the atlas.</summary>
    private static void Generate()
    {
        var output = Path.Combine(Fonts, "glyphs.bin");
        var fixes = GlyphFixes.Load(FixesDirectory);
        var counts = new FixCounts();
        using var raw = new MemoryStream();

        using (var writer = new BinaryWriter(raw, Encoding.UTF8, true))
        {
            writer.Write("YPGA"u8);
            writer.Write(Version);
            writer.Write(FreeTypeFace.Version);
            writer.Write(Families.Length * Styles.Length);

            foreach (var family in Families)
            {
                foreach (var style in Styles)
                {
                    WriteFace(writer, new FreeTypeFace(Fonts, $"{family}-{style}"), GlyphSizes[family], fixes, counts);
                }
            }
        }

        fixes.CheckAllUsed();

        using (var file = File.Create(output))
        using (var compressed = new GZipStream(file, CompressionLevel.SmallestSize))
        {
            raw.Position = 0;
            raw.CopyTo(compressed);
        }

        var unchanged = counts.Unchanged > 0 ? $" ({counts.Unchanged} glyphs in the fix files are FreeType's: trim drops them)" : "";
        Console.WriteLine($"FreeType {FreeTypeFace.Version}, {counts.Fixed} fixes{unchanged}: {output} ({new FileInfo(output).Length / 1024} KB, {raw.Length / 1024} KB raw)");
    }

    /// <summary>Writes <paramref name="face"/> at <paramref name="size"/> as BDF, with its fixes, to edit.</summary>
    private static void Export(string face, int size, string path)
    {
        var font = new FreeTypeFace(Fonts, face);
        font.SetSize(size);
        var fixes = GlyphFixes.Load(FixesDirectory).Take(face, size);
        var changed = fixes is null ? [] : Changed(fixes, font).ToDictionary(fix => fix.Character);
        var glyphs = new List<BdfGlyph>();

        foreach (var character in font.Characters)
        {
            var glyph = font.GlyphOf(character);
            glyphs.Add(changed.GetValueOrDefault(character) ?? new BdfGlyph(character, font.Advance(glyph), font.Render(glyph), 0));
        }

        string[] comments =
        [
            $"FreeType {FreeTypeFace.Version}'s hinted monochrome glyphs of {face} at {size} pixels, with YPool's {changed.Count} fixes.",
            $"Edit glyphs, save as tools/YPool.FontAtlas/Fixes/{face}-{size}.bdf, then run the tool's trim (Fixes/README.md).",
            .. Licence,
        ];
        new BdfFont(face, size, font.Ascent, font.Descent, comments, glyphs).Write(path);
        Console.WriteLine($"{glyphs.Count} glyphs ({changed.Count} fixed): {Path.GetFullPath(path)}");
    }

    /// <summary>Rewrites each fix file with only its glyphs that differ from FreeType's (deleting a file left with none).</summary>
    private static void Trim()
    {
        foreach (var ((face, size), fixes) in GlyphFixes.Load(FixesDirectory).Files)
        {
            var font = new FreeTypeFace(Fonts, face);
            font.SetSize(size);
            var changed = Changed(fixes, font);
            var path = Path.Combine(FixesDirectory, $"{face}-{size}.bdf");

            if (changed.Count == 0)
            {
                File.Delete(path);
                Console.WriteLine($"{face}-{size}.bdf: no fixes left, deleted");

                continue;
            }

            new BdfFont(face, size, font.Ascent, font.Descent, FixComments(face, size), changed).Write(path);
            Console.WriteLine($"{face}-{size}.bdf: {changed.Count} fixes (dropped {fixes.Glyphs.Count - changed.Count})");
        }
    }

    /// <summary>The comments a fix file starts with.</summary>
    private static string[] FixComments(string face, int size) =>
    [
        $"Hand fixes to FreeType's monochrome glyphs of {face} at {size} pixels, which YPool's glyph atlas draws",
        "instead of them (tools/YPool.FontAtlas/Fixes/README.md).",
        .. Licence,
    ];

    /// <summary>The glyphs of <paramref name="fixes"/> that differ from <paramref name="font"/>'s (at its size), checked.</summary>
    private static List<BdfGlyph> Changed(BdfFont fixes, FreeTypeFace font)
    {
        var changed = new List<BdfGlyph>();

        foreach (var fix in fixes.Glyphs)
        {
            var where = $"Fixes/{fixes.Face}-{fixes.Size}.bdf line {fix.Line}";
            var glyph = font.GlyphOf(fix.Character);

            if (glyph == 0)
            {
                throw new InvalidDataException($"{where}: {fixes.Face} hasn't U+{(int)fix.Character:X4}");
            }

            var advance = font.Advance(glyph);

            if (fix.Advance != advance)
            {
                throw new InvalidDataException($"{where}: DWIDTH {fix.Advance}, but U+{(int)fix.Character:X4}'s advance is {advance} (fixes keep the advance)");
            }

            if (!fix.Glyph.SamePixels(font.Render(glyph)))
            {
                changed.Add(fix);
            }
        }

        return [.. changed.OrderBy(fix => fix.Character)];
    }

    private static void WriteFace(BinaryWriter writer, FreeTypeFace font, int[] glyphSizes, GlyphFixes fixes, FixCounts counts)
    {
        var characters = font.Characters;
        writer.Write(font.Name);
        writer.Write(characters.Count);

        foreach (var code in characters)
        {
            writer.Write((ushort)code);
        }

        writer.Write(LargestSize - SmallestSize + 1);

        for (var size = SmallestSize; size <= LargestSize; size++)
        {
            font.SetSize(size);
            writer.Write(Byte(size));
            writer.Write(Byte(font.Ascent));
            writer.Write(Byte(font.Descent));
            writer.Write(Byte(font.Leading));
            writer.Write(Byte(font.Advance(0)));

            foreach (var code in characters)
            {
                writer.Write(Byte(font.Advance(font.GlyphOf(code))));
            }

            var withGlyphs = Array.IndexOf(glyphSizes, size) >= 0;
            writer.Write(withGlyphs);

            if (!withGlyphs)
            {
                continue;
            }

            font.Render(0).Write(writer);

            foreach (var code in characters)
            {
                font.Render(font.GlyphOf(code)).Write(writer);
            }

            var sizeFixes = fixes.Take(font.Name, size);
            var changed = sizeFixes is null ? [] : Changed(sizeFixes, font);
            counts.Fixed += changed.Count;
            counts.Unchanged += (sizeFixes?.Glyphs.Count ?? 0) - changed.Count;
            writer.Write(changed.Count);

            foreach (var fix in changed)
            {
                writer.Write((ushort)fix.Character);
                fix.Glyph.Write(writer);
            }
        }
    }

    /// <summary>The repository root: the nearest directory above with YPool.slnx.</summary>
    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "YPool.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("YPool.slnx not found above the tool");
    }

    /// <summary>The fixes written, and the glyphs in the fix files that are FreeType's.</summary>
    private sealed class FixCounts
    {
        public int Fixed { get; set; }

        public int Unchanged { get; set; }
    }
}
