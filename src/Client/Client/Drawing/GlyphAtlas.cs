using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using SkiaSharp;

namespace YPool.Client.Drawing;

/// <summary>
/// The bundled fonts' metrics, advances and monochrome glyphs as FreeType gives them (the original's runtime drew its
/// text with FreeType), made by tools/YPool.FontAtlas. With them text measures and draws the same on every platform:
/// the platform's own font scaler (DirectWrite on Windows) rounds and hints differently. Some glyphs carry a hand fix
/// (tools/YPool.FontAtlas/Fixes) that redraws what Liberation's hinting rounds badly; the original drew
/// FreeType's.
/// </summary>
public static class GlyphAtlas
{
    private const int Version = 2;

    private static readonly Lazy<Dictionary<(string Face, int Size), FaceSize>> Sizes = new(Load);

    /// <summary>The metrics (and maybe glyphs) of <paramref name="face"/> (a font file's name) at <paramref name="size"/>, if the atlas has them.</summary>
    public static FaceSize? Find(string face, int size) => Sizes.Value.GetValueOrDefault((face, size));

    private static Dictionary<(string Face, int Size), FaceSize> Load()
    {
        using var stream = typeof(GlyphAtlas).Assembly.GetManifestResourceStream("YPool.Client.Assets.Fonts.glyphs.bin")
            ?? throw new FileNotFoundException("missing embedded glyph atlas");
        using var data = new GZipStream(stream, CompressionMode.Decompress);
        using var reader = new BinaryReader(data, Encoding.UTF8);

        if (!reader.ReadBytes(4).AsSpan().SequenceEqual("YPGA"u8) || reader.ReadInt32() != Version)
        {
            throw new InvalidDataException("not a glyph atlas of this version");
        }

        reader.ReadString(); // the FreeType version that made it
        var sizes = new Dictionary<(string, int), FaceSize>();
        var faceCount = reader.ReadInt32();

        for (var face = 0; face < faceCount; face++)
        {
            var name = reader.ReadString();
            var characters = new char[reader.ReadInt32()];

            for (var i = 0; i < characters.Length; i++)
            {
                characters[i] = (char)reader.ReadUInt16();
            }

            var sizeCount = reader.ReadInt32();

            for (var i = 0; i < sizeCount; i++)
            {
                var faceSize = new FaceSize(reader, characters);
                sizes[(name, faceSize.Size)] = faceSize;
            }
        }

        return sizes;
    }

    /// <summary>A monochrome glyph: its pixels as rectangles, placed from the pen (left) and above the baseline (top).</summary>
    public sealed class Glyph
    {
        internal Glyph(BinaryReader reader)
        {
            Width = reader.ReadByte();
            Rows = reader.ReadByte();
            Left = reader.ReadSByte();
            Top = reader.ReadSByte();
            var stride = (Width + 7) / 8;
            Bits = reader.ReadBytes(stride * Rows);
        }

        public int Width { get; }

        public int Rows { get; }

        public int Left { get; }

        public int Top { get; }

        /// <summary>Rows of whole bytes, the high bit first.</summary>
        public byte[] Bits { get; }

        public bool IsSet(int x, int y) => (Bits[y * ((Width + 7) / 8) + x / 8] & (0x80 >> (x % 8))) != 0;

        /// <summary>The pixels as a path of one rectangle per run of set pixels in a row, from (left, -top) (built once).</summary>
        public SKPath Path => field ??= BuildPath();

        private SKPath BuildPath()
        {
            var path = new SKPath();

            for (var y = 0; y < Rows; y++)
            {
                var x = 0;

                while (x < Width)
                {
                    if (!IsSet(x, y))
                    {
                        x++;
                        continue;
                    }

                    var start = x;

                    while (x < Width && IsSet(x, y))
                    {
                        x++;
                    }

                    path.AddRect(new SKRect(Left + start, y - Top, Left + x, y - Top + 1));
                }
            }

            return path;
        }
    }

    /// <summary>A face at one size: the original's metrics, every character's advance, and the glyphs if drawn at this size.</summary>
    public sealed class FaceSize
    {
        private readonly char[] _characters;
        private readonly byte[] _advances;
        private readonly Glyph[]? _glyphs;
        private readonly Dictionary<char, Glyph>? _fixes;

        internal FaceSize(BinaryReader reader, char[] characters)
        {
            _characters = characters;
            Size = reader.ReadByte();
            Ascent = reader.ReadByte();
            Descent = reader.ReadByte();
            Leading = reader.ReadByte();
            MissingAdvance = reader.ReadByte();
            _advances = reader.ReadBytes(characters.Length);

            if (reader.ReadBoolean())
            {
                Missing = new Glyph(reader);
                _glyphs = new Glyph[characters.Length];

                for (var i = 0; i < _glyphs.Length; i++)
                {
                    _glyphs[i] = new Glyph(reader);
                }

                var fixCount = reader.ReadInt32();
                _fixes = new Dictionary<char, Glyph>(fixCount);

                for (var i = 0; i < fixCount; i++)
                {
                    var character = (char)reader.ReadUInt16();
                    _fixes[character] = new Glyph(reader);
                }
            }
        }

        public int Size { get; }

        public int Ascent { get; }

        public int Descent { get; }

        public int Leading { get; }

        /// <summary>The missing glyph's advance (a character neither this font nor a system font has).</summary>
        public int MissingAdvance { get; }

        /// <summary>The missing glyph, if this size has glyphs.</summary>
        public Glyph? Missing { get; }

        public bool HasGlyphs => _glyphs is not null;

        /// <summary>The advance of <paramref name="character"/>, or -1 if the font hasn't it.</summary>
        public int Advance(char character)
        {
            var index = Array.BinarySearch(_characters, character);

            return index < 0 ? -1 : _advances[index];
        }

        /// <summary>The characters whose glyph has a hand fix.</summary>
        public IReadOnlyCollection<char> Fixed => _fixes?.Keys ?? (IReadOnlyCollection<char>)[];

        /// <summary>
        /// The glyph of <paramref name="character"/> (its hand fix if it has one, unless <paramref name="original"/>: then
        /// FreeType's, as the original drew it), or null if the font hasn't it (or this size has no glyphs).
        /// </summary>
        public Glyph? GlyphOf(char character, bool original = false)
        {
            if (_glyphs is null)
            {
                return null;
            }

            if (!original && _fixes!.TryGetValue(character, out var fix))
            {
                return fix;
            }

            var index = Array.BinarySearch(_characters, character);

            return index < 0 ? null : _glyphs[index];
        }
    }
}
