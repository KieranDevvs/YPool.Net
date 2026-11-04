using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SkiaSharp;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Client.Room;
using YPool.Client.Table;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Server;
using YPool.Server.Rooms;
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>
/// The table window's Options (the shot recorder window), end to end: two room applets against the real server over
/// TCP play a shot, then the recorder shows it, replays it and exports it.
/// </summary>
[Collection("windows")]
public sealed class ShotRecorderWindowTests(ITestOutputHelper output) : IAsyncLifetime
{
    private static readonly HttpClient Http = new();
    private readonly FakePersistence _database = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly List<RoomApplet> _applets = [];
    private GameServerService _server = null!;

    public async ValueTask InitializeAsync()
    {
        _database.Add("alice", account => account.Token = "ta");
        _database.Add("bob", account => account.Token = "tb");
        var options = Options.Create(new ServerOptions { Port = 0, BindAddress = "127.0.0.1" });
        _server = new GameServerService(_database, options, TimeProvider.System, NullLoggerFactory.Instance);
        await _server.StartAsync(CancellationToken.None);
        YahooFrame.WindowSystem = new HeadlessWindowSystem();
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var applet in _applets)
        {
            applet.CloseRoom();
        }

        YahooFrame.WindowSystem = null;
        ClientPlatform.SaveFile = null;
        ClientPlatform.OpenFile = null;
        await _server.StopAsync(CancellationToken.None);
    }

    private RoomApplet Start(string name, string token, ShotRecorder? recorder)
    {
        var applet = new RoomApplet(new Dictionary<string, string>
        {
            ["host"] = "127.0.0.1",
            ["port"] = _server.BoundPort.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["room"] = "beginner_lounge",
            ["yport"] = "beginner_lounge",
            ["label"] = "Beginner Lounge",
            ["page_title"] = "Yahoo Pool",
            ["cookie"] = $"id={name}",
            ["ycookie"] = token,
        }, Http, new ClientOptions { ShotRecorder = recorder }) { LoginViewFactory = (_, _) => new FakeLoginView() };
        applet.Processor.Error += exception => output.WriteLine($"{name} error: {exception}");
        PoolTableWindow.Register(applet);
        applet.Start();
        _applets.Add(applet);

        return applet;
    }

    private void TickUntil(PumpedContext context, Func<bool> done, string what, int timeoutMilliseconds = 10_000)
    {
        var end = _clock.ElapsedMilliseconds + timeoutMilliseconds;

        while (true)
        {
            context.Pump();

            foreach (var applet in _applets)
            {
                applet.Tick(ClientTime.NowMilliseconds);
            }

            FrameClock.RaiseFrame(ClientTime.NowMillisecondsExact);

            if (done())
            {
                return;
            }

            if (_clock.ElapsedMilliseconds > end)
            {
                throw new TimeoutException($"not reached: {what}");
            }

            Thread.Sleep(15);
        }
    }

    private static PoolTableWindow? WindowOf(RoomApplet applet) =>
        applet.Tables.OfType<RoomTable>().Select(table => table.YahooTable).OfType<PoolTableWindow>().FirstOrDefault();

    private void Save(YahooFrame frame, string name)
    {
        using var image = frame.Surface.Paint()!;
        using var bitmap = new SKBitmap(new SKImageInfo(image.Width, image.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        image.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0);
        output.WriteLine(Rendering.SaveComparison(bitmap, bitmap, name));
    }

    private static int Top(YahooComponent component)
    {
        var top = 0;

        for (var ancestor = component; ancestor is not null; ancestor = ancestor.Parent)
        {
            top += ancestor.Top;
        }

        return top;
    }

    private static void Press(YahooComponent component) => component.DoEvent(new Awt.JEvent(component, Awt.JEvent.ActionEvent, null));

    private static IEnumerable<YahooComponent> Descendants(YahooComponent component)
    {
        yield return component;

        if (component is YahooControl control)
        {
            foreach (var child in control.Children.ToList())
            {
                foreach (var descendant in Descendants(child))
                {
                    yield return descendant;
                }
            }
        }
    }

    private static YahooButton Button(YahooComponent root, string caption) =>
        Descendants(root).OfType<YahooButton>().First(button => Descendants(button).OfType<YahooLabel>().Any(label => label.Caption == caption));

    private static List<(Fixed, Fixed, int)> Balls(PoolGame game) =>
        game.Balls.Select(ball => (ball.X, ball.Y, (int)ball.PocketIndex)).ToList();

    [Fact]
    public void TheRecorderShowsReplaysAndExportsTheShot() => PumpedContext.Run(context =>
    {
        var aliceShots = new ShotRecorder();
        var alice = Start("alice", "ta", aliceShots);
        var bob = Start("bob", "tb", null);
        TickUntil(context, () => alice.MyId == "alice" && bob.MyId == "bob" && alice.GetId("bob") is not null, "both in the room");

        alice.MakeTable(new TableOptions { Rated = false });
        TickUntil(context, () => WindowOf(alice) is not null, "alice's table window");
        var aliceWindow = WindowOf(alice)!;

        bob.JoinTable(aliceWindow.GetNumber());
        TickUntil(context, () => WindowOf(bob) is not null, "bob's table window");
        var bobWindow = WindowOf(bob)!;

        // Options sits above Help and Quit; a client without a recorder has none (and the Java layout).
        Assert.NotNull(aliceWindow.OptionsButton);
        Assert.Null(bobWindow.OptionsButton);
        Assert.True(Top(aliceWindow.OptionsButton!) < Top(aliceWindow.HelpButton));
        Assert.Equal(Top(aliceWindow.HelpButton), Top(aliceWindow.QuitButton));

        aliceWindow.Sit(0);
        TickUntil(context, () => aliceWindow.GetMySitIndex() == 0, "alice seated");
        bobWindow.Sit(1);
        TickUntil(context, () => bobWindow.GetMySitIndex() == 1 && aliceWindow.StartGameButton.IsEnabled && bobWindow.StartGameButton.IsEnabled, "start enabled");

        aliceWindow.ProcessEvent(new Awt.JEvent(aliceWindow.StartGameButton, Awt.JEvent.ActionEvent, null));
        bobWindow.ProcessEvent(new Awt.JEvent(bobWindow.StartGameButton, Awt.JEvent.ActionEvent, null));
        TickUntil(context, () => aliceWindow.Client.IsRunning && bobWindow.Client.IsRunning, "game running");

        var shooter = aliceWindow.IsMyTurn() ? aliceWindow : bobWindow;
        var turnNumber = shooter.Client.Pool.TurnNumber;
        var cue = shooter.PoolArea.CueSprite;
        cue.PullPower = 90;
        cue.Tip.SetCoordinates(cue.Tip.X - 70, cue.Tip.Y + 4);
        shooter.Strike();
        TickUntil(context, () => aliceWindow.Client.Pool.TurnNumber > turnNumber && bobWindow.Client.Pool.TurnNumber > turnNumber
            && aliceWindow.Client.Pool.CurrentState == 0 && bobWindow.Client.Pool.CurrentState == 0
            && aliceShots.Captures.Count == 1 && aliceShots.Captures[0].Server is not null, "shot settled", 30_000);

        var capture = aliceShots.Captures[0];
        Assert.Equal(shooter == aliceWindow, capture.Mine);

        // Options opens the recorder on the latest shot, as it was before the strike.
        aliceWindow.ProcessEvent(new Awt.JEvent(aliceWindow.OptionsButton, Awt.JEvent.ActionEvent, null));
        var frame = Assert.IsType<ShotRecorderFrame>(alice.ShotRecorderWindow);
        Assert.True(frame.IsVisible);
        Assert.Same(capture, frame.Current);

        Assert.Contains(frame.DetailLines, line => line.StartsWith("Shot 1, table", StringComparison.Ordinal));
        Assert.Contains(frame.DetailLines, line => line.Contains("The server agreed.", StringComparison.Ordinal));

        var before = capture.RestoreBefore();
        Assert.Equal(Balls(before), Balls(frame.ViewerGame!));

        TickUntil(context, () => true, "paint");
        Save(frame, "shot_recorder_before");

        // Replay: the viewer's own game plays the shot and ends where the server's result did.
        frame.TogglePlay();
        Assert.True(frame.IsPlaying);
        TickUntil(context, () => !frame.IsPlaying, "replay finished", 30_000);
        Assert.Empty(ShotOutcome.From(frame.ViewerGame!.BuildShotResult()).Differences(capture.Server!));
        Save(frame, "shot_recorder_after_replay");

        // After shows the end state; Before goes back; Step runs one engine step at a time.
        frame.Action(new Awt.JEvent(frame.AfterButton, Awt.JEvent.ActionEvent, null), null);
        Assert.Equal(Balls(capture.RestoreBefore()), Balls(before));
        Assert.Empty(ShotOutcome.From(frame.ViewerGame!.BuildShotResult()).Differences(capture.Local ?? capture.Server!));
        // Server puts the balls where the server's result left them.
        frame.Action(new Awt.JEvent(frame.ServerButton, Awt.JEvent.ActionEvent, null), null);
        Assert.All(capture.Server!.Balls, position => Assert.Equal((position.X, position.Y), (frame.ViewerGame!.GetBall(position.Index).X, frame.ViewerGame.GetBall(position.Index).Y)));
        frame.Action(new Awt.JEvent(frame.BeforeButton, Awt.JEvent.ActionEvent, null), null);
        Assert.Equal(Balls(before), Balls(frame.ViewerGame!));
        frame.StepOnce();
        frame.StepOnce();
        Assert.NotEqual(Balls(before), Balls(frame.ViewerGame!));
        Assert.False(frame.IsPlaying);

        // Export goes through the platform's save dialog; the file reads back as the same shot.
        byte[]? saved = null;
        string? savedName = null;
        ClientPlatform.SaveFile = (name, data) =>
        {
            savedName = name;
            saved = data;

            return Task.FromResult<string?>($"/tmp/{name}");
        };
        frame.Action(new Awt.JEvent(frame.ExportShotButton, Awt.JEvent.ActionEvent, null), null);
        TickUntil(context, () => saved is not null, "export");
        Assert.StartsWith("ypool-shot-1-", savedName);
        var read = Assert.Single(ShotCaptureFile.Read(saved));
        Assert.Equal(capture.Before.Bytes.ToArray(), read.Before.Bytes.ToArray());

        // Open asks first, since importing replaces the recorded shots: No leaves them, Yes replaces them.
        var opened = 0;
        ClientPlatform.OpenFile = () =>
        {
            opened++;
            return Task.FromResult<byte[]?>(saved);
        };
        frame.Action(new Awt.JEvent(frame.OpenButton, Awt.JEvent.ActionEvent, null), null);
        var question = Assert.IsType<YesNoDialog>(frame.OpenConfirmation);
        Assert.Contains(question, frame.Container!.Children);
        frame.Action(new Awt.JEvent(frame.OpenButton, Awt.JEvent.ActionEvent, null), null); // one question at a time
        Assert.Single(frame.Container.Children.OfType<YesNoDialog>());

        Press(Button(question, "No"));
        Assert.Null(frame.OpenConfirmation);
        Assert.DoesNotContain(question, frame.Container.Children);
        Assert.Equal(0, opened);
        Assert.Same(capture, Assert.Single(aliceShots.Captures));

        frame.Action(new Awt.JEvent(frame.OpenButton, Awt.JEvent.ActionEvent, null), null);
        Press(Button(frame.OpenConfirmation!, "Yes"));
        TickUntil(context, () => opened == 1 && aliceShots.Captures.Count == 1 && aliceShots.Captures[0] != capture, "import");
        Assert.Equal(capture.Before.Bytes.ToArray(), aliceShots.Captures[0].Before.Bytes.ToArray());
        Assert.Same(aliceShots.Captures[0], frame.Current);
        Assert.Empty(frame.Container.Children.OfType<YesNoDialog>());

        // With nothing recorded there is nothing to lose, so Open doesn't ask.
        aliceShots.Clear();
        frame.Action(new Awt.JEvent(frame.OpenButton, Awt.JEvent.ActionEvent, null), null);
        Assert.Null(frame.OpenConfirmation);
        TickUntil(context, () => opened == 2 && aliceShots.Captures.Count == 1, "import into an empty recorder");

        // Clear empties the recorder.
        frame.Action(new Awt.JEvent(frame.ClearButton, Awt.JEvent.ActionEvent, null), null);
        Assert.Empty(aliceShots.Captures);
        Assert.Null(frame.Current);

        // Record shots off: the setting reaches the recorder.
        bool? changed = null;
        aliceShots.EnabledChanged += on => changed = on;
        frame.RecordCheckBox.SetChecked(false);
        frame.Action(new Awt.JEvent(frame.RecordCheckBox, Awt.JEvent.ActionEvent, null), null);
        Assert.False(aliceShots.Enabled);
        Assert.False(changed);
    });

    /// <summary>A training table: sit, start, and hit the cue ball at the first ball.</summary>
    private PoolTableWindow TrainingShot(PumpedContext context, RoomApplet applet, ShotRecorder shots, bool nineBall)
    {
        var before = shots.Captures.Count;
        var old = WindowOf(applet);
        applet.MakeTable(new TableOptions { Rated = false, Training = true, NineBall = nineBall });
        TickUntil(context, () => WindowOf(applet) is { } newWindow && newWindow != old, "table window");
        var window = WindowOf(applet)!;

        window.Sit(0);
        TickUntil(context, () => window.GetMySitIndex() == 0 && window.StartGameButton.IsEnabled, "seated", 15_000);
        window.ProcessEvent(new Awt.JEvent(window.StartGameButton, Awt.JEvent.ActionEvent, null));
        TickUntil(context, () => window.Client.IsRunning, "running");

        var game = window.Client.Pool;
        var cue = game.GetBall(0);
        var target = game.Balls.First(ball => ball.Index != 0 && !ball.InSlot);
        long deltaX = target.X.Raw - (long)cue.X.Raw, deltaY = target.Y.Raw - (long)cue.Y.Raw;
        var pull = Fixed.FromInt(90).Raw / Math.Sqrt(deltaX * (double)deltaX + deltaY * (double)deltaY);
        var cuePoint = new YIPoint(Fixed.FromRaw((int)(cue.X.Raw - deltaX * pull)), Fixed.FromRaw((int)(cue.Y.Raw - deltaY * pull)));

        Assert.True(window.Client.Strike(new ShotRequest(0, cuePoint, new YIPoint(), new YIPoint(), -1, 90)));
        TickUntil(context, () => shots.Captures.Count == before + 1 && shots.Captures[^1].Server is not null
            && window.Client.Pool.CurrentState == 0, "shot settled", 30_000);

        return window;
    }

    /// <summary>The colour on screen of a spot of felt (left of the head string, clear of the balls).</summary>
    private SKColor Felt(PumpedContext context, ShotRecorderFrame frame)
    {
        var tickCount = 0;
        TickUntil(context, () => ++tickCount > 10, "paint");
        using var image = frame.Surface.Paint()!;
        using var bitmap = new SKBitmap(new SKImageInfo(image.Width, image.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        image.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0);
        var area = frame.Area!;

        return bitmap.GetPixel(area.PoolAimer.GetWorldLeft(frame.Container!) + 105, area.PoolAimer.GetWorldTop(frame.Container!) + 220);
    }

    /// <summary>
    /// A 9-ball training shot, then (on a new table) an 8-ball training shot, with the recorder open: the window
    /// changes to a table for the other game. It used to be left unlaid out (no table drawn, its controls piled up
    /// in the corner), because the window only lays itself out again when its size changes.
    /// </summary>
    [Fact]
    public void TheTableIsLaidOutAgainWhenTheGameTypeChanges() => PumpedContext.Run(context =>
    {
        var shots = new ShotRecorder();
        var alice = Start("alice", "ta", shots);
        TickUntil(context, () => alice.MyId == "alice", "in the room");

        var nineBall = TrainingShot(context, alice, shots, nineBall: true);
        nineBall.ProcessEvent(new Awt.JEvent(nineBall.OptionsButton, Awt.JEvent.ActionEvent, null));
        var frame = Assert.IsType<ShotRecorderFrame>(alice.ShotRecorderWindow);

        var first = frame.Area!;
        var felt = Felt(context, frame);
        Assert.True(felt.Green > felt.Red + 40, $"felt: {felt}");
        (int, int, int, int) bounds = (first.Left, first.Top, first.Width, first.Height);
        Assert.True(first.Width > 400 && first.Height > 200);

        nineBall.Hide();
        TickUntil(context, () => WindowOf(alice) is null, "left the table");

        TrainingShot(context, alice, shots, nineBall: false);
        Assert.Same(shots.Captures[1], frame.Current); // following the newest shot
        var second = frame.Area!;
        Assert.NotSame(first, second);
        Assert.Equal(bounds, (second.Left, second.Top, second.Width, second.Height));
        Assert.Equal((first.PoolAimer.Width, first.PoolAimer.Height), (second.PoolAimer.Width, second.PoolAimer.Height));
        Assert.Equal(felt, Felt(context, frame)); // the table is drawn

        // Back to the 9-ball shot and forward again: the same table each time.
        frame.Show(0);
        Assert.Equal(bounds, (frame.Area!.Left, frame.Area.Top, frame.Area.Width, frame.Area.Height));
        Assert.Equal(felt, Felt(context, frame));
        frame.Show(1);
        Assert.Equal(felt, Felt(context, frame));
        frame.TogglePlay();
        TickUntil(context, () => !frame.IsPlaying, "replay finished", 30_000);
        Assert.Empty(ShotOutcome.From(frame.ViewerGame!.BuildShotResult()).Differences(shots.Captures[1].Server!));
    });
}
