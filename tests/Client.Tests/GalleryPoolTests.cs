using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using YPool.Client.Drawing;
using YPool.Client.Pool;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Common.Pool.Kernel;
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>
/// The pool table drawing against the original applet's (tools/ui-reference/GalleryPool.java): the generated
/// images pixel for pixel, and the scenes (racks, table colours, the aimed cue and ghost ball styles, english, power,
/// ball in hand, called pocket, the editors and the select-type dialog) pixel for pixel. Both sides drive the same
/// game (<see cref="PoolTestTable"/>) with the same calls and the same input.
/// </summary>
public class GalleryPoolTests(ITestOutputHelper output)
{
    private sealed class Scene
    {
        public PoolTestTable? Table;
        public YahooComponent? Panel;
    }

    private sealed class SelectTypeOwner : ISelectTypeDialogOwner
    {
        private static readonly IStringLookup Strings = new ClientStringLookup(YPool.Client.Core.Text.ClientStrings.Load("us"));

        public List<int> Selected { get; } = [];

        public IStringLookup GetApplet() => Strings;

        public void SelectMyGroup(BallGroup group) => Selected.Add((int)group);
    }

    private static Scene Build(string scene, YahooContainer container)
    {
        var layout = new Scene();

        if (scene.StartsWith("pool_editor", StringComparison.Ordinal) || scene.StartsWith("pool_cuecontrol", StringComparison.Ordinal)
            || scene.StartsWith("pool_selecttype", StringComparison.Ordinal))
        {
            container.SetBackColor(new RgbColor(0x88aeb2));

            if (scene.StartsWith("pool_editor", StringComparison.Ordinal))
            {
                var editor = new TableColorEditor(null) { Clipped = true, HitTestDisabled = false };
                layout.Panel = editor;
                container.Add(editor, 10, 0, 0, 1, 1, 0, 0, 6, 6, 6, 6);
            }
            else if (scene.StartsWith("pool_cuecontrol", StringComparison.Ordinal))
            {
                var editor = new CueControlEditor(null) { Clipped = true, HitTestDisabled = false };
                layout.Panel = editor;
                container.Add(editor, 10, 0, 0, 1, 1, 0, 0, 6, 6, 6, 6);
            }
            else
            {
                container.Add(new YahooComponent(320, 200), 1, 1, 0, 0);
            }

            return layout;
        }

        var settings = scene.StartsWith("pool_9ball", StringComparison.Ordinal) ? PoolTestTable.NineBall
            : scene.StartsWith("pool_training", StringComparison.Ordinal) ? PoolTestTable.Training
            : PoolTestTable.Timed;
        layout.Table = new PoolTestTable(settings, scene.StartsWith("pool_small", StringComparison.Ordinal));
        container.Add(layout.Table.Area, 1, 1, 0, 0);

        return layout;
    }

    private static void Send(Headless headless, MouseEventKind kind, int x, int y, ModifierKeys modifiers = ModifierKeys.None) => headless.Send(kind, x, y, modifiers);

    private static void PaintNow(Headless headless)
    {
        headless.Container.Invalidate();
        headless.Container.RequestRepaint();
        headless.Snapshot(1000).Dispose();
    }

