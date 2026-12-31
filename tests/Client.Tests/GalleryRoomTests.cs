using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using SkiaSharp;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Room;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;
using YPool.Common.Pool.Kernel;
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>
/// Room scenes (the table list, the Game Options dialog, the invite / boot frame) built with the C# classes
/// around a started <see cref="RoomApplet"/>, against the same scenes recorded from the original applet
/// (tools/ui-reference/GalleryRoom.java), pixel for pixel; and the table list's and the dialog's behaviour.
/// </summary>
[Collection("windows")] // RoomTestHost sets YahooFrame.WindowSystem
public class GalleryRoomTests(ITestOutputHelper output)
{
    private static readonly RgbColor RatingRed = new(200, 48, 48);
    private static readonly RgbColor RatingPurple = new(152, 100, 200);

    /// <summary>
    /// A room that nobody has entered, whose list offers the seats and the watching as for a player who is at no table and not invited
    /// to any.
    /// </summary>
    private sealed class OfferingApplet(IReadOnlyDictionary<string, string> parameters, HttpClient http) : RoomApplet(parameters, http)
    {
        public override bool IsConnected => true;

        public override bool MayWatch(RoomTable table) => table.Info.Privacy != TablePrivacy.Private;

        public override bool MayPlay(RoomTable table, int seat) => table.Info.Privacy == TablePrivacy.Public;
    }

    /// <summary>The tables of the table-list scenes (as GalleryRoom.java builds them).</summary>
    private sealed class TableScene
    {
        public required TableList List;
        public RoomTable Table1 = null!;
        public RoomTable Table3 = null!;
        public RoomTable Table5 = null!;
        public RoomTable Table7 = null!;
        public RoomTable Table9 = null!;
        public RoomTable Table12 = null!;
        public RoomTable Table14 = null!;
        public Id Kate = null!;
        public Id Fats = null!;
    }

    private static RoomTable NewTable(RoomApplet applet, TableList list, int number, TableSettings settings, string description = "")
    {
        var table = new RoomTable(applet, new TableInfo(number, number, settings, description));
        applet.Tables[number] = table;
        list.Add(table);

        return table;
    }

    private static TableSettings Game(GameKind kind, bool rated = false, int timer = 0) => new(kind, Training: false, rated, timer, Forfeits: true);

    /// <summary>What the room does when a player joins a table, then sits (seat -1: watches).</summary>
    private static void Join(TableList list, RoomTable table, Id id, int seat)
    {
        id.Tables.Add(table);
        table.Ids.Add(id);

        if (seat != -1)
        {
            table.Sit[seat] = id;
        }

        list.Follow(table);
    }

    /// <summary>What the room does when a player stands up.</summary>
    private static void Stand(TableList list, RoomTable table, int seat)
    {
        table.Sit[seat] = null;
        list.Follow(table);
    }

    private static void SetPrivacy(TableList list, RoomTable table, TablePrivacy privacy)
    {
        table.Info.State = table.Info.State with { Privacy = privacy };
        list.Follow(table);
    }

    private static Id NewId(string name) => new(name, name);

