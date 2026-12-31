using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SkiaSharp;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Table;
using YPool.Client.Toolkit;
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>
/// Table window scenes (the whole window content of a pool table: buttons column, seats, status line, chat, player
/// list; the table dialogs), on the real server, against the original applet's table window
/// (tools/ui-reference/GalleryTable.java), pixel for pixel. The reference has a placeholder of the same size for the pool area;
/// its rectangle is left out of the comparison, except for the seats and dialogs drawn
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

    private const string Me = "me";
    private const string Fats = "minnesota_fats";
    private const string Sharpshooter = "Sharpshooter";
    private const string Kate = "cue_ball_kate";

    /// <summary>The scene's players, each with the avatar they have there.</summary>
    private static readonly Dictionary<string, byte> Avatars = new() { [Me] = 2, [Fats] = 3, [Sharpshooter] = 5, [Kate] = 1 };

    /// <summary>The table of the scene, as it was set up on the server.</summary>
    private static SimulatedTable Play(string scene, SimulatedRoom room)
    {
        foreach (var (name, avatar) in Avatars)
        {
            room.Database.Add(name, account =>
            {
                account.Token = name;
                account.Avatar = scene == "table_training_sat" ? (byte)4 : avatar;
            });
        }

        var isTraining = scene.Contains("training", StringComparison.Ordinal) || scene == "table_resign";
        var options = new TableOptions { Rated = !isTraining, Training = isTraining };
        // The original's page had help, and the button for it.
        var me = room.Enter(Me, null, ("intl_host", "help.example"));

        if (scene == "table_small")
        {
            me.IdProperties["games_common_smallwindows"] = "1";
        }

        for (var index = 0; index < me.Avatars.Image.Length; index++)
        {
            me.Avatars.Image[index] = Avatar(index);
        }

        var isMine = scene is "table_host" or "table_resign";
        var table = new SimulatedTable(room, options, isMine ? me : room.Enter(Fats));

        if (!isMine)
        {
            table.Come(me);
        }

        return table;
    }

    private static void Act(string scene, SimulatedRoom room, SimulatedTable table)
    {
        var window = table.WindowOf(Me);

        switch (scene)
        {
            case "table_one":
                table.Sit(0, Fats);
                break;
            case "table_both":
                table.Sit(0, Fats);
                table.Sit(1, Sharpshooter);
                break;
            case "table_ready":
            case "table_notready":
                table.Sit(0, Me);
                table.Sit(1, Sharpshooter);

                if (scene == "table_ready")
                {
                    Pointer.Click(table.WindowOf(Sharpshooter).StartGameButton);
                    room.RunUntil(() => window.Client.SitBegin[1], "the other press");
                }

                break;
            case "table_host":
                table.Sit(1, Kate);
                break;
            case "table_training_sat":
                table.Sit(0, Me);
                break;
            case "table_gameover":
                _ = new GameOverDialog(window.Container!, window.Applet, new YahooLabel("minnesota_fats won the game!"), null, null);
                break;
            case "table_gameover_logo":
                _ = new GameOverDialog(window.Container!, window.Applet, new YahooLabel("Sharpshooter won the game!"), Logo(), "http://example.com/");
                break;
            case "table_abort":
                StartGame(table);
                Pointer.Click(window.QuitButton);
                break;
            case "table_forfeit":
                StartGame(table, breaker: 1);
                var other = table.WindowOf(Sharpshooter);
                Pointer.Click(other.StandButton);
                Pointer.Click(other.Questions.LeaveQuestion!.NeverMindButton);
                room.Connections[^1].End();
                room.RunUntil(() => window.Client.Seats[1] is null, "the opponent is gone");
                room.Wait(181);
                break;
            case "table_cancelreq":
                StartGame(table);
                table.WindowOf(Sharpshooter).RequestCancel(toLeave: false);
                break;
            case "table_resign":
                table.Sit(0, Me);
                table.Start();
                Pointer.Click(window.ResignButton);
                break;
        }

        room.RunFor(200);
    }

    private static void StartGame(SimulatedTable table, int? breaker = null)
    {
        table.Sit(0, Me);
        table.Sit(1, Sharpshooter);
        table.Start(breaker);
    }

    /// <summary>The chat and the list of players that the recorded scenes have, and the sound off.</summary>
    private static void Dress(PoolTableWindow window, string scene)
    {
        window.SoundCheckBox.SetChecked(false);
        var container = window.Container!;
        container.IdList.Clear();

        var host = window.Applet.LookupString(TextId.YouAreHost);
        Assert.Equal(window.IsHost, container.ChatList.Items.Any(item => item.Cells[0].Contains("You are host", StringComparison.Ordinal)));

        container.ChatList.Clear();
        window.LogMessage("*** minnesota_fats joined the table.", RgbColor.Blue);
        window.LogMessage("minnesota_fats: anyone for a quick game of 8-ball?", null);
        window.LogMessage("*** Sharpshooter joined the table.", RgbColor.Blue);

        if (scene == "table_host")
        {
            window.LogMessage(host, RgbColor.Blue);
        }

        foreach (var name in new[] { Fats, Sharpshooter, Me })
        {
            container.IdList.Add(name, new Id(name, name));
        }
    }

    private static SKBitmap Paint(YahooFrame frame)
    {
        frame.Container!.RequestRepaint();
        using var image = frame.Surface.Paint()!;
        var bitmap = new SKBitmap(new SKImageInfo(image.Width, image.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        image.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0);

        return bitmap;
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
    [InlineData("table_resign")]
    public void SceneMatchesBaseline(string scene)
    {
        using var expected = Rendering.Load(TestData.PathOf("ui", "gallery", $"{scene}.png"));
        Assert.True(Rendering.ColourCount(expected) > 3, "the baseline is (nearly) blank");

        var info = ReadInfo(scene);
        using var room = new SimulatedRoom();
        var table = Play(scene, room);
        Act(scene, room, table);
        var window = table.WindowOf(Me);
        Dress(window, scene);
        room.RunFor(200);
        using var actual = Paint(((TableTitle)window.Shell).Frame!);
        output.WriteLine($"baseline {expected.Width}x{expected.Height}, C# {actual.Width}x{actual.Height}");

        var area = info["poolArea"][0];
        var compared = info.Where(pair => pair.Key.StartsWith("seat", StringComparison.Ordinal) || pair.Key == "dialog")
            .SelectMany(pair => pair.Value).ToList();
        var english = info.GetValueOrDefault("english")?[0];

        // A question over the table is asked in a real game, which the reference's tables had none of: only the question is compared.
        var isQuestion = scene is "table_abort" or "table_forfeit" or "table_cancelreq" or "table_resign";

        // Under the table: the line that now says who is ready to start.
        bool InStatusLine(int x, int y) => scene == "table_ready" && x >= area.X && y >= area.Y + area.Height && y < area.Y + area.Height + 18;

        bool Excluded(int x, int y) => isQuestion
            ? !info["dialog"][0].Contains(x, y)
            : (area.Contains(x, y) && !compared.Any(rectangle => rectangle.Contains(x, y))) || (english is not null && english.Contains(x, y))
                || InStatusLine(x, y) || y < TableBanner.Image.Height;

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
        using var room = new SimulatedRoom();
        var table = Play("table_watch", room);
        using var actual = Paint(((TableTitle)table.WindowOf(Me).Shell).Frame!);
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