    private static void Act(string scene, Headless headless, Scene layout)
    {
        var container = headless.Container;

        if (scene.StartsWith("pool_selecttype", StringComparison.Ordinal))
        {
            _ = new SelectTypeDialog(new SelectTypeOwner(), container);
            container.RequestRepaint();

            return;
        }

        if (layout.Panel is not null)
        {
            var x = layout.Panel.GetWorldLeft(container);
            var y = layout.Panel.GetWorldTop(container);

            if (scene == "pool_editor_drag")
            {
                Send(headless, MouseEventKind.Down, x + 54 + 100, y + 61);
                Send(headless, MouseEventKind.Drag, x + 54 + 31, y + 62);
                Send(headless, MouseEventKind.Up, x + 54 + 31, y + 62);
            }

            if (scene == "pool_editor_color")
            {
                ((TableColorEditor)layout.Panel).SetColor(new RgbColor(200, 40, 60));
            }

            if (scene == "pool_cuecontrol_drag")
            {
                Send(headless, MouseEventKind.Down, x + 70 + 40, y + 87);
                Send(headless, MouseEventKind.Up, x + 70 + 40, y + 87);
                Send(headless, MouseEventKind.Down, x + 70 + 90, y + 112);
                Send(headless, MouseEventKind.Up, x + 70 + 90, y + 112);
                ((CueControlEditor)layout.Panel).SetValues(20, 60, 1200, 2500);
            }

            return;
        }

        var table = layout.Table!;
        var area = table.Area;

        if (scene.StartsWith("pool_color_", StringComparison.Ordinal))
        {
            var color = scene == "pool_color_aqua" ? new RgbColor(0, 168, 168)
                : scene == "pool_color_black" ? new RgbColor(18, 18, 18)
                : scene == "pool_color_ivory" ? new RgbColor(214, 214, 194) : new RgbColor(200, 40, 60);
            area.PoolAimer.SetTableColor(color);
            area.SetTableColor(color);
        }

        // In the baselines the first shot is seat 1's.
        table.Start(first: 1);

        if (scene.StartsWith("pool_training", StringComparison.Ordinal))
        {
            area.OfferReset(true);
        }

        table.FixRolls();
        PaintNow(headless);
        var aimerX = area.PoolAimer.GetWorldLeft(container);
        var aimerY = area.PoolAimer.GetWorldTop(container);
        var white = table.Pool.Balls[0];
        var whiteX = white.FloatX;
        var whiteY = white.FloatY;

        if (scene.StartsWith("pool_aim", StringComparison.Ordinal) || scene == "pool_power" || scene == "pool_english")
        {
            var directionX = whiteX - 275F;
            var directionY = whiteY - 148F;
            var length = (float)Math.Sqrt(directionX * directionX + directionY * directionY);
            directionX /= length;
            directionY /= length;
            var pressX = aimerX + (int)(whiteX + directionX * 60F);
            var pressY = aimerY + (int)(whiteY + directionY * 60F);

            var target = table.Pool.Balls[1];
            var targetDeltaX = target.FloatX - whiteX;
            var targetDeltaY = target.FloatY - 9F - whiteY;
            var targetDistance = (float)Math.Sqrt(targetDeltaX * targetDeltaX + targetDeltaY * targetDeltaY);
            var pullX = aimerX + (int)(whiteX - targetDeltaX / targetDistance * 70F);
            var pullY = aimerY + (int)(whiteY - targetDeltaY / targetDistance * 70F);

            Send(headless, MouseEventKind.Down, pressX, pressY);
            Send(headless, MouseEventKind.Drag, (pressX + pullX) / 2, (pressY + pullY) / 2);
            Send(headless, MouseEventKind.Drag, pullX, pullY);
            Send(headless, MouseEventKind.Up, pullX, pullY);

            if (scene == "pool_aim_white")
            {
                area.PoolAimer.GhostStyle = AimMarkerStyle.Outline;
            }

            if (scene == "pool_aim_green")
            {
                area.PoolAimer.GhostStyle = AimMarkerStyle.GreenOutline;
            }

            if (scene == "pool_aim_red")
            {
                area.PoolAimer.GhostStyle = AimMarkerStyle.RedOutline;
            }

            if (scene == "pool_aim_rail")
            {
                Send(headless, MouseEventKind.Down, pullX, pullY);
                Send(headless, MouseEventKind.Drag, aimerX + (int)(whiteX + 40F), aimerY + (int)(whiteY + 25F));
                Send(headless, MouseEventKind.Up, aimerX + (int)(whiteX + 40F), aimerY + (int)(whiteY + 25F));
            }

            if (scene == "pool_power")
            {
                PaintNow(headless);
                var middleDeltaX = (whiteX + (pullX - aimerX)) / 2F - whiteX;
                var by = (whiteY + (pullY - aimerY)) / 2F - whiteY;
                var middleDistance = (float)Math.Sqrt(middleDeltaX * middleDeltaX + by * by);
                var powerX = aimerX + (int)(whiteX + middleDeltaX / middleDistance * 50F);
                var powerY = aimerY + (int)(whiteY + by / middleDistance * 50F);
                Send(headless, MouseEventKind.Down, powerX, powerY, ModifierKeys.Meta);
                Send(headless, MouseEventKind.Drag, powerX + (int)(middleDeltaX / middleDistance * 30F), powerY + (int)(by / middleDistance * 30F), ModifierKeys.Meta);
                Send(headless, MouseEventKind.Drag, powerX + (int)(middleDeltaX / middleDistance * 75F), powerY + (int)(by / middleDistance * 75F), ModifierKeys.Meta);
            }

            if (scene == "pool_english")
            {
                var englishX = area.English.GetWorldLeft(container);
                var englishY = area.English.GetWorldTop(container);
                Send(headless, MouseEventKind.Down, englishX + 2 + 23 + 9, englishY + 20 + 23 - 6);
                Send(headless, MouseEventKind.Drag, englishX + 2 + 23 + 10, englishY + 20 + 23 - 5);
                Send(headless, MouseEventKind.Up, englishX + 2 + 23 + 10, englishY + 20 + 23 - 5);
            }
        }

        if (scene is "pool_ballinhand" or "pool_placed")
        {
            var ballX = aimerX + (int)whiteX;
            var by = aimerY + (int)whiteY;
            Send(headless, MouseEventKind.Down, ballX, by);
            Send(headless, MouseEventKind.Drag, ballX - 20, by - 25);
            Send(headless, MouseEventKind.Drag, ballX - 40, by - 50);

            if (scene == "pool_placed")
            {
                Send(headless, MouseEventKind.Up, ballX - 40, by - 50);
            }
        }

        if (scene == "pool_called")
        {
            table.Change(game => game with { Group0 = BallGroup.Solids, CalledPocket = 2 });
        }
    }