    private static TableScene BuildTables(RoomApplet applet, YahooContainer container)
    {
        var box = new YahooControl(500, 280);
        container.Add(box, 0, 0, 4);

        var list = new TableList(applet, applet.LookupString(TextId.Watch), applet.LookupString(TextId.WhoIsWatching));
        box.Add(list, 1, 1, 0, 0, true);

        var scene = new TableScene { List = list };
        scene.Table1 = NewTable(applet, list, 1, Game(GameKind.EightBall));
        scene.Table3 = NewTable(applet, list, 3, Game(GameKind.EightBall, rated: true));
        scene.Table5 = NewTable(applet, list, 5, Game(GameKind.EightBall, rated: true, timer: 30));
        scene.Table7 = NewTable(applet, list, 7, new TableOptions { Training = true }.ToSettings());
        scene.Table9 = NewTable(applet, list, 9, Game(GameKind.NineBall, rated: true, timer: 20), "Good players only please");
        scene.Table12 = NewTable(applet, list, 12, Game(GameKind.EightBall));
        scene.Table14 = NewTable(applet, list, 14, Game(GameKind.NineBall));

        Join(list, scene.Table3, NewId("pool_shark77"), 0);
        scene.Fats = NewId("minnesota_fats");
        Join(list, scene.Table5, scene.Fats, 0);
        Join(list, scene.Table5, NewId("Sharpshooter"), 1);
        scene.Kate = NewId("cue_ball_kate");
        Join(list, scene.Table5, scene.Kate, -1);
        Join(list, scene.Table5, NewId("jdoe1999"), -1);
        Join(list, scene.Table5, NewId("bankshot"), -1);
        Join(list, scene.Table7, NewId("lucky_break"), 0);
        Join(list, scene.Table9, NewId("kitchen_rail"), 1);
        Join(list, scene.Table9, NewId("rackem_up"), -1);

        Join(list, scene.Table12, NewId("zz_top_spin"), 0);
        Join(list, scene.Table12, NewId("eightball_eddie_the_great"), 1);
        SetPrivacy(list, scene.Table12, TablePrivacy.Protected);
        Join(list, scene.Table14, NewId("cornerpocket"), 0);
        SetPrivacy(list, scene.Table14, TablePrivacy.Private);

        list.NotifyRatingColor(scene.Fats, RatingRed);

        return scene;
    }

    private static PoolTableCreatorDialog BuildOptions(RoomApplet applet, YahooContainer container)
    {
        container.Add(new YahooComponent(380, 320), 0, 0, 0);

        return new PoolTableCreatorDialog(applet, container);
    }

    private static readonly string[] IdFrameNames = ["pool_shark77", "minnesota_fats", "cue_ball_kate", "jdoe1999", "bankshot"];

    private static IdFrame BuildIdFrame(RoomApplet applet)
    {
        var list = new YahooListBox();
        var frame = new IdFrame(applet, applet.Processor, applet, list, applet.LookupString(TextId.BootTitle), false);

        foreach (var name in IdFrameNames)
        {
            list.Add(name, NewId(name));
        }

        return frame;
    }

    /// <summary>Sends events with explicit times, as the recording gallery does.</summary>
    private sealed class Input(YahooContainer container)
    {
        private long _when = 100000;

        public void Send(MouseEventKind kind, int x, int y)
        {
            _when += 1000;
            container.DispatchEvent(new MouseEvent(container, _when, kind, x, y));
        }

        public void Click(int x, int y)
        {
            Send(MouseEventKind.Down, x, y);
            Send(MouseEventKind.Up, x, y);
        }

        public void Click(YahooComponent comp) => Click(comp.GetWorldLeft(container) + 5, comp.GetWorldTop(container) + 5);
    }

    /// <summary>The y of a table's first seat row in the container.</summary>
    private static int TableY(TableList list, YahooContainer container, RoomTable table) => list.Canvas.GetWorldTop(container) + table.ListTop - list.ScrollTop;

    private static void ActTables(string scene, RoomApplet applet, TableScene tableScene, YahooContainer container)
    {
        var input = new Input(container);
        var list = tableScene.List;
        var canvasX = list.Canvas.GetWorldLeft(container);

        switch (scene)
        {
            case "room_tables_join_pressed":
                input.Send(MouseEventKind.Down, canvasX + 72 + 78 + 20, TableY(list, container, tableScene.Table3) + 5);
                break;
            case "room_tables_name_pressed":
                input.Send(MouseEventKind.Down, canvasX + 72 + 20, TableY(list, container, tableScene.Table5) + 5);
                break;
            case "room_tables_watch_pressed":
                input.Send(MouseEventKind.Down, canvasX + 40, TableY(list, container, tableScene.Table9) + 5);
                break;
            case "room_tables_changed":
            {
                var sharp = tableScene.Table5.Sit[1]!;
                Stand(list, tableScene.Table5, 1);
                tableScene.Table5.Ids.Remove(sharp);
                list.Follow(tableScene.Table5);
                // Its number was free again, and another table took it.
                list.NotifyClose(tableScene.Table1);
                tableScene.Table1 = NewTable(applet, list, 1, Game(GameKind.NineBall, rated: true), "Beginners welcome");
                SetPrivacy(list, tableScene.Table12, TablePrivacy.Public);
                list.NotifyClose(tableScene.Table7);
                list.NotifyRatingColor(tableScene.Kate, RatingPurple);
                input.Click(canvasX + 40, TableY(list, container, tableScene.Table1) + 5);

                break;
            }
        }

        container.RequestRepaint();
    }

