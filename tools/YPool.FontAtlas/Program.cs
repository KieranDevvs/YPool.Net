using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using FreeTypeSharp;
using static FreeTypeSharp.FT;

namespace YPool.FontAtlas;

/// <summary>
/// Writes the client's glyph atlas (src/Client/Client/Assets/Fonts/glyphs.bin) from the bundled Liberation fonts with
/// FreeType, which the original's runtime drew its text with: each font's ascent, descent and leading as the original
/// rounded them, every character's hinted advance (sizes 6 to 30), and the monochrome hinted glyphs of the sizes
/// the client draws text in. FreeType gives the same results on every platform, so the client draws the same pixels
/// everywhere without it.
/// </summary>
/// <remarks>
/// Usage: <c>dotnet run --project tools/YPool.FontAtlas [repository root]</c>. The format is read by
/// <c>YPool.Client.Drawing.GlyphAtlas</c>: a gzip of
/// <c>"YPGA" version:int32 freetype:string faces:int32</c>, then per face <c>name:string count:int32
/// characters:uint16[count] sizes:int32</c>, then per size <c>size ascent descent leading missingAdvance:byte
/// advances:byte[count] glyphs:bool</c> and, with glyphs, the missing glyph then each character's
/// <c>width rows:byte left top:sbyte bits</c> (rows of whole bytes, high bit first).
/// </remarks>
public static unsafe class Program
{
    /// <summary>The version of the format.</summary>
    private const int Version = 1;

    /// <summary>FT_LOAD_TARGET_MONO: hinted for monochrome rendering, as the original's text (no antialiasing).</summary>
    private const FT_LOAD TargetMonochrome = (FT_LOAD)0x20000;

    private static readonly string[] Families = ["LiberationSans", "LiberationSerif", "LiberationMono"];

    private static readonly string[] Styles = ["Regular", "Bold", "Italic", "BoldItalic"];

    /// <summary>The sizes with advances and metrics: the original's measured range.</summary>
    private const int SmallestSize = 6;

    private const int LargestSize = 30;

    /// <summary>The sizes with glyphs, by family: the sizes the client draws text in (and the Dialog sizes near them).</summary>
    private static readonly Dictionary<string, int[]> GlyphSizes = new()
    {
        ["LiberationSans"] = [8, 9, 10, 11, 12, 13, 14],
        ["LiberationSerif"] = [12, 13],
        ["LiberationMono"] = [12, 13],
    };

    public static int Main(string[] arguments)
    {
        var root = arguments.Length > 0 ? arguments[0] : FindRoot();
        var fonts = Path.Combine(root, "src", "Client", "Client", "Assets", "Fonts");
        var output = Path.Combine(fonts, "glyphs.bin");
        FT_LibraryRec_* library;
        Check(FT_Init_FreeType(&library));
        int major;
        int minor;
        int patch;
        FT_Library_Version(library, &major, &minor, &patch);

        using var raw = new MemoryStream();

        using (var writer = new BinaryWriter(raw, Encoding.UTF8, true))
        {
            writer.Write("YPGA"u8);
            writer.Write(Version);
            writer.Write($"{major}.{minor}.{patch}");
            writer.Write(Families.Length * Styles.Length);

            foreach (var family in Families)
            {
                foreach (var style in Styles)
                {
                    WriteFace(writer, library, Path.Combine(fonts, $"{family}-{style}.ttf"), $"{family}-{style}", GlyphSizes[family]);
                }
            }
        }

        using (var file = File.Create(output))
        using (var compressed = new GZipStream(file, CompressionLevel.SmallestSize))
        {
            raw.Position = 0;
            raw.CopyTo(compressed);
        }

        Console.WriteLine($"FreeType {major}.{minor}.{patch}: {output} ({new FileInfo(output).Length / 1024} KB, {raw.Length / 1024} KB raw)");

        return 0;
    }

