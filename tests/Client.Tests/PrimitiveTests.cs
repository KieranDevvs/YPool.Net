using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using YPool.Client.Drawing;
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>
/// Each drawing primitive, drawn by the drawing layer at 1×, against the same script recorded from the original
/// toolkit.
/// </summary>
public class PrimitiveTests(ITestOutputHelper output)
{
    private static readonly string Ops = TestData.PathOf("ui", "primitives.ops");

    /// <summary>Plays the ops script; <paramref name="only"/> limits it to ops whose index passes.</summary>
    private static void Play(Graphics graphics, string[] lines, Func<int, bool>? only = null)
    {
        for (var k = 0; k < lines.Length; k++)
        {
            var fields = lines[k].Split(' ');
            int ParseField(int index) => int.Parse(fields[index]);
            var draw = only is null || only(k);

            switch (fields[0])
            {
                case "color": graphics.SetColor(new RgbColor(ParseField(1), ParseField(2), ParseField(3))); break;
                case "font": graphics.SetFont(new Font(fields[1], (FontStyle)ParseField(2), ParseField(3))); break;
                case "size": break;
                default:
                    if (!draw && k > 1)
                    {
                        break;
                    }

                    switch (fields[0])
                    {
                        case "fill": graphics.FillRectangle(ParseField(1), ParseField(2), ParseField(3), ParseField(4)); break;
                        case "rect": graphics.DrawRectangle(ParseField(1), ParseField(2), ParseField(3), ParseField(4)); break;
                        case "line": graphics.DrawLine(ParseField(1), ParseField(2), ParseField(3), ParseField(4)); break;
                        case "oval": graphics.DrawOval(ParseField(1), ParseField(2), ParseField(3), ParseField(4)); break;
                        case "foval": graphics.FillOval(ParseField(1), ParseField(2), ParseField(3), ParseField(4)); break;
                        case "3d": graphics.Fill3DRectangle(ParseField(1), ParseField(2), ParseField(3), ParseField(4), fields[5] == "1"); break;
                        case "rrect": graphics.FillRoundRectangle(ParseField(1), ParseField(2), ParseField(3), ParseField(4), ParseField(5), ParseField(6)); break;
                        case "poly":
                        case "fpoly":
                            var pointCount = ParseField(1);
                            var polygon = new Polygon();

                            for (var i = 0; i < pointCount; i++)
                            {
                                polygon.AddPoint(ParseField(2 + 2 * i), ParseField(3 + 2 * i));
                            }

                            if (fields[0] == "poly")
                            {
                                graphics.DrawPolygon(polygon);
                            }
                            else
                            {
                                graphics.FillPolygon(polygon);
                            }

                            break;
                        case "text": graphics.DrawString(lines[k].Split(' ', 4)[3], ParseField(1), ParseField(2)); break;
                    }

                    break;
            }
        }
    }

    [Fact]
    public void PrimitivesMatchBaseline()
    {
        var lines = File.ReadAllLines(Ops).Where(line => line.Length > 0).ToArray();
        using var expected = Rendering.Load(TestData.PathOf("ui", "primitives.png"));
        using var actual = Rendering.Render(expected.Width, expected.Height, graphics => Play(graphics, lines));
        var differences = Rendering.Differences(expected, actual);
        output.WriteLine($"{differences.Count} differing pixels: {Rendering.SaveComparison(expected, actual, "primitives")}");
        // Which op kinds account for the differences: render each op alone over the background and see
        // whether its pixels overlap a difference.
        var byKind = new Dictionary<string, int>();
        var differenceSet = differences.ToHashSet();
        using var blank = Rendering.Render(expected.Width, expected.Height, graphics => Play(graphics, lines, index => false));

        for (var k = 0; k < lines.Length; k++)
        {
            var kind = lines[k].Split(' ')[0];

            if (kind is "color" or "font" or "size" || k <= 2)
            {
                continue;
            }

            using var one = Rendering.Render(expected.Width, expected.Height, graphics => Play(graphics, lines, index => index == k));
            var hits = Rendering.Differences(blank, one).Count(differenceSet.Contains);

            if (hits > 0)
            {
                byKind[$"{kind} {string.Join(' ', lines[k].Split(' ').Skip(1).Take(6))}"] = hits;
            }
        }

        foreach (var (description, hitCount) in byKind.OrderByDescending(pair => pair.Value).Take(40))
        {
            output.WriteLine($"  {hitCount,5}  {description}");
        }

        // Everything is exact (drawOval outlines included: see OvalTests) except a pixel or two in a few glyphs
        // (accents, mostly): the original's bundled FreeType hints them slightly differently from Skia's. Advances and
        // metrics are exact (see FontMetricsTests).
        Assert.All(byKind, pair => Assert.True(pair.Key.StartsWith("text ", StringComparison.Ordinal) && pair.Value <= 6, pair.Key));
    }
}
