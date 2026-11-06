using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Xunit;
using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Table;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Common.Protocol.Wire;
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>
/// Table window scenes (the whole window content of a pool table: buttons column, seats, status line, chat, player
/// list; the table dialogs) built with the ported controls around <see cref="FakeGamesTable"/>, against the original
/// applet's table window (tools/ui-reference/GalleryTable.java), pixel for pixel. The pool area is replaced by a
/// placeholder of the same size; its rectangle is left out of the comparison, except for the seats and dialogs drawn
/// over it. Its English control, lent to the buttons column in small windows, is left out too, and so is the banner
/// strip over the top (<see cref="TableBanner"/>; the reference draws its own strip there, and
/// <see cref="BannerIsDrawnOverTheTop"/> checks it). The rectangles come from the recorded run (table_*.txt).
/// </summary>
[Collection("windows")]
public class GalleryTableTests(ITestOutputHelper output)
{
    private sealed record Rect(int X, int Y, int Width, int Height, int PreferredWidth, int PreferredHeight, RgbColor Background)
    {
        public bool Contains(int x, int y) => x >= X && y >= Y && x < X + Width && y < Y + Height;
    }

    private static Dictionary<string, List<Rect>> ReadInfo(string scene)
    {
        var result = new Dictionary<string, List<Rect>>();

        foreach (var line in File.ReadAllLines(TestData.PathOf("ui", "gallery", $"{scene}.txt")))
        {
            var fields = line.Split(' ');

            if (fields.Length < 10)
            {
                continue;
            }

            int ParseField(int index) => int.Parse(fields[index], CultureInfo.InvariantCulture);
            var rectangle = new Rect(ParseField(1), ParseField(2), ParseField(3), ParseField(4), ParseField(6), ParseField(7), new RgbColor(int.Parse(fields[9], NumberStyles.HexNumber, CultureInfo.InvariantCulture)));

            if (!result.TryGetValue(fields[0], out var list))
            {
                result[fields[0]] = list = [];
            }

            list.Add(rectangle);
        }

        return result;
    }

