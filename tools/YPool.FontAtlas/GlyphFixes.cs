using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace YPool.FontAtlas;

/// <summary>
/// The hand fixes in Fixes/ (beside this file): one BDF file per face and size, named "face-size.bdf", whose glyphs
/// replace FreeType's. Glyphs in them that are FreeType's own (a whole exported size saved back) change nothing.
/// </summary>
internal sealed class GlyphFixes
{
    private readonly Dictionary<(string Face, int Size), BdfFont> _files = [];

    /// <summary>The files read, by face and size.</summary>
    public IReadOnlyDictionary<(string Face, int Size), BdfFont> Files => _files;

    public static GlyphFixes Load(string directory)
    {
        var fixes = new GlyphFixes();

        foreach (var path in Directory.EnumerateFiles(directory, "*.bdf").Order())
        {
            var font = BdfFont.Read(path);
            var repeated = font.Glyphs.GroupBy(glyph => glyph.Character).FirstOrDefault(group => group.Count() > 1);

            if (repeated is not null)
            {
                throw new InvalidDataException($"{path} line {repeated.Last().Line}: a second glyph for U+{(int)repeated.Key:X4}");
            }

            fixes._files[(font.Face, font.Size)] = font;
        }

        return fixes;
    }

    /// <summary>The fixes of <paramref name="face"/> at <paramref name="size"/>, taking them (null if it has none).</summary>
    public BdfFont? Take(string face, int size) => _files.Remove((face, size), out var font) ? font : null;

    /// <summary>Fails if a file wasn't taken: its face doesn't exist or its size has no glyphs in the atlas.</summary>
    public void CheckAllUsed()
    {
        if (_files.Count > 0)
        {
            var (face, size) = _files.Keys.First();

            throw new InvalidDataException($"Fixes/{face}-{size}.bdf: {face} at {size} has no glyphs in the atlas (see GlyphSizes)");
        }
    }
}
