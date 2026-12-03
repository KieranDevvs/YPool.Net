using Xunit;
using YPool.Client.Drawing;

namespace YPool.Client.Tests;

/// <summary>
/// The glyph atlas (tools/YPool.FontAtlas) has the glyphs of every font the client draws text in, so their text is
/// FreeType's (as the original's) on every platform, not the platform's rendering of the font.
/// </summary>
public class GlyphAtlasTests
{
    public static readonly TheoryData<string, FontStyle, int> FontsTheClientDrawsIn = new()
    {
        { "Dialog", FontStyle.Plain, 8 },
        { "Dialog", FontStyle.Plain, 10 },
        { "Dialog", FontStyle.Plain, 12 },
        { "Dialog", FontStyle.Plain, 13 },
        { "Dialog", FontStyle.Italic, 13 },
        { "Dialog", FontStyle.Bold, 12 },
        { "Dialog", FontStyle.Bold, 14 },
        { "Serif", FontStyle.Plain, 13 },
        { "Monospaced", FontStyle.Plain, 12 },
    };

    [Theory]
    [MemberData(nameof(FontsTheClientDrawsIn))]
    public void TheClientsFontsHaveGlyphs(string name, FontStyle style, int size)
    {
        var atlas = new Font(name, style, size).Atlas;
        Assert.NotNull(atlas);
        Assert.True(atlas.HasGlyphs);
        Assert.NotNull(atlas.Missing);

        // Every printable Latin-1 character the font has, with its advance.
        for (var character = ' '; character <= 'ÿ'; character++)
        {
            if (character is >= '\x7f' and < '\xa0')
            {
                continue;
            }

            Assert.True(atlas.Advance(character) >= 0, $"{name} {style} {size}: no '{character}'");
            Assert.NotNull(atlas.GlyphOf(character));
        }
    }

    /// <summary>Every size the original measured has the metrics and advances, in every face.</summary>
    [Fact]
    public void EveryMeasuredSizeHasMetrics()
    {
        foreach (var name in Font.FontList)
        {
            for (var style = 0; style < 4; style++)
            {
                for (var size = 6; size <= 30; size++)
                {
                    var atlas = new Font(name, (FontStyle)style, size).Atlas;
                    Assert.NotNull(atlas);
                    Assert.True(atlas.Advance('M') > 0);
                }
            }
        }

        Assert.Null(new Font("Dialog", FontStyle.Plain, 31).Atlas);
    }
}