    private static void ActOptions(string scene, PoolTableCreatorDialog dialog, YahooContainer container)
    {
        var input = new Input(container);

        if (scene == "room_options_9ball_timer")
        {
            input.Click(dialog.NineBallGameCheckBox);
            input.Click(dialog.TimerCheckBox);
        }
        else if (scene == "room_options_training")
        {
            input.Click(dialog.NineBallTrainingCheckBox);
        }

        container.RequestRepaint();
    }

    /// <param name="scene">The gallery scene: the screenshot recorded from the original applet to compare with.</param>
    /// <param name="actual">What the C# client drew.</param>
    /// <param name="tolerated">
    /// Rows (y from, y to exclusive) where some differing pixels are expected, and how many at most: the table
    /// list's 8-point options lines, whose small glyphs (lowercase r, some capitals) FreeType hints differently
    /// from the original's scaler (the drawing layer matches the original's text exactly at the toolkit's usual 12-13
    /// points).
    /// </param>
    /// <param name="maxTolerated">How many differing pixels the <paramref name="tolerated"/> rows may have.</param>
    private void Compare(string scene, SKBitmap actual, List<(int From, int To)>? tolerated = null, int maxTolerated = 0)
    {
        using var expected = Rendering.Load(TestData.PathOf("ui", "gallery", $"{scene}.png"));
        Assert.True(Rendering.ColourCount(expected) > 3, "the baseline is (nearly) blank");
        output.WriteLine($"baseline {expected.Width}x{expected.Height}, C# {actual.Width}x{actual.Height}");

        var differences = Rendering.Differences(expected, actual);
        output.WriteLine($"{differences.Count} pixels differ: {Rendering.SaveComparison(expected, actual, $"gallery_{scene}")}");
        Assert.Equal((expected.Width, expected.Height), (actual.Width, actual.Height));

        tolerated ??= [];
        var inBands = differences.Where(pixel => tolerated.Any(band => pixel.Y >= band.From && pixel.Y < band.To)).ToList();
        Assert.Empty(differences.Except(inBands));
        Assert.True(inBands.Count <= maxTolerated, $"{inBands.Count} differing pixels in the options lines (at most {maxTolerated})");
    }

    /// <summary>The visible tables' options lines, as rows of the container.</summary>
    private static List<(int From, int To)> OptionsLines(TableList list, YahooContainer container) =>
        [.. list.Tables.Select(table =>
        {
            var y = TableY(list, container, table) + table.ListRows * list.RowHeight;
            return (y, TableY(list, container, table) + table.ListHeight - 1);
        })];

    /// <summary>
    /// The picture without the two things the list tells now and did not in the reference: which game a practice table plays, on a line of
    /// its own, so that all below it lies lower; and that a full table is protected.
    /// </summary>
    /// <returns>The picture, and where the options lines are in it.</returns>
    private static (SKBitmap Picture, List<(int From, int To)> Lines) AsBefore(string scene, SKBitmap picture, TableScene tables, YahooContainer container)
    {
        var list = tables.List;
        var lines = OptionsLines(list, container);
        var alike = picture.Copy();

        if (!list.Tables.Contains(tables.Table7))
        {
            return (alike, lines);
        }

        using var canvas = new SKCanvas(alike);
        using var expected = Rendering.Load(TestData.PathOf("ui", "gallery", $"{scene}.png"));
        var left = list.Canvas.GetWorldLeft(container);
        var right = left + list.Canvas.Width;
        var practice = TableY(list, container, tables.Table7);
        var lineBottom = practice + list.RowHeight - 1;
        var added = tables.Table7.ListHeight - list.RowHeight - 1;

        void Move(SKBitmap from, SKRectI what, int y)
        {
            using var part = new SKBitmap();
            Assert.True(from.ExtractSubset(part, what));
            canvas.DrawBitmap(part, what.Left, y);
        }

        // The line is taken out, and the practice table's number, which is in the middle of its block, is left out.
        Move(picture, new SKRectI(left, lineBottom + added, right, picture.Height - 1), lineBottom);
        Move(expected, new SKRectI(left + 1, practice, left + 32, lineBottom), practice);

        if (tables.Table12.Info.Privacy == TablePrivacy.Protected)
        {
            Assert.EndsWith(tables.Table12.OptionsText, list.OptionsOf(tables.Table12));
            Assert.StartsWith("protected.", list.OptionsOf(tables.Table12));
            var top = TableY(list, container, tables.Table12) - added + list.RowHeight;
            Move(expected, new SKRectI(left + 34, top, right - 2, top + added - 1), top);
        }

        return (alike, [.. lines.Select(line => line.From > practice ? (line.From - added, line.To - added) : line)]);
    }

