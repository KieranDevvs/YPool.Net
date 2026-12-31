using System.Collections.Generic;
using System.Linq;
using SkiaSharp;
using Xunit;
using YPool.Client.Pool;
using YPool.Client.Core.Room;
using YPool.Client.Table;
using YPool.Client.Toolkit;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Tests;

/// <summary>Whole games in the real table windows, on the real server.</summary>
[Collection("windows")]
public sealed class TableWindowTests(ITestOutputHelper output)
{
    private static readonly TableOptions Unrated = new() { Rated = false };

    private void Save(YahooFrame frame, string name)
    {
        using var image = frame.Surface.Paint()!;
        using var bitmap = new SKBitmap(new SKImageInfo(image.Width, image.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        image.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0);
        output.WriteLine(Rendering.SaveComparison(bitmap, bitmap, name));
    }

    private static List<(Fixed X, Fixed Y)> Places(PoolTableWindow window) => [.. window.Client.Pool.Balls.Select(ball => (ball.X, ball.Y))];

    /// <summary>
    /// The table's buttons as commands (for the menu over the game on a phone, where the buttons can't be seen): each
    /// enabled as its button is, and running one is pressing it.
    /// </summary>
    [Fact]
    public void TheTablesButtonsAreCommandsForTheMenu()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, new TableOptions { Rated = true }, room.Enter("alice", null, ("intl_host", "help.example")));

        static YahooFrame FrameOf(PoolTableWindow window) => ((TableTitle)window.Shell).Frame!;

        static FrameCommand StartGame(PoolTableWindow window) =>
            Assert.Single(FrameOf(window).Commands, command => command.Label == window.StartGameButton.Caption);

        // Every button beside the game, named as it is; Start Game is there but not yet enabled.
        var alice = table.WindowOf("alice");
        var labels = FrameOf(alice).Commands.Select(command => command.Label).ToArray();
        Assert.Contains(alice.StartGameButton.Caption, labels);
        Assert.Contains(alice.StandButton.Caption, labels);
        Assert.Contains(alice.QuitButton.Caption, labels);
        Assert.Contains(alice.HelpButton!.Caption, labels);
        Assert.False(StartGame(alice).Enabled);

        table.Sit(0, "alice");
        var bob = table.Sit(1, "bob");
        Assert.True(StartGame(alice).Enabled);
        StartGame(alice).Run();
        StartGame(bob).Run();
        room.RunUntil(() => alice.Client.IsRunning && bob.Client.IsRunning, "the game");

