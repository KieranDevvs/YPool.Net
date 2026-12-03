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
using YPool.Client.Toolkit.Input;
using YPool.Common.Pool;
using YPool.Server;
using YPool.Server.Rooms;
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>
/// The table window end to end: two room applets (headless windows) against the real game server over TCP. One
/// creates a table, both sit, start and play a shot; the windows must follow along as the original's did.
/// </summary>
[Collection("windows")]
public sealed class TableWindowTests(ITestOutputHelper output) : IAsyncLifetime
{
    private static readonly HttpClient Http = new();
    private readonly FakePersistence _database = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly List<RoomApplet> _applets = [];
    private GameServerService _server = null!;
    private HeadlessWindowSystem _windows = null!;

    public async ValueTask InitializeAsync()
    {
        _database.Add("alice", account => account.Token = "ta");
        _database.Add("bob", account => account.Token = "tb");
        var options = Options.Create(new ServerOptions { Port = 0, BindAddress = "127.0.0.1" });
        _server = new GameServerService(_database, options, TimeProvider.System, NullLoggerFactory.Instance);
        await _server.StartAsync(CancellationToken.None);
        _windows = new HeadlessWindowSystem();
        YahooFrame.WindowSystem = _windows;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var applet in _applets)
        {
            applet.CloseRoom();
        }

