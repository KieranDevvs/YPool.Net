using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SkiaSharp;
using Xunit;
using YPool.Client.Awt;
using YPool.Client.Room;
using YPool.Client.Toolkit;
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>
/// Room scenes (the table list, the Game Options dialog, the invite / boot frame) built with the C# classes
/// around a started <see cref="RoomApplet"/>, against the same scenes built with the Java classes
/// (tools/ui-reference/GalleryRoom.java), pixel for pixel; and the table list's and the dialog's behaviour.
/// </summary>
[Collection("windows")] // RoomTestHost sets YahooFrame.WindowSystem
public class GalleryRoomTests(ITestOutputHelper output)
{
    private static readonly JColor RatingRed = new(200, 48, 48);
    private static readonly JColor RatingPurple = new(152, 100, 200);

    /// <summary>The tables of the table-list scenes (as GalleryRoom.java builds them).</summary>
    private sealed class TableScene
    {
        public required TableList List;
        public RoomTable Table1 = null!, Table3 = null!, Table5 = null!, Table7 = null!, Table9 = null!, Table12 = null!, Table14 = null!;
        public Id Kate = null!, Fats = null!;
    }

    private static Dictionary<string, string> Props(params string[] keysAndValues)
    {
        var properties = new Dictionary<string, string>();

        for (var i = 0; i < keysAndValues.Length; i += 2)
        {
            properties[keysAndValues[i]] = keysAndValues[i + 1];
        }

        return properties;
    }

    private static RoomTable NewTable(RoomApplet applet, TableList list, int number, Dictionary<string, string> properties)
    {
        var table = new RoomTable(applet, number, properties, -1);
        applet.Tables[number] = table;
        list.Add(table);

        return table;
    }

    /// <summary>What the room does when a player joins a table, then sits (seat -1: watches).</summary>
    private static void Join(TableList list, RoomTable table, Id id, int seat)
    {
        id.Tables.Add(table);
        table.Ids.Add(id);
        list.Refresh(table);

        if (seat != -1)
        {
            list.NotifySit(table, seat, id);
        }
    }

    private static Id NewId(string name) => new(name, name);

    private static TableScene BuildTables(RoomApplet applet, YahooContainer container)
    {
        var box = new YahooControl(500, 280);
        container.Add(box, 0, 0, 4);

        var list = new TableList(applet, applet.LookupString(0x66500b80), applet.LookupString(0x665000e2));
        box.Add(list, 1, 1, 0, 0, true);

        var scene = new TableScene { List = list };
        scene.Table1 = NewTable(applet, list, 1, Props("eightBallGame", ""));
        scene.Table3 = NewTable(applet, list, 3, Props("rd", "", "eightBallGame", ""));
        scene.Table5 = NewTable(applet, list, 5, Props("rd", "", "eightBallGame", "", "timer", "30"));
        scene.Table7 = NewTable(applet, list, 7, Props("training", ""));
        scene.Table9 = NewTable(applet, list, 9, Props("rd", "", "nineBallGame", "", "timer", "20", "dc", "Good players only please"));
        scene.Table12 = NewTable(applet, list, 12, Props("eightBallGame", ""));
        scene.Table14 = NewTable(applet, list, 14, Props("nineBallGame", ""));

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
        list.NotifyChangePrivacy(scene.Table12, 1);
        Join(list, scene.Table14, NewId("cornerpocket"), 0);
        list.NotifyChangePrivacy(scene.Table14, 2);

        list.NotifyRatingColor(scene.Fats, RatingRed);

        return scene;
    }

    private static PoolTableCreator BuildOptions(RoomApplet applet, YahooContainer container)
    {
        container.Add(new YahooComponent(380, 320), 0, 0, 0);
        var creator = applet.TableSettings.CreateTableCreator();
        creator.Container = container;
        creator.Applet = applet;
        creator.CreateDialog();

        return creator;
    }

    private static readonly string[] IdFrameNames = ["pool_shark77", "minnesota_fats", "cue_ball_kate", "jdoe1999", "bankshot"];

    private static IdFrame BuildIdFrame(RoomApplet applet)
    {
        var list = new YahooListBox();
        var frame = new IdFrame(applet, applet.Processor, applet, list, applet.LookupString(0x66500179), false);

        foreach (var name in IdFrameNames)
        {
            list.Add(name, NewId(name));
        }

        return frame;
    }

    /// <summary>Sends events with explicit times, as the Java gallery does.</summary>
    private sealed class Input(YahooContainer container)
    {
        private long _when = 100000;

        public void Send(int id, int x, int y)
        {
            _when += 1000;
            container.DispatchEvent(new JEvent(container, _when, id, x, y, 0, 0));
        }

