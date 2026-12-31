using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using SkiaSharp;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Client.Room;
using YPool.Client.Table;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;
using YPool.Common.Numerics;
using YPool.Common.Pool;

namespace YPool.Client.Tests;

/// <summary>
/// The table window's Options (the shot recorder window), end to end: real room applets on the real server play a shot, then the
/// recorder shows it, replays it and exports it.
/// </summary>
[Collection("windows")]
public sealed class ShotRecorderWindowTests(ITestOutputHelper output) : IDisposable
{
    public void Dispose()
    {
        ClientPlatform.SaveFile = null;
        ClientPlatform.OpenFile = null;
    }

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

    private static void Press(YahooComponent component) => component.DoEvent(new ActionEvent(component));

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

    private static List<(Fixed, Fixed, int)> Balls(ShownGame game) =>
        game.Balls.Select(ball => (ball.X, ball.Y, (int)ball.PocketIndex)).ToList();

    /// <summary>What is on the recorder's table, and how the shot went there, is what the server had (nothing listed).</summary>
    private static List<string> DifferencesFromServer(ShotCapture capture, ShotRecorderFrame frame) =>
        [.. capture.DifferencesFromServer(ShotOutcome.Of(frame.ViewerGame!), capture.PutBack)];

    [Fact]
    public void TheRecorderShowsReplaysAndExportsTheShot()
    {
        using var room = new SimulatedRoom();
        var aliceShots = new ShotRecorder();
        var alice = room.Enter("alice", aliceShots, ("intl_host", "help.example"));
        var table = new SimulatedTable(room, new TableOptions { Rated = false }, alice);
        var aliceWindow = table.Sit(0, "alice");
        var bobWindow = table.Sit(1, "bob");

        // Options sits above Help and Quit; a client without a recorder has none (and the original layout).
        Pointer.Lay(aliceWindow.QuitButton);
        Assert.NotNull(aliceWindow.OptionsButton);
        Assert.Null(bobWindow.OptionsButton);
        Assert.True(Top(aliceWindow.OptionsButton!) < Top(aliceWindow.HelpButton!));
        Assert.Equal(Top(aliceWindow.HelpButton!), Top(aliceWindow.QuitButton));

        table.Start();
        var shooter = table.Shooter;
        table.Shoot(90);
        room.RunUntil(() => aliceShots.Captures.Count == 1 && aliceShots.Captures[0].Server is not null, "the shot is recorded");

        var capture = aliceShots.Captures[0];
        Assert.Equal(shooter == aliceWindow, capture.Mine);

        // Options opens the recorder on the latest shot, as it was before the strike.
        aliceWindow.ProcessEvent(new ActionEvent(aliceWindow.OptionsButton));
        var frame = Assert.IsType<ShotRecorderFrame>(alice.ShotRecorderWindow);
        Assert.True(frame.IsVisible);
        Assert.Same(capture, frame.Current);

        Assert.Contains(frame.DetailLines, line => line.StartsWith("Shot 1, table", StringComparison.Ordinal));
        Assert.Contains(frame.DetailLines, line => line.Contains("The server agreed.", StringComparison.Ordinal));

        var before = capture.RestoreBefore();
        Assert.Equal(Balls(before), Balls(frame.ViewerGame!));

        room.Step();
        Save(frame, "shot_recorder_before");

        // Replay: the viewer's own game plays the shot and ends where the server's result did.
        frame.TogglePlay();
        Assert.True(frame.IsPlaying);
        room.RunUntil(() => !frame.IsPlaying, "the replay is over", 30_000);
        Assert.Empty(DifferencesFromServer(capture, frame));
        Save(frame, "shot_recorder_after_replay");

        // After shows the end state; Before goes back; Step runs one engine step at a time.
        frame.Action(new ActionEvent(frame.AfterButton));
        Assert.Equal(Balls(capture.RestoreBefore()), Balls(before));
        Assert.Empty(ShotOutcome.Of(frame.ViewerGame!).Differences(capture.Local!));
        // Server puts the balls where the server's result left them.
        frame.Action(new ActionEvent(frame.ServerButton));
        Assert.All(capture.Server!, position => Assert.Equal((position.X, position.Y), (frame.ViewerGame!.Balls[position.Index].X, frame.ViewerGame.Balls[position.Index].Y)));
        frame.Action(new ActionEvent(frame.BeforeButton));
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
        frame.Action(new ActionEvent(frame.ExportShotButton));
        room.RunUntil(() => saved is not null, "the export");
        Assert.StartsWith("ypool-shot-1-", savedName);
        var read = Assert.Single(ShotCaptureFile.Read(saved));
        Assert.Equal(Balls(before), Balls(read.RestoreBefore()));
        Assert.Equal(capture.Strike, read.Strike);

        // Open asks first, since importing replaces the recorded shots: No leaves them, Yes replaces them.
        var opened = 0;
        ClientPlatform.OpenFile = () =>
        {
            opened++;
            return Task.FromResult<byte[]?>(saved);
        };
        frame.Action(new ActionEvent(frame.OpenButton));
        var question = Assert.IsType<YesNoDialog>(frame.OpenConfirmation);
        Assert.Contains(question, frame.Container!.Children);
        frame.Action(new ActionEvent(frame.OpenButton)); // one question at a time
        Assert.Single(frame.Container.Children.OfType<YesNoDialog>());

        Press(Button(question, "No"));
        Assert.Null(frame.OpenConfirmation);
        Assert.DoesNotContain(question, frame.Container.Children);
        Assert.Equal(0, opened);
        Assert.Same(capture, Assert.Single(aliceShots.Captures));

        frame.Action(new ActionEvent(frame.OpenButton));
        Press(Button(frame.OpenConfirmation!, "Yes"));
        room.RunUntil(() => opened == 1 && aliceShots.Captures.Count == 1 && aliceShots.Captures[0] != capture, "the import");
        Assert.Equal(Balls(before), Balls(aliceShots.Captures[0].RestoreBefore()));
        Assert.Same(aliceShots.Captures[0], frame.Current);
        Assert.Empty(frame.Container.Children.OfType<YesNoDialog>());

        // With nothing recorded there is nothing to lose, so Open doesn't ask.
        aliceShots.Clear();
        frame.Action(new ActionEvent(frame.OpenButton));
        Assert.Null(frame.OpenConfirmation);
        room.RunUntil(() => opened == 2 && aliceShots.Captures.Count == 1, "the import into an empty recorder");

        // Clear empties the recorder.
        frame.Action(new ActionEvent(frame.ClearButton));
        Assert.Empty(aliceShots.Captures);
        Assert.Null(frame.Current);

        // Record shots off: the setting reaches the recorder.
        bool? changed = null;
        aliceShots.EnabledChanged += on => changed = on;
        frame.RecordCheckBox.SetChecked(false);
        frame.Action(new ActionEvent(frame.RecordCheckBox));
        Assert.False(aliceShots.Enabled);
        Assert.False(changed);
    }