        YahooFrame.WindowSystem = null;
        await _server.StopAsync(CancellationToken.None);
    }

    private RoomApplet Start(string name, string token)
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
        }, Http) { LoginViewFactory = (_, _) => new FakeLoginView() };
        applet.Processor.Error += exception => output.WriteLine($"{name} error: {exception}");
        PoolTableWindow.Register(applet);
        applet.Start();
        _applets.Add(applet);

        return applet;
    }

    /// <summary>Ticks every applet every 15 ms, as the client clock does, until <paramref name="done"/> holds.</summary>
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

            // A display frame (motion smoothing, then repaints), as the desktop host does after the ticks.
            FrameClock.RaiseFrame(ClientTime.NowMillisecondsExact);
            _onFrame?.Invoke();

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

    /// <summary>Called after each frame (tests watch the sprites).</summary>
    private Action? _onFrame;

    private void TickFor(PumpedContext context, int milliseconds)
    {
        var end = _clock.ElapsedMilliseconds + milliseconds;
        TickUntil(context, () => _clock.ElapsedMilliseconds >= end, "wait", milliseconds + 1000);
    }

    private static PoolTableWindow? WindowOf(RoomApplet applet) =>
        applet.Tables.OfType<RoomTable>().Select(table => table.YahooTable).OfType<PoolTableWindow>().FirstOrDefault();

    private static SKBitmap Paint(YahooFrame frame)
    {
        using var image = frame.Surface.Paint()!;
        var bitmap = new SKBitmap(new SKImageInfo(image.Width, image.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        image.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0);

        return bitmap;
    }

    private void Save(YahooFrame frame, string name)
    {
        using var bitmap = Paint(frame);
        output.WriteLine(Rendering.SaveComparison(bitmap, bitmap, name));
    }

    /// <summary>
    /// The table's buttons as commands (for the menu over the game on a phone, where the buttons can't be seen): each
    /// enabled as its button is, and running one is pressing it.
    /// </summary>
    [Fact]
    public void TheTablesButtonsAreCommandsForTheMenu() => PumpedContext.Run(context =>
    {
        var alice = Start("alice", "ta");
        var bob = Start("bob", "tb");
        TickUntil(context, () => alice.MyId == "alice" && bob.MyId == "bob" && alice.GetId("bob") is not null, "both in the room");
        alice.MakeTable(new TableOptions { Rated = false });
        TickUntil(context, () => WindowOf(alice) is not null, "alice's table window");
        var aliceWindow = WindowOf(alice)!;
        var aliceFrame = aliceWindow.Listeners.OfType<TableTitle>().Single().Frame!;
        bob.JoinTable(aliceWindow.Number);
        TickUntil(context, () => WindowOf(bob) is not null, "bob's table window");
        var bobWindow = WindowOf(bob)!;
        var bobFrame = bobWindow.Listeners.OfType<TableTitle>().Single().Frame!;

        FrameCommand StartGame(YahooFrame frame, PoolTableWindow window) =>
            Assert.Single(frame.Commands, command => command.Label == window.StartGameButton.Caption);

        // Every button beside the game, named as it is; Start Game is there but not yet enabled.
        var labels = aliceFrame.Commands.Select(command => command.Label).ToArray();
        Assert.Contains(aliceWindow.StartGameButton.Caption, labels);
        Assert.Contains(aliceWindow.StandButton.Caption, labels);
        Assert.Contains(aliceWindow.QuitButton.Caption, labels);
        Assert.Contains(aliceWindow.HelpButton.Caption, labels);
        Assert.False(StartGame(aliceFrame, aliceWindow).Enabled);

        aliceWindow.Sit(0);
        TickUntil(context, () => aliceWindow.MySitIndex == 0, "alice seated");
        bobWindow.Sit(1);
        TickUntil(context, () => bobWindow.MySitIndex == 1 && aliceWindow.StartGameButton.IsEnabled && bobWindow.StartGameButton.IsEnabled, "start enabled");

        Assert.True(StartGame(aliceFrame, aliceWindow).Enabled);
        StartGame(aliceFrame, aliceWindow).Run();
        StartGame(bobFrame, bobWindow).Run();
        TickUntil(context, () => aliceWindow.Client.IsRunning && bobWindow.Client.IsRunning, "game running");
    });

    [Fact]
    public void TwoPlayersSitStartAndShoot() => PumpedContext.Run(context =>
    {
        var alice = Start("alice", "ta");
        var bob = Start("bob", "tb");
        TickUntil(context, () => alice.MyId == "alice" && bob.MyId == "bob" && alice.GetId("bob") is not null, "both in the room");

        alice.MakeTable(new TableOptions { Rated = false });
        TickUntil(context, () => WindowOf(alice) is not null, "alice's table window");
        var aliceWindow = WindowOf(alice)!;
        var number = aliceWindow.Number;

        var title = aliceWindow.Listeners.OfType<TableTitle>().Single();
        Assert.NotNull(title.Frame);
        Assert.True(title.Frame!.IsVisible);

        TickUntil(context, () => aliceWindow.IsHost, "alice hosts");
        Assert.False(aliceWindow.ChangePrivacyComboBox.Disabled);
        Assert.Contains("Host: alice", title.Frame.Title);

        bob.JoinTable(number);
        TickUntil(context, () => WindowOf(bob) is not null, "bob's table window");
        var bobWindow = WindowOf(bob)!;
        TickUntil(context, () => aliceWindow.Container!.IdList.Find("bob", 0) is not null, "alice sees bob join");

        aliceWindow.Sit(0);
        TickUntil(context, () => aliceWindow.MySitIndex == 0 && bobWindow.Sits[0]!.NameLabel.GetLine(0) == "alice", "alice seated");
        Assert.True(aliceWindow.StandButton.IsEnabled);
        Assert.False(bobWindow.Sits[0]!.SitButton.IsEnabled);
        Assert.True(bobWindow.Sits[1]!.SitButton.IsEnabled);
        bobWindow.Sit(1);
        TickUntil(context, () => bobWindow.MySitIndex == 1 && aliceWindow.Sits[1]!.NameLabel.GetLine(0) == "bob", "bob seated");
        TickUntil(context, () => aliceWindow.StartGameButton.IsEnabled && bobWindow.StartGameButton.IsEnabled, "start enabled");
        Save(title.Frame, "table_live_seated");

        aliceWindow.ProcessEvent(new ActionEvent(aliceWindow.StartGameButton));
        bobWindow.ProcessEvent(new ActionEvent(bobWindow.StartGameButton));
        TickUntil(context, () => aliceWindow.Client.IsRunning && bobWindow.Client.IsRunning, "game running");
        var shooter = aliceWindow.IsMyTurn() ? aliceWindow : bobWindow;
        var watcher = shooter == aliceWindow ? bobWindow : aliceWindow;
        Assert.True(shooter.PoolArea.CueSprite.IsVisible);
        Assert.False(watcher.IsMyTurn());
        Save(title.Frame, "table_live_started");

        // The shooter pulls the cue back and strikes; both tables run the shot and come back with a new turn.
        var turnNumber = shooter.Client.Pool.TurnNumber;
        var cue = shooter.PoolArea.CueSprite;
        Assert.NotNull(cue.GetSelectedBall());
        cue.PullPower = 80;
        cue.Tip.SetCoordinates(cue.Tip.X - 60, cue.Tip.Y);

        shooter.Strike();
        TickUntil(context, () => shooter.Client.Pool.TurnNumber > turnNumber && watcher.Client.Pool.TurnNumber > turnNumber
            && shooter.Client.Pool.Phase == GamePhase.Aiming && watcher.Client.Pool.Phase == GamePhase.Aiming, "shot settled", 30_000);

        TickFor(context, 300);
        Save(title.Frame, "table_live_after_shot");

        // Chat reaches the other window.
        bobWindow.Send('C', "nice break");
        TickUntil(context, () => aliceWindow.Container!.ChatList.Items.Any(item => item.Cells[0].Contains("nice break")), "chat");

        // Bob leaves: alice's window shows the free seat.
        bob.LeaveTable(number);
        TickUntil(context, () => WindowOf(bob) is null && aliceWindow.Container!.IdList.Find("bob", 0) is null, "bob left");
    });

    [Fact]
    public void SmoothMotionDrawsBetweenStepsAndEndsOnTheEnginePositions() => PumpedContext.Run(context =>
    {
        var was = ClientSettings.SmoothMotion;
        ClientSettings.SmoothMotion = true;

        try
        {
            var alice = Start("alice", "ta");
            var bob = Start("bob", "tb");
            TickUntil(context, () => alice.MyId == "alice" && bob.MyId == "bob" && alice.GetId("bob") is not null, "both in the room");

            alice.MakeTable(new TableOptions { Rated = false });
            TickUntil(context, () => WindowOf(alice) is not null, "alice's table window");
            var aliceWindow = WindowOf(alice)!;

            bob.JoinTable(aliceWindow.Number);
            TickUntil(context, () => WindowOf(bob) is not null, "bob's table window");
            var bobWindow = WindowOf(bob)!;

            aliceWindow.Sit(0);
            TickUntil(context, () => aliceWindow.MySitIndex == 0, "alice seated");
            bobWindow.Sit(1);
            TickUntil(context, () => bobWindow.MySitIndex == 1 && aliceWindow.StartGameButton.IsEnabled && bobWindow.StartGameButton.IsEnabled, "start enabled");

            aliceWindow.ProcessEvent(new ActionEvent(aliceWindow.StartGameButton));
            bobWindow.ProcessEvent(new ActionEvent(bobWindow.StartGameButton));
            TickUntil(context, () => aliceWindow.Client.IsRunning && bobWindow.Client.IsRunning, "game running");

            var shooter = aliceWindow.IsMyTurn() ? aliceWindow : bobWindow;
            var watcher = shooter == aliceWindow ? bobWindow : aliceWindow;

            // Count the frames where a moving ball is drawn off its engine position (between two steps).
            var between = 0;
            _onFrame = () =>
            {
                foreach (var window in new[] { shooter, watcher })
                {
                    foreach (var sprite in window.PoolArea.BallSprites)
                    {
                        if (sprite.Active && (sprite.Left + sprite.Radius != (int)sprite.ExactX || sprite.Top + sprite.Radius != (int)sprite.ExactY) && sprite.ExactX != 0)
                        {
                            between++;
                        }
                    }
                }
            };
            var turnNumber = shooter.Client.Pool.TurnNumber;
            var cue = shooter.PoolArea.CueSprite;
            cue.PullPower = 100;
            cue.Tip.SetCoordinates(cue.Tip.X - 80, cue.Tip.Y);

            shooter.Strike();
            TickUntil(context, () => shooter.Client.Pool.TurnNumber > turnNumber && watcher.Client.Pool.TurnNumber > turnNumber
                && shooter.Client.Pool.Phase == GamePhase.Aiming && watcher.Client.Pool.Phase == GamePhase.Aiming, "shot settled", 30_000);
            TickFor(context, 300);

            _onFrame = null;
            Assert.True(between > 0, "no ball was ever drawn between engine steps");

            // Once everything stopped, every ball is exactly where the original draws it.
            foreach (var window in new[] { shooter, watcher })
            {
                foreach (var sprite in window.PoolArea.BallSprites.Where(candidate => candidate.Active && candidate.ExactX != 0))
                {
                    Assert.Equal(((int)sprite.ExactX, (int)sprite.ExactY), (sprite.Left + sprite.Radius, sprite.Top + sprite.Radius));
                }
            }

            output.WriteLine($"{between} ball-frames drawn between steps");
        }
        finally
        {
            ClientSettings.SmoothMotion = was;
            _onFrame = null;
        }
    });
}