        public void Click(int x, int y)
        {
            Send(JEvent.MouseDown, x, y);
            Send(JEvent.MouseUp, x, y);
        }

        public void Click(YahooComponent comp) => Click(comp.GetWorldLeft(container) + 5, comp.GetWorldTop(container) + 5);
    }

    /// <summary>The y of a table's first seat row in the container.</summary>
    private static int TableY(TableList list, YahooContainer container, RoomTable table) => list.Canvas.GetWorldTop(container) + table.ListTop - list.ScrollTop;

    private static void ActTables(string scene, TableScene tableScene, YahooContainer container)
    {
        var input = new Input(container);
        var list = tableScene.List;
        var canvasX = list.Canvas.GetWorldLeft(container);

        switch (scene)
        {
            case "room_tables_join_pressed":
                input.Send(JEvent.MouseDown, canvasX + 72 + 78 + 20, TableY(list, container, tableScene.Table3) + 5);
                break;
            case "room_tables_name_pressed":
                input.Send(JEvent.MouseDown, canvasX + 72 + 20, TableY(list, container, tableScene.Table5) + 5);
                break;
            case "room_tables_watch_pressed":
                input.Send(JEvent.MouseDown, canvasX + 40, TableY(list, container, tableScene.Table9) + 5);
                break;
            case "room_tables_changed":
            {
                var sharp = tableScene.Table5.Sit[1]!;
                list.NotifySit(tableScene.Table5, 1, null);
                tableScene.Table5.Ids.Remove(sharp);
                list.Refresh(tableScene.Table5);
                list.NotifyChangeProperties(tableScene.Table1, Props("rd", "", "nineBallGame", "", "dc", "Beginners welcome"));
                list.NotifyChangePrivacy(tableScene.Table12, 0);
                list.NotifyClose(tableScene.Table7);
                list.NotifyRatingColor(tableScene.Kate, RatingPurple);
                input.Click(canvasX + 40, TableY(list, container, tableScene.Table1) + 5);

                break;
            }
        }

        container.RequestRepaint();
    }