    private static void WriteFace(BinaryWriter writer, FT_LibraryRec_* library, string path, string name, int[] glyphSizes)
    {
        var bytes = File.ReadAllBytes(path);
        var memory = (byte*)NativeMemory.Alloc((nuint)bytes.Length);
        bytes.CopyTo(new Span<byte>(memory, bytes.Length));
        FT_FaceRec_* face;
        Check(FT_New_Memory_Face(library, memory, bytes.Length, 0, &face));

        // The characters the font has (the 16-bit ones: the client's text is UTF-16 characters).
        var characters = new List<ushort>();
        uint glyphIndex;
        var character = FT_Get_First_Char(face, &glyphIndex);

        while (glyphIndex != 0)
        {
            if (character <= 0xffff)
            {
                characters.Add((ushort)character);
            }

            character = FT_Get_Next_Char(face, character, &glyphIndex);
        }

        characters.Sort();
        writer.Write(name);
        writer.Write(characters.Count);

        foreach (var code in characters)
        {
            writer.Write(code);
        }

        writer.Write(LargestSize - SmallestSize + 1);

        for (var size = SmallestSize; size <= LargestSize; size++)
        {
            Check(FT_Set_Pixel_Sizes(face, 0, (uint)size));

            // The original's rounding of the design metrics (hhea), as FontMetrics documents.
            var scale = size / (float)face->units_per_EM;
            var ascent = face->ascender * scale;
            var descent = -face->descender * scale;
            var leading = (face->height - face->ascender + face->descender) * scale;
            var roundedDescent = (int)(0.95f + descent);
            writer.Write(Byte(size));
            writer.Write(Byte((int)(0.95f + ascent)));
            writer.Write(Byte(roundedDescent));
            writer.Write(Byte((int)(0.95f + descent + leading) - roundedDescent));
            writer.Write(Byte(Advance(face, 0)));

            foreach (var code in characters)
            {
                writer.Write(Byte(Advance(face, FT_Get_Char_Index(face, code))));
            }

            var withGlyphs = Array.IndexOf(glyphSizes, size) >= 0;
            writer.Write(withGlyphs);

            if (withGlyphs)
            {
                WriteGlyph(writer, face, 0);

                foreach (var code in characters)
                {
                    WriteGlyph(writer, face, FT_Get_Char_Index(face, code));
                }
            }
        }
    }

    /// <summary>The hinted advance, rounded to whole pixels (fractional metrics off).</summary>
    private static int Advance(FT_FaceRec_* face, uint glyph)
    {
        Check(FT_Load_Glyph(face, glyph, TargetMonochrome));

        return (int)((face->glyph->advance.x + 32) >> 6);
    }

    /// <summary>The glyph's monochrome bitmap and where it sits from the pen (left) and above the baseline (top).</summary>
    private static void WriteGlyph(BinaryWriter writer, FT_FaceRec_* face, uint glyph)
    {
        Check(FT_Load_Glyph(face, glyph, TargetMonochrome | FT_LOAD.FT_LOAD_RENDER));
        var slot = face->glyph;

        if (slot->format == FT_Glyph_Format_.FT_GLYPH_FORMAT_OUTLINE)
        {
            Check(FT_Render_Glyph(slot, FT_Render_Mode_.FT_RENDER_MODE_MONO));
        }

        var bitmap = slot->bitmap;

        if (bitmap.pixel_mode != FT_Pixel_Mode_.FT_PIXEL_MODE_MONO && bitmap.width > 0)
        {
            throw new InvalidDataException($"glyph {glyph}: not a monochrome bitmap ({bitmap.pixel_mode})");
        }

        var stride = ((int)bitmap.width + 7) / 8;
        writer.Write(Byte((int)bitmap.width));
        writer.Write(Byte((int)bitmap.rows));
        writer.Write(SignedByte(slot->bitmap_left));
        writer.Write(SignedByte(slot->bitmap_top));

        for (var row = 0; row < bitmap.rows; row++)
        {
            writer.Write(new ReadOnlySpan<byte>(bitmap.buffer + row * bitmap.pitch, stride));
        }
    }

    private static byte Byte(int value) =>
        value is >= 0 and <= byte.MaxValue ? (byte)value : throw new InvalidDataException($"{value} doesn't fit a byte");

    private static sbyte SignedByte(int value) =>
        value is >= sbyte.MinValue and <= sbyte.MaxValue ? (sbyte)value : throw new InvalidDataException($"{value} doesn't fit a signed byte");

    private static void Check(FT_Error error)
    {
        if (error != FT_Error.FT_Err_Ok)
        {
            throw new InvalidOperationException($"FreeType: {error}");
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

        throw new DirectoryNotFoundException("YPool.slnx not found above the tool: pass the repository root");
    }
}