    private static RoomTestHost StartedHost()
    {
        var host = new RoomTestHost(create: (parameters, http) => new OfferingApplet(parameters, http));
        host.Applet.Start();

        return host;
    }

    [Theory]
    [InlineData("room_tables")]
    [InlineData("room_tables_join_pressed")]
    [InlineData("room_tables_name_pressed")]
    [InlineData("room_tables_watch_pressed")]
    [InlineData("room_tables_changed")]
    [InlineData("room_options")]
    [InlineData("room_options_9ball_timer")]
    [InlineData("room_options_training")]
    public void SceneMatchesBaseline(string scene)
    {
        using var host = StartedHost();
        using var headless = new Headless();

        if (scene.StartsWith("room_tables", StringComparison.Ordinal))
        {
            var tableScene = BuildTables(host.Applet, headless.Container);
            headless.Show();
            ActTables(scene, host.Applet, tableScene, headless.Container);
            using var shot = headless.Snapshot();
            var (alike, lines) = AsBefore(scene, shot, tableScene, headless.Container);

            using (alike)
            {
                Compare(scene, alike, lines, 100);
            }

            return;
        }
        else
        {
            var dialog = BuildOptions(host.Applet, headless.Container);
            headless.Show();
            ActOptions(scene, dialog, headless.Container);
        }

        using var actual = headless.Snapshot();
        Compare(scene, actual);
    }

    [Theory]
    [InlineData("room_idframe")]
    [InlineData("room_idframe_selected")]
    public void IdFrameMatchesBaseline(string scene)
    {
        using var host = StartedHost();
        var frame = BuildIdFrame(host.Applet);
        frame.SetLocation(0, 0);
        frame.SetVisible(true);
        Assert.Contains(frame, host.Windows.VisibleFrames);

        if (scene == "room_idframe_selected")
        {
            var container = frame.Container!;
            var input = new Input(container);
            YahooComponent canvas = frame.List.View.Canvas;
            input.Click(canvas.GetWorldLeft(container) + 5, canvas.GetWorldTop(container) + frame.List.ItemHeight * 2 + 2);
            Assert.Equal("cue_ball_kate", frame.NameBox.GetText());
            container.RequestRepaint();
        }

        using var actual = host.Paint(frame);
        Compare(scene, actual);
    }

    // ---------------------------------------------------------------- behaviour

    private static (RoomTestHost Host, Headless H, TableScene S) TablesShown()
    {
        var host = StartedHost();
        var headless = new Headless();
        var tableScene = BuildTables(host.Applet, headless.Container);
        headless.Show();

        return (host, headless, tableScene);
    }

    [Fact]
    public void TablesAreOrderedOpenFirstThenByNumber()
    {
        var (host, headless, tableScene) = TablesShown();

        using (host)
        using (headless)
        {
            // Open public tables (free seats) first, then full or protected ones, then private ones.
            Assert.Equal([1, 3, 9, 5, 7, 12, 14], tableScene.List.Tables.Select(table => table.Number));
            Assert.Equal(1, tableScene.Table1.ListTop);
            Assert.Equal([2, 2, 2, 1, 1, 1, 0], tableScene.List.Tables.Select(table => table.ListGroup));
        }
    }

