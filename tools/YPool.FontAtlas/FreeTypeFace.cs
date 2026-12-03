using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using FreeTypeSharp;
using static FreeTypeSharp.FT;

namespace YPool.FontAtlas;

/// <summary>A bundled font file opened with FreeType, hinted and rendered as the original's text was.</summary>
internal sealed unsafe class FreeTypeFace
{
    /// <summary>FT_LOAD_TARGET_MONO: hinted for monochrome rendering, as the original's text (no antialiasing).</summary>
    private const FT_LOAD TargetMonochrome = (FT_LOAD)0x20000;

    private static readonly Lazy<nint> Library = new(() =>
    {
        FT_LibraryRec_* library;
        Check(FT_Init_FreeType(&library));

        return (nint)library;
    });

    private readonly FT_FaceRec_* _face;

    /// <summary>Opens <paramref name="name"/> (a font file's name, as LiberationSans-Regular) in <paramref name="fonts"/>.</summary>
    public FreeTypeFace(string fonts, string name)
    {
        var path = Path.Combine(fonts, $"{name}.ttf");

        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"no font {name} ({path})");
        }

        Name = name;
        var bytes = File.ReadAllBytes(path);
        var memory = (byte*)NativeMemory.Alloc((nuint)bytes.Length);
        bytes.CopyTo(new Span<byte>(memory, bytes.Length));
        FT_FaceRec_* face;
        Check(FT_New_Memory_Face((FT_LibraryRec_*)Library.Value, memory, bytes.Length, 0, &face));
        _face = face;

        // The characters the font has (the 16-bit ones: the client's text is UTF-16 characters).
        var characters = new List<char>();
        uint glyphIndex;
        var character = FT_Get_First_Char(face, &glyphIndex);

        while (glyphIndex != 0)
        {
            if (character <= 0xffff)
            {
                characters.Add((char)character);
            }

            character = FT_Get_Next_Char(face, character, &glyphIndex);
        }

        characters.Sort();
        Characters = characters;
    }

    /// <summary>FreeType's version, as major.minor.patch.</summary>
    public static string Version
    {
        get
        {
            int major;
            int minor;
            int patch;
            FT_Library_Version((FT_LibraryRec_*)Library.Value, &major, &minor, &patch);

            return $"{major}.{minor}.{patch}";
        }
    }

    public string Name { get; }

    /// <summary>The characters the font has, in order.</summary>
    public IReadOnlyList<char> Characters { get; }

    public int Size { get; private set; }

    /// <summary>The original's rounding of the design metrics (hhea) at <see cref="Size"/>, as FontMetrics documents.</summary>
    public int Ascent => (int)(0.95f + _face->ascender * Scale);

    public int Descent => (int)(0.95f - _face->descender * Scale);

    public int Leading => (int)(0.95f + -_face->descender * Scale + (_face->height - _face->ascender + _face->descender) * Scale) - Descent;

    private float Scale => Size / (float)_face->units_per_EM;

    public void SetSize(int size)
    {
        Check(FT_Set_Pixel_Sizes(_face, 0, (uint)size));
        Size = size;
    }

    /// <summary>The glyph index of <paramref name="character"/> (0, the missing glyph, if the font hasn't it).</summary>
    public uint GlyphOf(char character) => FT_Get_Char_Index(_face, character);

    /// <summary>The hinted advance, rounded to whole pixels (fractional metrics off).</summary>
    public int Advance(uint glyph)
    {
        Check(FT_Load_Glyph(_face, glyph, TargetMonochrome));

        return (int)((_face->glyph->advance.x + 32) >> 6);
    }

    /// <summary>The glyph's monochrome bitmap and where it sits from the pen (left) and above the baseline (top).</summary>
    public MonochromeGlyph Render(uint glyph)
    {
        Check(FT_Load_Glyph(_face, glyph, TargetMonochrome | FT_LOAD.FT_LOAD_RENDER));
        var slot = _face->glyph;

        if (slot->format == FT_Glyph_Format_.FT_GLYPH_FORMAT_OUTLINE)
        {
            Check(FT_Render_Glyph(slot, FT_Render_Mode_.FT_RENDER_MODE_MONO));
        }

        var bitmap = slot->bitmap;

        if (bitmap.pixel_mode != FT_Pixel_Mode_.FT_PIXEL_MODE_MONO && bitmap.width > 0)
        {
            throw new InvalidDataException($"{Name} glyph {glyph}: not a monochrome bitmap ({bitmap.pixel_mode})");
        }

        var stride = ((int)bitmap.width + 7) / 8;
        var bits = new byte[stride * bitmap.rows];

        for (var row = 0; row < bitmap.rows; row++)
        {
            new ReadOnlySpan<byte>(bitmap.buffer + row * bitmap.pitch, stride).CopyTo(bits.AsSpan(row * stride));
        }

        return new MonochromeGlyph((int)bitmap.width, (int)bitmap.rows, slot->bitmap_left, slot->bitmap_top, bits);
    }

    private static void Check(FT_Error error)
    {
        if (error != FT_Error.FT_Err_Ok)
        {
            throw new InvalidOperationException($"FreeType: {error}");
        }
    }
}
