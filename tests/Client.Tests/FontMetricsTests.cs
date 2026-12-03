using System;
using System.Linq;
using Xunit;
using YPool.Client.Drawing;
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>
/// Font metrics against those recorded from the original toolkit for the logical fonts (the same fonts, fontconfig
/// mapping).
/// </summary>
public class FontMetricsTests
{
    [Fact]
    public void AscentDescentLeadingAndEveryLatinWidthMatchBaseline()
    {
        var lines = 0;
        var widths = 0;

        foreach (var line in TestData.ReadLines(TestData.PathOf("ui", "awt_font_metrics.txt.gz")))
        {
            if (line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith("string ", StringComparison.Ordinal))
            {
                var fields = line.Split(' ', 6);
                Assert.Equal(int.Parse(fields[4]), FontMetrics.For(new Font(fields[1], (FontStyle)int.Parse(fields[2]), int.Parse(fields[3]))).StringWidth(fields[5]));

                continue;
            }

            var parts = line.Split(" | ");
            var header = parts[0].Split(' ');
            var metrics = FontMetrics.For(new Font(header[0], (FontStyle)int.Parse(header[1]), int.Parse(header[2])));
            Assert.Equal((int.Parse(header[3]), int.Parse(header[4]), int.Parse(header[5]), int.Parse(header[6])), (metrics.Ascent, metrics.Descent, metrics.Leading, metrics.Height));
            var expected = parts[1].Split(' ').Select(int.Parse).ToArray();

            for (var i = 0; i < expected.Length; i++)
            {
                var character = (char)(32 + i);

                if (Fonts.Get(header[0], (FontStyle)int.Parse(header[1])).GetGlyph(character) == 0)
                {
                    continue; // not in the font: the original and we both fall back, to different fonts
                }

                Assert.True(expected[i] == metrics.CharWidth(character), $"{parts[0]}: width of U+{(int)character:X4}: baseline {expected[i]}, C# {metrics.CharWidth(character)}");
                widths++;
            }

            lines++;
        }

        Assert.Equal(500, lines);
        Assert.True(widths > 250_000, widths.ToString());
    }
}