    [Fact]
    public void ClickingJoinWatchAndNamesSendsTheRightEvents()
    {
        var (host, headless, tableScene) = TablesShown();

        using (host)
        using (headless)
        {
            var container = headless.Container;
            var input = new Input(container);
            var list = tableScene.List;
            var canvasX = list.Canvas.GetWorldLeft(container);

            // JOIN on table 3's free seat (seat 1).
            input.Click(canvasX + 72 + 78 + 20, TableY(list, container, tableScene.Table3) + 5);
            var uiEvent = Assert.Single(headless.Unhandled.OfType<ActionEvent>());
            Assert.Same(list, uiEvent.Target);
            Assert.Equal(new TableListAction(tableScene.Table3, 1), uiEvent.Argument);
            headless.Unhandled.Clear();

            // Watch on table 5.
            input.Click(canvasX + 40, TableY(list, container, tableScene.Table5) + 5);
            uiEvent = Assert.Single(headless.Unhandled.OfType<ActionEvent>());
            Assert.Equal(new TableListAction(tableScene.Table5, -1), uiEvent.Argument);
            headless.Unhandled.Clear();

            // A seated player's name: a list-select event with the name.
            input.Click(canvasX + 72 + 78 + 20, TableY(list, container, tableScene.Table5) + 5);
            var select = Assert.Single(headless.Unhandled.OfType<ListSelectEvent>());
            Assert.Equal("Sharpshooter", select.Argument);
            Assert.DoesNotContain(headless.Unhandled, x => x is ActionEvent);
            headless.Unhandled.Clear();

            // Watch on a protected table is allowed; Watch on a private one, JOIN on a protected one: nothing.
            input.Click(canvasX + 40, TableY(list, container, tableScene.Table12) + 5);
            Assert.Equal(new TableListAction(tableScene.Table12, -1), Assert.Single(headless.Unhandled.OfType<ActionEvent>()).Argument);
            headless.Unhandled.Clear();
            input.Click(canvasX + 40, TableY(list, container, tableScene.Table14) + 5);
            input.Click(canvasX + 72 + 78 + 20, TableY(list, container, tableScene.Table14) + 5);
            Assert.DoesNotContain(headless.Unhandled, x => x is ActionEvent or ListSelectEvent);

            // Pressing on one cell and releasing on another does nothing; a training table has one seat.
            input.Send(MouseEventKind.Down, canvasX + 72 + 20, TableY(list, container, tableScene.Table1) + 5);
            input.Send(MouseEventKind.Up, canvasX + 72 + 78 + 20, TableY(list, container, tableScene.Table1) + 5);
            input.Click(canvasX + 72 + 78 + 20, TableY(list, container, tableScene.Table7) + 5);
            Assert.DoesNotContain(headless.Unhandled, x => x is ActionEvent or ListSelectEvent);
        }
    }

    [Fact]
    public void TheRoomTakesTheTableListsEvents()
    {
        using var host = StartedHost();
        var applet = host.Applet;
        var list = applet.TableList;
        var table = new RoomTable(applet, new TableInfo(4, 4, Game(GameKind.EightBall), ""));
        var action = new TableListAction(table, 0);
        // Not connected, so joining and sitting send nothing; the room only has to take the events.
        Assert.True(applet.HandleEvent(new ActionEvent(list, action)));
        Assert.False(applet.HandleEvent(new ActionEvent(new TableList(applet, "Watch", "Who"), action)));
    }

    [Fact]
    public void SittingAndStandingRecountFreeSeatsAndReorder()
    {
        var (host, headless, tableScene) = TablesShown();

        using (host)
        using (headless)
        {
            var newcomer = NewId("newcomer");
            Join(tableScene.List, tableScene.Table1, newcomer, 0);
            Assert.Equal([1, 3, 9, 5, 7, 12, 14], tableScene.List.Tables.Select(table => table.Number));
            Join(tableScene.List, tableScene.Table1, NewId("other"), 1);
            // Full: moves down among the full tables (by number).
            Assert.Equal([3, 9, 1, 5, 7, 12, 14], tableScene.List.Tables.Select(table => table.Number));
            Stand(tableScene.List, tableScene.Table1, 1);
            Assert.Equal([1, 3, 9, 5, 7, 12, 14], tableScene.List.Tables.Select(table => table.Number));
            tableScene.List.NotifyClose(tableScene.Table9);
            Assert.Equal([1, 3, 5, 7, 12, 14], tableScene.List.Tables.Select(table => table.Number));
            tableScene.List.ClearAll();
            Assert.Empty(tableScene.List.Tables);
            Assert.Equal(0, tableScene.List.ContentHeight);
        }
    }

