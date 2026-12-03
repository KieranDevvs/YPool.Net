using System;
using System.Collections.Generic;
using System.Linq;
using SkiaSharp;
using Xunit;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>
/// List scenes (list boxes, scroll bars, header, rating squares, avatar list) built with the C# widgets, against
/// the same scenes recorded from the original applet (tools/ui-reference/GalleryLists.java), pixel for pixel.
/// </summary>
public class GalleryListsTests(ITestOutputHelper output)
{
    private static readonly RgbColor RatingRed = new(200, 48, 48);
    private static readonly RgbColor RatingOrange = new(248, 162, 96);
    private static readonly RgbColor RatingPurple = new(152, 100, 200);
    private static readonly RgbColor RatingBlue = new(96, 152, 200);
    private static readonly RgbColor RatingGray = new(160, 160, 160);
    private static readonly RgbColor RatingGreen = new(96, 152, 96);

    /// <summary>Name, rating, table ("" none), avatar, friend, admin flags (as in GalleryLists.java).</summary>
    internal static readonly (string Name, int Rating, string Table, int Avatar, bool Friend, int Admin)[] Players =
    [
        ("pool_shark77", 1854, "12", 3, false, 0),
        ("eightball_eddie", Id.Provisional, "", 0, false, 0),
        ("minnesota_fats", 2210, "7", 5, false, 0),
        ("cue_ball_kate", 1520, "12", 1, true, 0),
        ("jdoe1999", 1350, "", 2, false, 0),
        ("bankshot", 1240, "3", 4, false, 0),
        ("rackem_up", Id.Provisional, "", 6, false, 0),
        ("Sharpshooter", 1990, "7", 7, false, 0),
        ("lucky_break", 1105, "", 0, false, 1),
        ("cornerpocket", 1612, "3", 2, false, 0),
        ("zz_top_spin", 1450, "", 3, false, 0),
        ("kitchen_rail", Id.Provisional, "21", 5, true, 0),
    ];

    private static readonly string[] Chat =
    [
        "pool_shark77: anyone up for a game of 8-ball?",
        "minnesota_fats: sure, table 7 is open, come and sit down and we will rack them up",
        "cue_ball_kate: hi all",
        "jdoe1999: gg",
        "bankshot: does anybody know how to put english on the cue ball in this version of the game?",
        "rackem_up: lol",
    ];

    internal static int[] AvatarPixels(int index)
    {
        var pixels = new int[256];
        var face = unchecked((int)0xff000000) | ((index * 53 + 80) & 255) << 16 | ((index * 97 + 40) & 255) << 8 | ((index * 31 + 150) & 255);

        for (var y = 0; y < 16; y++)
        {
            for (var x = 0; x < 16; x++)
            {
                var deltaX = 2 * x - 15;
                var deltaY = 2 * y - 15;
                int pixel;

                if (deltaX * deltaX + deltaY * deltaY > 225)
                {
                    pixel = 0;
                }
                else if (deltaX * deltaX + deltaY * deltaY > 169)
                {
                    pixel = unchecked((int)0xff000000);
                }
                else if ((y == 5 || y == 6) && (x == 5 || x == 10))
                {
                    pixel = unchecked((int)0xff000000);
                }
                else if (y == 11 && x >= 5 && x <= 10)
                {
                    pixel = unchecked((int)0xff800000);
                }
                else
                {
                    pixel = face;
                }

                pixels[y * 16 + x] = pixel;
            }
        }

        return pixels;
    }

    internal static PixelImage Avatar(int index) => PixelImage.FromPixels(16, 16, AvatarPixels(index));

    internal static PixelImage[] Avatars() => [.. Enumerable.Range(0, 8).Select(Avatar)];

    private static RgbColor RatingColor(int rating) =>
        rating == Id.Provisional ? RatingGray
        : rating >= 2100 ? RatingRed
        : rating >= 1800 ? RatingOrange
        : rating >= 1500 ? RatingPurple
        : rating >= 1300 ? RatingBlue
        : rating >= 1200 ? RatingGray
        : RatingGreen;

    /// <summary>The rating sort for a rating-milestones room (reverse, no provisional colour).</summary>
    internal sealed class GalleryRatingSort : ListItemSort
    {
        public override int Compare(ListItem a, ListItem b)
        {
            var id = (Id)a.Data!;
            var otherId = (Id)b.Data!;
            var column = a.SortColumn;
            int result;

            if (column == 0)
            {
                if (a.Color != b.Color)
                {
                    result = a.Color != RgbColor.Blue ? 1 : -1;
                }
                else if (a.Rating != b.Rating)
                {
                    result = a.Rating <= b.Rating ? 1 : -1;
                }
                else
                {
                    result = string.CompareOrdinal(id.Name, otherId.Name);
                }
            }
            else
            {
                var firstRating = StringToRating(a.Cells[column]);
                var secondRating = StringToRating(b.Cells[column]);
                result = firstRating != secondRating ? (firstRating <= secondRating ? -1 : 1) : 0;
            }

            if (column == 1)
            {
                result *= -1;
            }

            if (result == 0)
            {
                if (a.Index == b.Index)
                {
                    return 0;
                }

                return a.Index <= b.Index ? -1 : 1;
            }

            return result;
        }