    public static readonly TheoryData<string> Scenes =
    [
        "pool_8ball", "pool_9ball", "pool_training", "pool_small",
        "pool_color_aqua", "pool_color_black", "pool_color_ivory", "pool_color_custom",
        "pool_aim", "pool_aim_white", "pool_aim_green", "pool_aim_red", "pool_aim_rail",
        "pool_power", "pool_english", "pool_ballinhand", "pool_placed", "pool_called",
        "pool_editor", "pool_editor_drag", "pool_editor_color", "pool_cuecontrol", "pool_cuecontrol_drag",
        "pool_selecttype",
    ];

    [Theory]
    [MemberData(nameof(Scenes))]
    public void SceneMatchesBaseline(string scene)
    {
        using var expected = Rendering.Load(TestData.PathOf("ui", "gallery", $"{scene}.png"));
        using var headless = new Headless();
        var layout = Build(scene, headless.Container);
        headless.Show();
        Act(scene, headless, layout);
        headless.Container.Invalidate();
        headless.Container.RequestRepaint();
        // the repaint timer's interval grows with the paint time (as in YahooContainer): give it time to fire
        using var actual = headless.Snapshot(1000);
        output.WriteLine($"baseline {expected.Width}x{expected.Height}, C# {actual.Width}x{actual.Height}{(layout.Table is null ? "" : $" {string.Join(";", layout.Table.Log)}")}");
        // The "English" and "Power" captions are left out: the reference draws them in whatever font the graphics
        // were left with (in a lone table, a size smaller than in the table window); here they have their own
        // (CaptionsKeepTheirFont checks them).
        var captions = layout.Table is { } captioned ? Captions(captioned.Area, headless.Container) : [];

        // The reference left the cue of a practice game in the corner until the first press; now it lies at the cue ball, aimed.
        var leftOut = scene == "pool_training" ? [.. captions, new PixelRectangle(0, 60, 12, 165), new PixelRectangle(0, 164, 415, 23)] : captions;
        var differences = Rendering.Differences(expected, actual)
            .Where(pixel => !leftOut.Any(area => pixel.X >= area.X && pixel.X < area.X + area.Width && pixel.Y >= area.Y && pixel.Y < area.Y + area.Height)).ToList();
        output.WriteLine($"{differences.Count} pixels differ: {Rendering.SaveComparison(expected, actual, $"gallery_{scene}")}");

        foreach (var (x, y) in differences.Take(10))
        {
            output.WriteLine($"  ({x},{y}) java {(uint)expected.GetPixel(x, y):x8} c# {(uint)actual.GetPixel(x, y):x8}");
        }

        Assert.Equal((expected.Width, expected.Height), (actual.Width, actual.Height));
        Assert.True(Rendering.ColourCount(expected) > 3, "the baseline scene is blank: nothing to compare");
        // Every pixel matches, drawOval outlines (the English reach circle, the outlined ghost balls) included.
        Assert.Empty(differences);
    }