    // ---------------------------------------------------------------- Game Options

    /// <summary>The combinations of GalleryRoom.java's room_properties: clicks, timer text, description.</summary>
    private static readonly Dictionary<string, (Func<PoolTableCreatorDialog, YahooComponent>[] Clicks, string? Timer, string? Description)> Combos = new()
    {
        ["default"] = ([], null, null),
        ["nineball_timer"] = ([dialog => dialog.NineBallGameCheckBox, dialog => dialog.TimerCheckBox], null, null),
        ["eightball_timer45"] = ([dialog => dialog.TimerCheckBox], "45", null),
        ["eightball_training"] = ([dialog => dialog.TrainingCheckBox], null, null),
        ["nineball_training"] = ([dialog => dialog.NineBallTrainingCheckBox], null, null),
        ["eightball_unrated_noff_desc"] = ([dialog => dialog.RatedCheckBox, dialog => dialog.ForceForfeitCheckBox], null, "  friendly game  "),
        ["nineball_all"] = ([dialog => dialog.NineBallGameCheckBox, dialog => dialog.TimerCheckBox, dialog => dialog.ForceForfeitCheckBox], "15", "Good players only"),
        ["training_then_eightball"] = ([dialog => dialog.TrainingCheckBox, dialog => dialog.EightBallGameCheckBox, dialog => dialog.TimerCheckBox], "7", null),
    };

    /// <summary>The settings that the original's property table for each combination says (from GalleryRoom.java).</summary>
    private static (TableSettings Settings, string Description) ExpectedOf(string combo)
    {
        var line = File.ReadLines(TestData.PathOf("ui", "gallery", "room_properties.txt")).Single(candidate => candidate.StartsWith($"{combo}\t", StringComparison.Ordinal));
        var properties = line.Split('\t').Skip(1).Select(entry => entry.Split('=', 2)).ToDictionary(entry => entry[0], entry => entry[1]);

        return (new TableSettings(
            properties.ContainsKey("nineBallGame") ? GameKind.NineBall : GameKind.EightBall,
            properties.ContainsKey("training"),
            properties.ContainsKey("rd"),
            properties.TryGetValue("timer", out var timer) ? int.Parse(timer, CultureInfo.InvariantCulture) : 0,
            Forfeits: !properties.ContainsKey("ff")), properties.GetValueOrDefault("dc", ""));
    }

    public static TheoryData<string> ComboNames => [.. Combos.Keys];

    [Theory]
    [MemberData(nameof(ComboNames))]
    public void GameOptionsAskForTheTableThatTheOriginalAskedFor(string combo)
    {
        using var host = StartedHost();
        using var headless = new Headless();
        var dialog = BuildOptions(host.Applet, headless.Container);
        headless.Show();
        var input = new Input(headless.Container);
        var (clicks, timer, description) = Combos[combo];

        foreach (var control in clicks)
        {
            input.Click(control(dialog));
        }

        if (timer is not null)
        {
            dialog.TimerTextBox.SetText(timer);
        }

        if (description is not null)
        {
            dialog.Description.TextBox.SetText(description);
        }

        input.Click(dialog.StartButton);

        var expected = ExpectedOf(combo);
        Assert.NotNull(dialog.Options);
        Assert.DoesNotContain(dialog, headless.Container.Children);
        Assert.Equal(expected, (dialog.Options.ToSettings(), dialog.Options.Description ?? ""));
    }

    /// <summary>
    /// The original opened an untimed table where the shot timer couldn't be read, and one that nobody could play at with a second a shot.
    /// Now the player is told, and may put it right.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("4")]
    [InlineData("100")]
    [InlineData("99999999999")]
    public void AShotTimerThatCannotBeIsNotTaken(string timer)
    {
        using var host = StartedHost();
        using var headless = new Headless();
        var dialog = BuildOptions(host.Applet, headless.Container);
        headless.Show();
        var input = new Input(headless.Container);
        input.Click(dialog.TimerCheckBox);
        dialog.TimerTextBox.SetText(timer);

        input.Click(dialog.StartButton);

        Assert.Null(dialog.Options);
        Assert.Contains(dialog, headless.Container.Children);
        Assert.Contains("5 to 99", Pointer.Text(headless.Container));

        headless.Container.RequestRepaint();
        using var shown = headless.Snapshot();
        Pointer.Click(Pointer.Button(Pointer.Find<OkDialog>(headless.Container).Single(), "OK"));
        dialog.TimerTextBox.SetText("5");
        input.Click(dialog.StartButton);

        Assert.Equal(5, dialog.Options!.TimerSeconds);
        Assert.DoesNotContain(dialog, headless.Container.Children);
    }