        public override void SetValue(ListItem item, int value, object? obj) => item.Rating = value;

        private static int StringToRating(string text) => text is "" or "provisional" ? -1 : int.Parse(text);
    }

    internal static YahooListBox PlayerList(int rows)
    {
        var result = new YahooListBox(rows, 240, 3, 0, new GalleryRatingSort(), true, true, true, Avatars());
        result.SetCell(0, "Name");
        result.SetColumnProportion(1, 0.5);
        result.SetCell(1, "Rtng");
        result.SetColumnProportion(2, 0.34999999999999998);
        result.SetCell(2, "Tbl");
        result.SetBackColor(RgbColor.White);
        result.SetForeColor(RgbColor.Black);
        result.Header.SetForeColor(RgbColor.Black);

        for (var k = 1; k < 3; k++)
        {
            result.SetColumnRightAligned(k, true);
        }

        return result;
    }

    internal static void FillPlayers(YahooListBox list)
    {
        foreach (var player in Players)
        {
            var id = new Id(player.Name, player.Name) { Avatar = player.Avatar };
            id.IdListItem = list.Add(player.Name, id);

            if (player.Friend)
            {
                list.SetColor(RgbColor.Blue, id.IdListItem);
            }

            id.Rating = player.Rating;
            list.PutRatingSquare(RatingColor(player.Rating), id.IdListItem, 0);
            id.RatingText = player.Rating != Id.Provisional ? player.Rating.ToString() : "provisional";
            list.SetCell(id.RatingText, id.IdListItem, 1);
            list.PutAvatarSquare(id.Avatar, id.IdListItem, 0);

            if (player.Table.Length > 0)
            {
                list.SetCell(player.Table, id.IdListItem, 2);
            }

            if (player.Admin != 0)
            {
                list.Update(id.IdListItem, player.Admin, null);
            }
        }
    }

    private static void FillChat(YahooListBox list)
    {
        for (var i = 0; i < Chat.Length; i++)
        {
            var line = Chat[i];
            var colon = line.IndexOf(':');
            var id = new Id(line[..colon], line[..colon]) { Avatar = i };
            list.Append(id, line[(colon + 2)..], i == 2 ? RgbColor.Blue : list.GetForeColor());
        }

        list.Append("*** kitchen_rail joined the room", new RgbColor(0x808080));
    }

    private static void Build(string scene, YahooContainer container)
    {
        if (scene.StartsWith("lists_players", StringComparison.Ordinal))
        {
            var list = PlayerList(8);
            container.Add(list, 0, 0, 4);
            FillPlayers(list);
        }
        else if (scene.StartsWith("lists_chat", StringComparison.Ordinal))
        {
            var list = new YahooListBox(6, 380, 1, -1, null, false, false, true, Avatars());
            list.SetWrapLines(true);
            container.Add(list, 0, 0, 4);
            FillChat(list);
        }
        else if (scene.StartsWith("lists_plain", StringComparison.Ordinal))
        {
            var list = new YahooListBox();
            container.Add(list, 0, 0, 4);

            foreach (var player in Players)
            {
                list.Add(player.Name);
            }
        }
        else if (scene.StartsWith("lists_avatars", StringComparison.Ordinal))
        {
            var list = new AvatarList(16 * 4);
            container.Add(list, 0, 0, 4);

            for (var i = 0; i < 8; i++)
            {
                list.Add(new YahooImage(Avatar(i)));
            }
        }
    }

    /// <summary>Sends events with explicit times, as the recording gallery does (for double clicks).</summary>
    internal sealed class Input(Headless headless)
    {
        public long When = 100000;

        public void Send(MouseEventKind kind, int x, int y)
        {
            When += 1000;
            headless.Container.DispatchEvent(new MouseEvent(headless.Container, When, kind, x, y));
        }

        public void Click(int x, int y)
        {
            Send(MouseEventKind.Down, x, y);
            Send(MouseEventKind.Up, x, y);
        }
    }

    private static int WorldLeft(YahooComponent comp, YahooContainer container) => comp.GetWorldLeft(container);

    private static int WorldTop(YahooComponent comp, YahooContainer container) => comp.GetWorldTop(container);