    /// <summary>A practice table: sit, start, and send the cue ball at the first ball.</summary>
    private static PoolTableWindow PracticeShot(SimulatedRoom room, RoomApplet applet, ShotRecorder shots, bool nineBall)
    {
        var before = shots.Captures.Count;
        var table = new SimulatedTable(room, new TableOptions { Rated = false, Training = true, NineBall = nineBall }, applet);
        var window = table.Sit(0, applet.MyId!);
        table.Start();
        table.Shoot(90);
        room.RunUntil(() => shots.Captures.Count == before + 1 && shots.Captures[^1].Server is not null, "the shot is recorded");

        return window;
    }

    /// <summary>The colour on screen of a spot of felt (left of the head string, clear of the balls).</summary>
    private static SKColor Felt(SimulatedRoom room, ShotRecorderFrame frame)
    {
        room.RunFor(150);
        using var image = frame.Surface.Paint()!;
        using var bitmap = new SKBitmap(new SKImageInfo(image.Width, image.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        image.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0);
        var area = frame.Area!;

        return bitmap.GetPixel(area.PoolAimer.GetWorldLeft(frame.Container!) + 105, area.PoolAimer.GetWorldTop(frame.Container!) + 220);
    }

    /// <summary>A full recorder drops its oldest shot for each new one: the shot being looked at stays the one that is replayed and saved.</summary>
    [Fact]
    public void AFullRecorderKeepsShowingTheSameShot()
    {
        using var room = new SimulatedRoom();
        var shots = new ShotRecorder(capacity: 3);
        var alice = room.Enter("alice", shots);
        var window = PracticeShot(room, alice, shots, nineBall: false);
        window.ProcessEvent(new ActionEvent(window.OptionsButton));
        var frame = Assert.IsType<ShotRecorderFrame>(alice.ShotRecorderWindow);
        var shot = shots.Captures[0];

        void Again() => shots.AddRange([ShotCaptureFile.Read(ShotCaptureFile.Write([shot], includeFrames: false, DateTime.UnixEpoch))[0]]);

        Again();
        Again();
        frame.Show(1);
        var shown = frame.Current;
        Again();
        Assert.Same(shown, frame.Current);
        Assert.Same(shots.Captures[0], shown);

        // Once it is gone itself, the oldest there is takes its place.
        Again();
        Assert.Same(shots.Captures[0], frame.Current);
    }

    /// <summary>
    /// A 9-ball training shot, then (on a new table) an 8-ball training shot, with the recorder open: the window
    /// changes to a table for the other game. It used to be left unlaid out (no table drawn, its controls piled up
    /// in the corner), because the window only lays itself out again when its size changes.
    /// </summary>
    [Fact]
    public void TheTableIsLaidOutAgainWhenTheGameTypeChanges()
    {
        using var room = new SimulatedRoom();
        var shots = new ShotRecorder();
        var alice = room.Enter("alice", shots);
        var nineBall = PracticeShot(room, alice, shots, nineBall: true);
        nineBall.ProcessEvent(new ActionEvent(nineBall.OptionsButton));
        var frame = Assert.IsType<ShotRecorderFrame>(alice.ShotRecorderWindow);

        var first = frame.Area!;
        var felt = Felt(room, frame);
        Assert.True(felt.Green > felt.Red + 40, $"felt: {felt}");
        (int, int, int, int) bounds = (first.Left, first.Top, first.Width, first.Height);
        Assert.True(first.Width > 400 && first.Height > 200);

        nineBall.Hide();
        room.RunUntil(() => SimulatedRoom.WindowOf(alice) is null, "alice has left the table");

        PracticeShot(room, alice, shots, nineBall: false);
        Assert.Same(shots.Captures[1], frame.Current); // following the newest shot
        var second = frame.Area!;
        Assert.NotSame(first, second);
        Assert.Equal(bounds, (second.Left, second.Top, second.Width, second.Height));
        Assert.Equal((first.PoolAimer.Width, first.PoolAimer.Height), (second.PoolAimer.Width, second.PoolAimer.Height));
        Assert.Equal(felt, Felt(room, frame)); // the table is drawn

        // Back to the 9-ball shot and forward again: the same table each time.
        frame.Show(0);
        Assert.Equal(bounds, (frame.Area!.Left, frame.Area.Top, frame.Area.Width, frame.Area.Height));
        Assert.Equal(felt, Felt(room, frame));
        frame.Show(1);
        Assert.Equal(felt, Felt(room, frame));
        frame.TogglePlay();
        room.RunUntil(() => !frame.IsPlaying, "the replay is over", 30_000);
        Assert.Empty(DifferencesFromServer(shots.Captures[1], frame));
    }
}