        // They are still there after Quit and "Never Mind".
        var quit = Assert.Single(FrameOf(alice).Commands, command => command.Label == alice.QuitButton.Caption);
        quit.Run();
        Pointer.Click(alice.Questions.LeaveQuestion!.NeverMindButton);
        Assert.Contains(alice.QuitButton.Caption, FrameOf(alice).Commands.Select(command => command.Label));
    }

    /// <summary>A break from the real window: the cue pulled all the way back leaves with another power each game.</summary>
    [Fact]
    public void TheBreakPowerVariesInTheRealWindow()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Unrated, "alice", "bob");
        var speeds = new List<int>();

        for (var game = 0; game < 6; game++)
        {
            room.RunUntil(() => table.Windows.All(window => window.StartGameButton.IsEnabled), "a game can start");
            Pointer.Click(table.WindowOf("alice").StartGameButton);
            room.RunUntil(() => table.Windows.All(window => window.Client.IsRunning), "the game");
            room.RunFor(150);
            var shooter = table.Shooter;
            table.Pull(130);
            Assert.Equal(RulesPhase.Moving, shooter.Client.Pool.Phase);
            speeds.Add(Vectors.Length(shooter.Client.Pool.Engine.Now.Balls[0].Motion.Velocity));
            shooter.Resign();
            room.RunUntil(() => table.Windows.All(window => !window.Client.IsRunning), "the game is over");
        }

        Assert.DoesNotContain(0, speeds);
        Assert.Equal(speeds.Count, speeds.Distinct().Count());
    }

    /// <summary>
    /// The shooter's table got out of step, so the strike names another ball ahead than the server sees: the server refuses it and
    /// sends the table as it is. The balls are drawn once, where the server has them, and the cue is back on the cue ball.
    /// </summary>
    [Fact]
    public void AfterARefusedStrikeTheShooterStrikesAgain()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Unrated, "alice", "bob");
        table.Start();
        var shooter = table.Shooter;
        var watcher = table.Waiter;
        var area = shooter.PoolArea;
        var drawn = area.PoolAimer.Children.Count;
        var turn = table.State.Turn;

        Hold(shooter.Client.Pool, 1, new Vec(393 << 16, 60 << 16));
        table.Pull(80);
        Assert.Equal(RulesPhase.Moving, shooter.Client.Pool.Phase);
        room.RunUntil(() => shooter.Client.Pool.Phase == RulesPhase.Aiming, "the table is back");
        room.RunFor(300);

        Assert.Equal(turn, shooter.State.Turn);
        Assert.Equal(Places(watcher), Places(shooter));
        Assert.Equal(drawn, area.PoolAimer.Children.Count);
        Assert.True(area.Player.IsAiming && area.CueSprite is { IsVisible: true, IsOurs: true });
        var white = shooter.Client.Pool.Balls[0];
        Assert.Equal(10F, area.CueSprite.Tip.Distance(white.FloatX, white.FloatY), 2);
        Assert.All(area.BallSprites, sprite => Assert.True(sprite.Active));

        table.Pull(80);
        table.Settle(turn);
        Assert.Equal(Places(watcher), Places(shooter));
    }

    /// <summary>One table's idea of where a ball is, on this screen only.</summary>
    private static void Hold(ShownGame game, int ball, Vec place)
    {
        var table = game.Engine.Now;
        var balls = table.Balls;
        balls[ball] = balls[ball] with { Place = place };
        game.Engine.Load(table with { Balls = balls }, default, BallPositionKind.Placed, isRolling: false);
    }

    /// <summary>The one game here over a real connection and in real time, as it is played.</summary>
    [Fact]
    public async System.Threading.Tasks.Task TwoPlayersSitStartAndShoot()
    {
        await using var live = await LiveRoom.StartAsync(("alice", "ta"), ("bob", "tb"));
        PumpedContext.Run(context =>
        {
            var alice = live.SignIn(context, "alice", "ta");
            var bob = live.SignIn(context, "bob", "tb");
            var aliceWindow = live.OpenTable(context, alice, training: false);
            var title = Assert.IsType<TableTitle>(aliceWindow.Shell);
            Assert.True(title.Frame!.IsVisible);
            live.TickUntil(context, () => aliceWindow.IsHost, "alice hosts");
            Assert.False(aliceWindow.ChangePrivacyComboBox.Disabled);
            Assert.Contains("Host: alice", title.Frame.Title);

            bob.JoinTable(aliceWindow.Number);
            live.TickUntil(context, () => LiveRoom.WindowOf(bob) is not null, "bob's window");
            var bobWindow = LiveRoom.WindowOf(bob)!;
            live.TickUntil(context, () => aliceWindow.Container!.IdList.Find("bob", 0) is not null, "alice sees bob");

            aliceWindow.Sit(0);
            live.TickUntil(context, () => aliceWindow.MySitIndex == 0 && bobWindow.Sits[0]!.NameLabel.GetLine(0) == "alice", "alice sits");
            Assert.True(aliceWindow.StandButton.IsEnabled);
            Assert.False(bobWindow.Sits[0]!.SitButton.IsEnabled);
            Assert.True(bobWindow.Sits[1]!.SitButton.IsEnabled);
            bobWindow.Sit(1);
            live.TickUntil(context, () => bobWindow.MySitIndex == 1 && aliceWindow.Sits[1]!.NameLabel.GetLine(0) == "bob", "bob sits");
            live.TickUntil(context, () => aliceWindow.StartGameButton.IsEnabled && bobWindow.StartGameButton.IsEnabled, "a game can start");
            Save(title.Frame, "table_live_seated");

            Pointer.Click(aliceWindow.StartGameButton);
            live.TickUntil(context, () => aliceWindow.Client.IsRunning && bobWindow.Client.IsRunning, "the game");
            var shooter = aliceWindow.IsMyTurn() ? aliceWindow : bobWindow;
            var watcher = shooter == aliceWindow ? bobWindow : aliceWindow;
            Assert.True(shooter.PoolArea.CueSprite.IsVisible);
            Assert.False(watcher.IsMyTurn());
            Save(title.Frame, "table_live_started");

            // The shooter pulls the cue back and strikes; both tables run the shot and come back with a new turn.
            var turn = shooter.State.Turn;
            SimulatedTable.Pull(shooter, 70);
            live.TickUntil(context, () => shooter.State.Turn > turn && watcher.State.Turn > turn && shooter.Client.Pool.IsAiming && watcher.Client.Pool.IsAiming, "the shot is over", 30_000);
            Assert.Equal(Places(watcher), Places(shooter));
            Save(title.Frame, "table_live_after_shot");

            // Chat reaches the other window.
            bobWindow.SendChat("nice break");
            live.TickUntil(context, () => aliceWindow.Container!.ChatList.Items.Any(item => item.Cells[0].Contains("nice break")), "the chat");

            // Bob leaves: alice's window shows the free seat.
            bob.LeaveTable(aliceWindow.Number);
            live.TickUntil(context, () => LiveRoom.WindowOf(bob) is null && aliceWindow.Container!.IdList.Find("bob", 0) is null, "bob has left");
            Assert.Null(aliceWindow.Client.Seats[1]);
        });
    }

    [Fact]
    public void SmoothMotionDrawsBetweenStepsAndEndsOnTheEnginePositions()
    {
        var was = ClientSettings.SmoothMotion;
        ClientSettings.SmoothMotion = true;

        try
        {
            using var room = new SimulatedRoom();
            var table = new SimulatedTable(room, Unrated, "alice", "bob");
            table.Start();

            // Display frames come between the 15 ms steps, as on a faster screen.
            var between = 0;
            room.Stepped = () =>
            {
                FrameClock.RaiseFrame(room.Now + 7);

                between += table.Windows.Sum(window => window.PoolArea.BallSprites.Count(sprite => IsElsewhere(sprite)));
            };
            table.Shoot(100);
            room.RunFor(300);
            room.Stepped = null;
            Assert.True(between > 0, "no ball was ever drawn between engine steps");

            // Once everything stopped, every ball is exactly where the original draws it.
            Assert.All(table.Windows, window => Assert.DoesNotContain(window.PoolArea.BallSprites, sprite => IsElsewhere(sprite)));

            output.WriteLine($"{between} ball-frames drawn between steps");
        }
        finally
        {
            ClientSettings.SmoothMotion = was;
        }
    }

    /// <summary>The ball isn't drawn where the engine has it, but on its way there.</summary>
    private static bool IsElsewhere(BallSprite sprite) =>
        sprite.Active && (sprite.CentreX, sprite.CentreY) != ((int)sprite.Ball.X.ToFloat(), (int)sprite.Ball.Y.ToFloat());
}