    private static void Act(string scene, Headless headless)
    {
        var container = headless.Container;
        var input = new Input(headless);
        var first = container.Children[0];

        if (first is YahooListBox list)
        {
            var view = list.View;
            YahooComponent canvas = view.Canvas;
            YahooComponent bar = view.VScrollBar;
            var canvasX = WorldLeft(canvas, container);
            var canvasY = WorldTop(canvas, container);
            var barX = WorldLeft(bar, container);
            var by = WorldTop(bar, container);

            switch (scene)
            {
                case "lists_players_sorted":
                    input.Click(WorldLeft(list.Header, container) + list.ColumnLeft[1] + 5, WorldTop(list.Header, container) + 4);
                    input.Click(canvasX + 20, canvasY + list.ItemHeight * 3 + 2);
                    break;
                case "lists_players_scrolled":
                    input.Click(barX + 7, by + bar.Height - 5);
                    input.Click(barX + 7, by + bar.Height - 5);
                    input.Click(canvasX + 60, canvasY + list.ItemHeight * 2 + 3);
                    input.Send(MouseEventKind.Down, barX + 7, by + bar.Height - 5);
                    break;
                case "lists_players_paged":
                    input.Click(barX + 7, by + bar.Height - 20);
                    input.Click(WorldLeft(list.Header, container) + list.ColumnLeft[2] + 5, WorldTop(list.Header, container) + 4);
                    input.Click(canvasX + 5, canvasY + canvas.Height - 3);
                    break;
                case "lists_chat_more":
                {
                    list.Append("*** Sharpshooter joined the room", new RgbColor(0x808080));
                    var id = new Id("Sharpshooter", "Sharpshooter") { Avatar = 7 };
                    list.Append(id, "hello everyone, who wants to play a rated game of nine-ball with me tonight?");

                    break;
                }
                case "lists_chat_dragged":
                {
                    var y0 = by + bar.Height - 15 - 10;
                    input.Send(MouseEventKind.Down, barX + 7, y0);
                    input.Send(MouseEventKind.Drag, barX + 7, y0 - 15);
                    input.Send(MouseEventKind.Drag, barX + 7, y0 - 80);
                    input.Send(MouseEventKind.Up, barX + 7, y0 - 80);
                    list.Append("rackem_up: still there?");

                    break;
                }
                case "lists_plain_selected":
                {
                    input.Click(barX + 7, by + bar.Height - 5);
                    input.Click(barX + 7, by + bar.Height - 5);
                    input.Click(canvasX + 5, canvasY + list.ItemHeight + 2);

                    var y3 = canvasY + list.ItemHeight * 3 + 2;
                    input.Send(MouseEventKind.Down, canvasX + 5, y3);
                    input.When -= 700;
                    input.Send(MouseEventKind.Up, canvasX + 5, y3);
                    input.When -= 900;
                    input.Send(MouseEventKind.Down, canvasX + 5, y3);
                    input.Send(MouseEventKind.Up, canvasX + 5, y3);

                    break;
                }
            }
        }
        else if (first is AvatarList avatars)
        {
            var inner = (ComponentList)avatars.Children[3];
            YahooComponent bar = inner.VScrollBar;
            var barX = WorldLeft(bar, container);
            var by = WorldTop(bar, container);
            var canvasX = WorldLeft(inner.Canvas, container);
            var canvasY = WorldTop(inner.Canvas, container);

            if (scene == "lists_avatars_selected")
            {
                input.Click(canvasX + 5, canvasY + 16 * 2 + 4);
                input.Click(barX + 7, by + bar.Height - 18);
                input.Click(canvasX + 8, canvasY + 16 * 3 + 8);
            }
        }

        container.RequestRepaint();
    }

    /// <summary>Distinct colours in a bitmap (guards against comparing two blank scenes).</summary>
    private static int ColourCount(SKBitmap bitmap)
    {
        var colours = new HashSet<uint>();

        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                colours.Add((uint)bitmap.GetPixel(x, y));
            }
        }

        return colours.Count;
    }

    [Theory]
    [InlineData("lists_players")]
    [InlineData("lists_players_sorted")]
    [InlineData("lists_players_scrolled")]
    [InlineData("lists_players_paged")]
    [InlineData("lists_chat")]
    [InlineData("lists_chat_more")]
    [InlineData("lists_chat_dragged")]
    [InlineData("lists_plain")]
    [InlineData("lists_plain_selected")]
    [InlineData("lists_avatars")]
    [InlineData("lists_avatars_selected")]
    public void SceneMatchesBaseline(string scene)
    {
        using var expected = Rendering.Load(TestData.PathOf("ui", "gallery", $"{scene}.png"));
        Assert.True(ColourCount(expected) > 3, "the baseline is (nearly) blank");

        using var headless = new Headless();
        Build(scene, headless.Container);
        headless.Show();
        Act(scene, headless);

        using var actual = headless.Snapshot();
        output.WriteLine($"baseline {expected.Width}x{expected.Height}, C# {actual.Width}x{actual.Height}");
        var differences = Rendering.Differences(expected, actual);
        output.WriteLine($"{differences.Count} pixels differ: {Rendering.SaveComparison(expected, actual, $"gallery_{scene}")}");

        Assert.Equal((expected.Width, expected.Height), (actual.Width, actual.Height));
        Assert.Empty(differences);
    }
}