    /// <summary>The 23x34 stand-in for avatar n (as GalleryTable.java's).</summary>
    internal static PixelImage Avatar(int index)
    {
        const int width = 23;
        const int height = 34;
        var pixels = new int[width * height];
        var face = unchecked((int)0xff000000) | ((index * 53 + 80) & 255) << 16 | ((index * 97 + 40) & 255) << 8 | ((index * 31 + 150) & 255);

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                pixels[y * width + x] = x == 0 || y == 0 || x == width - 1 || y == height - 1 ? 0 : (x + y) % 7 == 0 ? unchecked((int)0xff000000) : face;
            }
        }

        return PixelImage.FromPixels(width, height, pixels);
    }

    private static PixelImage Logo()
    {
        const int width = 88;
        const int height = 31;
        var pixels = new int[width * height];

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                pixels[y * width + x] = x == 0 || y == 0 || x == width - 1 || y == height - 1 ? unchecked((int)0xff000080)
                    : (x / 8 + y / 8) % 2 == 0 ? unchecked((int)0xffffcc00) : unchecked((int)0xff3366cc);
            }
        }

        return PixelImage.FromPixels(width, height, pixels);
    }

    /// <summary>A started room applet with the scene's players and the stand-in avatars.</summary>
    internal static RoomTestHost NewHost(bool small)
    {
        var host = new RoomTestHost();
        host.Applet.Start();

        if (small)
        {
            host.Applet.IdProperties["games_common_smallwindows"] = "1";
        }

        var images = host.Applet.Avatars.Image;

        for (var k = 0; k < images.Length; k++)
        {
            images[k] = Avatar(k);
        }

        foreach (var name in new[] { "me", "minnesota_fats", "Sharpshooter", "cue_ball_kate" })
        {
            host.Applet.Ids[name] = new Id(name, name);
        }

        return host;
    }

    internal static Dictionary<string, string> Props(string scene) =>
        scene.Contains("training", StringComparison.Ordinal) ? new() { ["training"] = "" } : new() { ["eightBallGame"] = "", ["rd"] = "" };

    private static FakeGamesTable Build(string scene, RoomTestHost host, Dictionary<string, List<Rect>> info)
    {
        var area = info["poolArea"][0];
        var seats = info.Where(pair => pair.Key.StartsWith("seat", StringComparison.Ordinal)).OrderBy(pair => pair.Key)
            .Select(pair => new FakeGamesTable.SeatPlace(pair.Value[0].X, pair.Value[0].Y, pair.Value[0].Background)).ToArray();
        (int, int)? english = info.TryGetValue("english", out var englishRectangles) ? (englishRectangles[0].PreferredWidth, englishRectangles[0].PreferredHeight) : null;

        return new FakeGamesTable(host.Applet, 1, Props(scene), (area.PreferredWidth, area.PreferredHeight, area.Background), (area.X, area.Y), seats, english);
    }

    private static void Chat(FakeGamesTable table, RoomTestHost host)
    {
        table.LogMessage("*** minnesota_fats joined the table.", RgbColor.Blue);
        table.LogMessage("minnesota_fats: anyone for a quick game of 8-ball?", null);
        table.LogMessage("*** Sharpshooter joined the table.", RgbColor.Blue);

        foreach (var name in new[] { "minnesota_fats", "Sharpshooter", "me" })
        {
            table.Container.IdList.Add(name, host.Applet.Ids[name]);
        }
    }

    private static void Sit(FakeGamesTable table, RoomTestHost host, int seat, string name, int avatar) =>
        table.DoSit(seat, avatar, host.Applet.Ids[name]);

    private static void Act(string scene, FakeGamesTable table, RoomTestHost host)
    {
        Chat(table, host);
        var applet = host.Applet;

        switch (scene)
        {
            case "table_one":
                Sit(table, host, 0, "minnesota_fats", 3);
                break;
            case "table_both":
                Sit(table, host, 0, "minnesota_fats", 3);
                Sit(table, host, 1, "Sharpshooter", 5);
                break;
            case "table_ready":
            case "table_notready":
                Sit(table, host, 0, "me", 2);
                Sit(table, host, 1, "Sharpshooter", 5);

                if (scene == "table_ready")
                {
                    table.SitBegin[1] = true;
                    table.UpdateStatus();
                }

                break;
            case "table_host":
                table.DoChangeHost("me");
                Sit(table, host, 1, "cue_ball_kate", 1);
                break;
            case "table_training_sat":
                Sit(table, host, 0, "me", 4);
                break;
            case "table_gameover":
                _ = new GameOverDialog(table.Container, applet, new YahooLabel("minnesota_fats won the game!"), null, null);
                break;
            case "table_gameover_logo":
                _ = new GameOverDialog(table.Container, applet, new YahooLabel("Sharpshooter won the game!"), Logo(), "http://example.com/");
                break;
            case "table_abort":
                Sit(table, host, 0, "me", 2);
                _ = new AbortGameDialog(table);
                break;
            case "table_forfeit":
                Sit(table, host, 0, "me", 2);
                Sit(table, host, 1, "Sharpshooter", 5);
                _ = new ForceForfeitDialog(table, applet.LookupString(TextId.Opponent), 1);
                break;
            case "table_cancelreq":
            case "table_savereq":
            {
                Sit(table, host, 0, "me", 2);
                Sit(table, host, 1, "Sharpshooter", 5);
                byte[] body = [1, (byte)(scene == "table_savereq" ? 1 : 0)];
                table.Listener<SaveCancel>()!.HandleParseData((byte)'=', new JavaDataReader(body));

                break;
            }
            case "table_resign":
                Sit(table, host, 0, "me", 2);
                Sit(table, host, 1, "Sharpshooter", 5);
                table.ResignButton.DoEvent(new ActionEvent(table.ResignButton));
                break;
        }
    }

    [Theory]
    [InlineData("table_watch")]
    [InlineData("table_one")]
    [InlineData("table_both")]
    [InlineData("table_ready")]
    [InlineData("table_notready")]
    [InlineData("table_host")]
    [InlineData("table_training")]
    [InlineData("table_training_sat")]
    [InlineData("table_small")]
    [InlineData("table_gameover")]
    [InlineData("table_gameover_logo")]
    [InlineData("table_abort")]
    [InlineData("table_forfeit")]
    [InlineData("table_cancelreq")]
    [InlineData("table_savereq")]
    [InlineData("table_resign")]
    public void SceneMatchesBaseline(string scene)
    {
        using var expected = Rendering.Load(TestData.PathOf("ui", "gallery", $"{scene}.png"));
        Assert.True(Rendering.ColourCount(expected) > 3, "the baseline is (nearly) blank");

        var info = ReadInfo(scene);
        using var host = NewHost(scene.Contains("small", StringComparison.Ordinal));
        var table = Build(scene, host, info);
        Act(scene, table, host);

        var frame = table.Listener<TableTitle>()!.Frame!;
        frame.Container!.RequestRepaint();
        using var actual = host.Paint(frame);
        output.WriteLine($"baseline {expected.Width}x{expected.Height}, C# {actual.Width}x{actual.Height}");

        var area = info["poolArea"][0];
        var compared = info.Where(pair => pair.Key.StartsWith("seat", StringComparison.Ordinal) || pair.Key == "dialog")
            .SelectMany(pair => pair.Value).ToList();
        var english = info.GetValueOrDefault("english")?[0];

        bool Excluded(int x, int y) =>
            (area.Contains(x, y) && !compared.Any(rectangle => rectangle.Contains(x, y))) || (english is not null && english.Contains(x, y))
            || y < TableBanner.Image.Height;

        var differences = Rendering.Differences(expected, actual).Where(pixel => !Excluded(pixel.X, pixel.Y)).ToList();
        output.WriteLine($"{differences.Count} pixels differ: {Rendering.SaveComparison(expected, actual, $"gallery_{scene}")}");

        foreach (var (x, y) in differences.Take(10))
        {
            output.WriteLine($"  ({x},{y}) baseline {expected.GetPixel(x, y)} C# {actual.GetPixel(x, y)}");
        }

        Assert.Equal((expected.Width, expected.Height), (actual.Width, actual.Height));
        Assert.Empty(differences);
    }

    /// <summary>The banner is drawn at the top left of the table window, its transparent pixels showing the window's background.</summary>
    [Fact]
    public void BannerIsDrawnOverTheTop()
    {
        const string scene = "table_watch";
        var info = ReadInfo(scene);
        using var host = NewHost(small: false);
        var table = Build(scene, host, info);
        var frame = table.Listener<TableTitle>()!.Frame!;
        frame.Container!.RequestRepaint();
        using var actual = host.Paint(frame);
        var banner = TableBanner.Image;
        var background = actual.GetPixel(banner.Width + 10, banner.Height / 2);
        var differences = 0;

        for (var y = 0; y < banner.Height; y++)
        {
            for (var x = 0; x < banner.Width; x++)
            {
                var pixel = banner.GetPixel(x, y);
                var expected = (uint)(pixel >>> 24) == 0 ? (uint)background : (uint)pixel | 0xff000000;
                differences += (uint)actual.GetPixel(x, y) == expected ? 0 : 1;
            }
        }

        Assert.Equal((banner.Width, banner.Height), (394, 64));
        Assert.Equal(0, differences);
    }

    [Fact]
    public void BubblesMatchBaseline()
    {
        const string scene = "table_bubble";
        using var expected = Rendering.Load(TestData.PathOf("ui", "gallery", scene + ".png"));
        Assert.True(Rendering.ColourCount(expected) > 3, "the baseline is (nearly) blank");
        using var headless = new Headless();
        string[] texts = ["Click a 'Sit' button to join the game.", "Two lines:\nwaiting for opponent"];

        for (var k = 0; k < 4; k++)
        {
            var area = new YahooControl(260, 90);
            area.SetBackColor(k % 2 == 0 ? new RgbColor(0x2d6d2b) : new RgbColor(0x669999));
            headless.Container.Add(area, 1, 1, k % 2, k / 2);
            var bubble = new StatusBubble(k >= 2);

            if (k < 2)
            {
                bubble.SetBackColor(RgbColor.White);
                bubble.SetForeColor(RgbColor.Black);
            }

            bubble.SetText(texts[k % 2]);
            area.Add(bubble, 0, 0, true);
        }

        headless.Show();
        headless.Container.RequestRepaint();
        using var actual = headless.Snapshot();
        var differences = Rendering.Differences(expected, actual);
        output.WriteLine($"{differences.Count} pixels differ: {Rendering.SaveComparison(expected, actual, "gallery_" + scene)}");
        Assert.Equal((expected.Width, expected.Height), (actual.Width, actual.Height));
        Assert.Empty(differences);
    }
}