    /// <summary>
    /// The rows of the English control's and the power bar's captions, in <paramref name="root"/>'s coordinates (the
    /// small table has no English control).
    /// </summary>
    internal static PixelRectangle[] Captions(PoolArea area, YahooComponent root)
    {
        var english = area.English;
        var power = area.PowerBar;
        var captions = new List<PixelRectangle>();

        if (IsShownIn(english, root))
        {
            captions.Add(new(english.GetWorldLeft(root), english.GetWorldTop(root) + 66, english.Width, 18));
        }

        if (IsShownIn(power, root))
        {
            captions.Add(new(power.GetWorldLeft(root), power.GetWorldTop(root) + 196, power.Width, Math.Min(18, power.Height - 196)));
        }

        return [.. captions];
    }

    private static bool IsShownIn(YahooComponent component, YahooComponent root)
    {
        for (var parent = component.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent == root)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Every image of the image list, the ball bases, tinted cushions/pockets and cloths: exact pixels.</summary>
    [Fact]
    public void GeneratedImagesMatchBaseline()
    {
        var java = new Dictionary<string, (int W, int H, int[] Px)>();

        foreach (var line in TestData.ReadLines(TestData.PathOf("ui", "gallery", "pool_images.txt.gz")))
        {
            var fields = line.Split(' ');
            var width = int.Parse(fields[1], System.Globalization.CultureInfo.InvariantCulture);
            var height = int.Parse(fields[2], System.Globalization.CultureInfo.InvariantCulture);
            java[fields[0]] = (width, height, fields.Skip(3).Select(TestData.Hex32).ToArray());
        }

        var imageList = YahooPoolImageList.LoadImages();
        var mine = new Dictionary<string, PixelImage>();

        for (var i = 0; i < imageList.Image.Length; i++)
        {
            mine[$"image{i}"] = imageList.Image[i];
        }

        for (var i = 0; i < imageList.BallBases.Length; i++)
        {
            mine[$"base{i}"] = imageList.BallBases[i];
        }

        RgbColor[] colors = [new(0, 168, 168), new(18, 18, 18), new(214, 214, 194), new(200, 40, 60)];
        PixelImage[] bases = [imageList.CushionTop, imageList.CushionBottom, imageList.CushionLeft, imageList.CushionRight, imageList.PocketTopLeft, imageList.PocketBottomLeft, imageList.PocketTopMiddle, imageList.PocketBottomMiddle, imageList.PocketTopRight, imageList.PocketBottomRight];

        for (var k = 0; k < colors.Length; k++)
        {
            for (var baseIndex = 0; baseIndex < bases.Length; baseIndex++)
            {
                mine[$"tint{k}_{baseIndex}"] = PoolAimer.TintTableImage(bases[baseIndex], colors[k]);
            }

            mine[$"cloth{k}"] = PoolAimer.CreateTableBackground(colors[k]);
        }

        mine["cloth_default"] = PoolAimer.CreateTableBackground(new RgbColor(45, 109, 43));
        Assert.Equal(java.Keys.Order(), mine.Keys.Order());
        var bad = new List<string>();

        foreach (var (name, image) in mine)
        {
            var (width, height, pixels) = java[name];

            if (width != image.Width || height != image.Height || !pixels.SequenceEqual(image.Pixels))
            {
                bad.Add(name);
            }
        }

        output.WriteLine($"{mine.Count} images compared");
        Assert.Empty(bad);
    }
}