    private static void ActOptions(string scene, PoolTableCreator creator, YahooContainer container)
    {
        var input = new Input(container);
        var dialog = creator.Dialog!;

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

    /// <param name="scene">The gallery scene: the Java screenshot to compare with.</param>
    /// <param name="actual">What the C# client drew.</param>
    /// <param name="tolerated">
    /// Rows (y from, y to exclusive) where some differing pixels are expected, and how many at most: the table
    /// list's 8-point options lines, whose small glyphs (lowercase r, some capitals) FreeType hints differently
    /// from Java's scaler (the drawing layer matches Java's text exactly at the toolkit's usual 12-13 points).
    /// </param>
    /// <param name="maxTolerated">How many differing pixels the <paramref name="tolerated"/> rows may have.</param>
    private void Compare(string scene, SKBitmap actual, List<(int From, int To)>? tolerated = null, int maxTolerated = 0)
    {
        using var expected = Rendering.Load(TestData.PathOf("ui", "gallery", $"{scene}.png"));
        Assert.True(Rendering.ColourCount(expected) > 3, "the Java baseline is (nearly) blank");
        output.WriteLine($"Java {expected.Width}x{expected.Height}, C# {actual.Width}x{actual.Height}");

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
        [.. list.Tables.Where(table => table.PropertiesText is not null).Select(table =>
        {
            var y = TableY(list, container, table) + table.ListRows * list.RowHeight;
            return (y, TableY(list, container, table) + table.ListHeight - 1);
        })];

    private static RoomTestHost StartedHost()
    {
        var host = new RoomTestHost();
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
    public void SceneMatchesJava(string scene)
    {
        using var host = StartedHost();
        using var headless = new Headless();

        if (scene.StartsWith("room_tables", StringComparison.Ordinal))
        {
            var tableScene = BuildTables(host.Applet, headless.Container);
            headless.Show();
            ActTables(scene, tableScene, headless.Container);
            using var shot = headless.Snapshot();
            Compare(scene, shot, OptionsLines(tableScene.List, headless.Container), 100);

            return;
        }
        else
        {
            var creator = BuildOptions(host.Applet, headless.Container);
            headless.Show();
            ActOptions(scene, creator, headless.Container);
        }

        using var actual = headless.Snapshot();
        Compare(scene, actual);
    }

    [Theory]
    [InlineData("room_idframe")]
    [InlineData("room_idframe_selected")]
    public void IdFrameMatchesJava(string scene)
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
            Assert.Equal(0, tableScene.Table5.Training);
            Assert.Equal(1, tableScene.Table3.Training);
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
            var uiEvent = Assert.Single(headless.Unhandled, x => x.Id == JEvent.ActionEvent);
            Assert.Same(list, uiEvent.Target);
            Assert.Equal(new TableListAction(tableScene.Table3, 1), uiEvent.Argument);
            headless.Unhandled.Clear();

            // Watch on table 5.
            input.Click(canvasX + 40, TableY(list, container, tableScene.Table5) + 5);
            uiEvent = Assert.Single(headless.Unhandled, x => x.Id == JEvent.ActionEvent);
            Assert.Equal(new TableListAction(tableScene.Table5, -1), uiEvent.Argument);
            headless.Unhandled.Clear();

            // A seated player's name: a list-select event with the name.
            input.Click(canvasX + 72 + 78 + 20, TableY(list, container, tableScene.Table5) + 5);
            uiEvent = Assert.Single(headless.Unhandled, x => x.Id == JEvent.ListSelect);
            Assert.Equal("Sharpshooter", uiEvent.Argument);
            Assert.DoesNotContain(headless.Unhandled, x => x.Id == JEvent.ActionEvent);
            headless.Unhandled.Clear();

            // Watch on a protected table is allowed; Watch on a private one, JOIN on a protected one: nothing.
            input.Click(canvasX + 40, TableY(list, container, tableScene.Table12) + 5);
            Assert.Equal(new TableListAction(tableScene.Table12, -1), Assert.Single(headless.Unhandled, x => x.Id == JEvent.ActionEvent).Argument);
            headless.Unhandled.Clear();
            input.Click(canvasX + 40, TableY(list, container, tableScene.Table14) + 5);
            input.Click(canvasX + 72 + 78 + 20, TableY(list, container, tableScene.Table14) + 5);
            Assert.DoesNotContain(headless.Unhandled, x => x.Id is JEvent.ActionEvent or JEvent.ListSelect);

            // Pressing on one cell and releasing on another does nothing; a training table has one seat.
            input.Send(JEvent.MouseDown, canvasX + 72 + 20, TableY(list, container, tableScene.Table1) + 5);
            input.Send(JEvent.MouseUp, canvasX + 72 + 78 + 20, TableY(list, container, tableScene.Table1) + 5);
            input.Click(canvasX + 72 + 78 + 20, TableY(list, container, tableScene.Table7) + 5);
            Assert.DoesNotContain(headless.Unhandled, x => x.Id is JEvent.ActionEvent or JEvent.ListSelect);
        }
    }

    [Fact]
    public void TheRoomTakesTheTableListsEvents()
    {
        using var host = StartedHost();
        var applet = host.Applet;
        var list = (TableList)typeof(RoomApplet).GetProperty("TableList", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(applet)!;
        var table = new RoomTable(applet, 4, Props("eightBallGame", ""), -1);
        var action = new TableListAction(table, 0);
        // Not connected, so joining and sitting send nothing; the room only has to take the events.
        Assert.True(applet.HandleEvent(new JEvent(list, JEvent.ActionEvent, action)));
        Assert.False(applet.HandleEvent(new JEvent(new TableList(applet, "Watch", "Who"), JEvent.ActionEvent, action)));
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
            Assert.Equal(1, tableScene.Table1.Training);
            Join(tableScene.List, tableScene.Table1, NewId("other"), 1);
            Assert.Equal(0, tableScene.Table1.Training);
            // Full: moves down among the full tables (by number).
            Assert.Equal([3, 9, 1, 5, 7, 12, 14], tableScene.List.Tables.Select(table => table.Number));
            tableScene.List.NotifySit(tableScene.Table1, 1, null);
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
    private static readonly Dictionary<string, (string[] Clicks, string? Timer, string? Description)> Combos = new()
    {
        ["default"] = ([], null, null),
        ["nineball_timer"] = ([nameof(PoolTableCreatorDialog.NineBallGameCheckBox), nameof(PoolTableCreatorDialog.TimerCheckBox)], null, null),
        ["eightball_timer45"] = ([nameof(PoolTableCreatorDialog.TimerCheckBox)], "45", null),
        ["eightball_training"] = ([nameof(PoolTableCreatorDialog.TrainingCheckBox)], null, null),
        ["nineball_training"] = ([nameof(PoolTableCreatorDialog.NineBallTrainingCheckBox)], null, null),
        ["eightball_unrated_noff_desc"] = ([nameof(PoolTableCreatorDialog.RatedCheckBox), nameof(PoolTableCreatorDialog.ForceForfeitCheckBox)], null, "  friendly game  "),
        ["nineball_all"] = ([nameof(PoolTableCreatorDialog.NineBallGameCheckBox), nameof(PoolTableCreatorDialog.TimerCheckBox), nameof(PoolTableCreatorDialog.ForceForfeitCheckBox)], "15", "Good players only"),
        ["training_then_eightball"] = ([nameof(PoolTableCreatorDialog.TrainingCheckBox), nameof(PoolTableCreatorDialog.EightBallGameCheckBox), nameof(PoolTableCreatorDialog.TimerCheckBox)], "7", null),
        ["timer_text_empty"] = ([nameof(PoolTableCreatorDialog.TimerCheckBox)], "", null),
    };

    /// <summary>Java's Hashtable for each combination, in its enumeration order (from GalleryRoom.java).</summary>
    private static Dictionary<string, List<KeyValuePair<string, string>>> JavaProperties()
    {
        var result = new Dictionary<string, List<KeyValuePair<string, string>>>();

        foreach (var line in File.ReadAllLines(TestData.PathOf("ui", "gallery", "room_properties.txt")))
        {
            var parts = line.Split('\t');
            result[parts[0]] = [.. parts.Skip(1).Select(entry => KeyValuePair.Create(entry[..entry.IndexOf('=')], entry[(entry.IndexOf('=') + 1)..]))];
        }

        return result;
    }

    public static TheoryData<string> ComboNames => [.. Combos.Keys];

    [Theory]
    [MemberData(nameof(ComboNames))]
    public void GameOptionsGiveJavasPropertiesInJavasOrder(string combo)
    {
        var java = JavaProperties()[combo];
        using var host = StartedHost();
        using var headless = new Headless();
        var creator = BuildOptions(host.Applet, headless.Container);
        headless.Show();
        var input = new Input(headless.Container);
        var dialog = creator.Dialog!;
        var (clicks, timer, description) = Combos[combo];

        foreach (var name in clicks)
        {
            input.Click((YahooComponent)typeof(PoolTableCreatorDialog).GetProperty(name)!.GetValue(dialog)!);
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

        // The dialog closed and collected exactly Java's properties.
        Assert.DoesNotContain(dialog, headless.Container.Children);
        Assert.Equal(java.OrderBy(pair => pair.Key, StringComparer.Ordinal), creator.Properties.OrderBy(pair => pair.Key, StringComparer.Ordinal));
        Assert.NotNull(creator.Options);
        List<KeyValuePair<string, string>> sent = [.. creator.Options!.ToProperties()];
        output.WriteLine($"Java {string.Join(' ', java)}\nC#   {string.Join(' ', sent)}");

        if (combo == "timer_text_empty")
        {
            // TableOptions has no "timer that isn't a number": the empty timer (no timer for every reader) is dropped.
            Assert.Equal(java.Where(pair => pair.Key != "timer"), sent);
            Assert.Null(creator.Options.TimerSeconds);
        }
        else
        {
            Assert.Equal(java, sent);
        }
    }

    [Fact]
    public void GameOptionsMapToTableOptions()
    {
        using var host = StartedHost();
        using var headless = new Headless();
        var creator = BuildOptions(host.Applet, headless.Container);
        headless.Show();
        var input = new Input(headless.Container);
        var dialog = creator.Dialog!;

        input.Click(dialog.NineBallGameCheckBox);
        input.Click(dialog.TimerCheckBox);
        dialog.TimerTextBox.SetText("25");
        dialog.Description.TextBox.SetText(" Hi ");
        input.Click(dialog.StartButton);

        var options = creator.Options!;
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
        var creator = BuildOptions(host.Applet, headless.Container);
        headless.Show();
        var input = new Input(headless.Container);
        var dialog = creator.Dialog!;

        Assert.True(dialog.RatedCheckBox.IsChecked());
        Assert.True(dialog.EightBallGameCheckBox.IsChecked());

        input.Click(dialog.TrainingCheckBox);
        Assert.False(dialog.RatedCheckBox.IsChecked());
        Assert.False(dialog.EightBallGameCheckBox.IsChecked());
        Assert.True(dialog.TrainingCheckBox.IsChecked());
    }

    [Fact]
    public void CancelClosesTheDialogWithoutATable()
    {
        using var host = StartedHost();
        using var headless = new Headless();
        var creator = BuildOptions(host.Applet, headless.Container);
        headless.Show();
        var dialog = creator.Dialog!;
        Assert.Contains(dialog, headless.Container.Children);
        new Input(headless.Container).Click(dialog.CancelButton);
        Assert.DoesNotContain(dialog, headless.Container.Children);
        Assert.Null(creator.Options);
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