    [Fact]
    public void GameOptionsMapToTableOptions()
    {
        using var host = StartedHost();
        using var headless = new Headless();
        var dialog = BuildOptions(host.Applet, headless.Container);
        headless.Show();
        var input = new Input(headless.Container);

        input.Click(dialog.NineBallGameCheckBox);
        input.Click(dialog.TimerCheckBox);
        dialog.TimerTextBox.SetText("25");
        dialog.Description.TextBox.SetText(" Hi ");
        input.Click(dialog.StartButton);

        var options = dialog.Options!;
        Assert.True(options.Rated);
        Assert.True(options.NineBall);
        Assert.False(options.Training);
        Assert.True(options.AllowForceForfeit);
        Assert.Equal(25, options.TimerSeconds);
        Assert.Equal("Hi", options.Description);
    }

    [Fact]
    public void PracticeHidesTheGameOptionsAndClearsRated()
    {
        using var host = StartedHost();
        using var headless = new Headless();
        var dialog = BuildOptions(host.Applet, headless.Container);
        headless.Show();
        var input = new Input(headless.Container);

        Assert.True(dialog.RatedCheckBox.IsChecked);
        Assert.True(dialog.EightBallGameCheckBox.IsChecked);

        input.Click(dialog.TrainingCheckBox);
        Assert.False(dialog.RatedCheckBox.IsChecked);
        Assert.False(dialog.EightBallGameCheckBox.IsChecked);
        Assert.True(dialog.TrainingCheckBox.IsChecked);
    }

    [Fact]
    public void CancelClosesTheDialogWithoutATable()
    {
        using var host = StartedHost();
        using var headless = new Headless();
        var dialog = BuildOptions(host.Applet, headless.Container);
        headless.Show();
        Assert.Contains(dialog, headless.Container.Children);
        new Input(headless.Container).Click(dialog.CancelButton);
        Assert.DoesNotContain(dialog, headless.Container.Children);
        Assert.Null(dialog.Options);
    }

    [Fact]
    public void IdFramePassesTheNameAndTableToItsHandler()
    {
        using var host = StartedHost();
        var handler = new RecordingHandler();
        var list = new YahooListBox();
        var frame = new IdFrame(handler, host.Applet.Processor, host.Applet, list, "Invite", true);

        foreach (var name in IdFrameNames)
        {
            list.Add(name, NewId(name));
        }

        frame.Open(7);
        Assert.True(frame.IsVisible);
        var container = frame.Container!;
        var input = new Input(container);
        input.Click(frame.List.View.Canvas.GetWorldLeft(container) + 5, frame.List.View.Canvas.GetWorldTop(container) + frame.List.ItemHeight + 2);
        Assert.Equal("minnesota_fats", frame.NameBox.GetText());
        input.Click(frame.OkButton);
        Assert.Equal(("minnesota_fats", 7), Assert.Single(handler.Clicks));
        // Kept (hidden) for next time.
        Assert.False(frame.IsVisible);
        Assert.False(frame.IsDisposed);

        // A boot frame (not kept) is disposed after use; Cancel just closes.
        var boot = new IdFrame(handler, host.Applet.Processor, host.Applet, new YahooListBox(), "Boot", false);
        boot.Open(256 + 3);
        boot.NameBox.SetText("  someone ");
        new Input(boot.Container!).Click(boot.OkButton);
        Assert.Equal(("someone", 259), handler.Clicks[^1]);
        Assert.True(boot.IsDisposed);
    }

    private sealed class RecordingHandler : IIdFrameHandler
    {
        public List<(string, int)> Clicks { get; } = [];

        public void HandleIdClick(string name, int table) => Clicks.Add((name, table));
    }
}
