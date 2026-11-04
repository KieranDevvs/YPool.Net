using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using YPool.Client.Drawing;
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>
/// <c>drawOval</c> against the original (the port of its native outline renderer): every size up to 50×50 in its own
/// component graphics, large ovals that get subdivided, 400 ovals cut by their clip on every side at awkward
/// translations, and the client's own reach-circle and ghost-ring sizes. Script and picture:
/// <c>baselines/ui/ovals.*</c>, drawn by <c>tools/ui-reference/Primitives.java</c>.
/// </summary>
public class OvalTests(ITestOutputHelper output)
{
    /// <summary>Plays an ops script with <c>push x y w h</c> (<c>create(x, y, w, h)</c>) and <c>pop</c>.</summary>
    internal static void Play(Graphics root, IEnumerable<string> lines)
    {
        var stack = new Stack<Graphics>();
        var graphics = root;

        foreach (var line in lines)
        {
            var fields = line.Split(' ');
            int ParseField(int index) => int.Parse(fields[index]);

            switch (fields[0])
            {
                case "size":
                    break;
                case "push":
                    stack.Push(graphics);
                    var parentColor = graphics.Color;
                    graphics = graphics.Create(ParseField(1), ParseField(2), ParseField(3), ParseField(4));
                    graphics.SetColor(parentColor);
                    break;
                case "pop":
                    var childColor = graphics.Color;
                    graphics = stack.Pop();
                    graphics.SetColor(childColor);
                    break;
                case "color": graphics.SetColor(new RgbColor(ParseField(1), ParseField(2), ParseField(3))); break;
                case "fill": graphics.FillRectangle(ParseField(1), ParseField(2), ParseField(3), ParseField(4)); break;
                case "oval": graphics.DrawOval(ParseField(1), ParseField(2), ParseField(3), ParseField(4)); break;
                case "foval": graphics.FillOval(ParseField(1), ParseField(2), ParseField(3), ParseField(4)); break;
                case "line": graphics.DrawLine(ParseField(1), ParseField(2), ParseField(3), ParseField(4)); break;
                default: throw new InvalidDataException(line);
            }
        }
    }

    [Fact]
    public void OvalsMatchBaseline()
    {
        var lines = File.ReadAllLines(TestData.PathOf("ui", "ovals.ops")).Where(line => line.Length > 0).ToArray();
        using var expected = Rendering.Load(TestData.PathOf("ui", "ovals.png"));
        using var actual = Rendering.Render(expected.Width, expected.Height, graphics => Play(graphics, lines));
        var differences = Rendering.Differences(expected, actual);
        output.WriteLine($"{differences.Count} differing pixels: {Rendering.SaveComparison(expected, actual, "ovals")}");

        foreach (var (x, y) in differences.Take(20))
        {
            output.WriteLine($"  ({x}, {y})");
        }

        Assert.Empty(differences);
    }
}
