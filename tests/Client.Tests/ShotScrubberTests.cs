using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Client.Room;
using YPool.Client.Table;
using YPool.Client.Toolkit.Input;
using YPool.Common.Pool;
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>
/// The shot recorder's scrubber and Back button: the table shows the replay at any engine step, forwards or
/// backwards, exactly as the replay played it (baselines/shots/ypool-shots-pass-through-repro.json).
/// </summary>
[Collection("windows")]
public class ShotScrubberTests
{
    private static ShotCapture Shot() =>
        ShotCaptureFile.Read(File.ReadAllBytes(Path.Combine(TestData.BaselinesDirectory, "shots", "ypool-shots-pass-through-repro.json"))).Single();

    private static RoomTestHost Host(ShotCapture capture)
    {
        var recorder = new ShotRecorder();
        recorder.AddRange([capture]);
        var host = new RoomTestHost(create: (parameters, http) => new RoomApplet(parameters, http, new ClientOptions { ShotRecorder = recorder }));
        host.Applet.Start();

        return host;
    }

    /// <summary>The viewer's balls (raw positions and pocket), as the replay's frames record them.</summary>
    private static int[] Balls(ShownGame game)
    {
        var balls = new int[game.Balls.Length * 3];

        foreach (var ball in game.Balls)
        {
            balls[3 * ball.Index] = ball.X.Raw;
            balls[3 * ball.Index + 1] = ball.Y.Raw;
            balls[3 * ball.Index + 2] = ball.PocketIndex;
        }

        return balls;
    }

    [Fact]
    public void TheScrubberShowsTheReplayAtAnyStep()
    {
        var capture = Shot();
        var frames = capture.Replay(recordFrames: true).Frames;
        using var host = Host(capture);
        var frame = ShotRecorderFrame.Open(host.Applet)!;
        host.Paint(frame);

        // A track over every step, marked where something happened; before the strike it shows step 0.
        Assert.Equal(frames.Count - 1, frame.Scrubber.Maximum);
        Assert.True(frame.Scrubber.IsEnabled);
        Assert.Equal(0, frame.ShownStep);

        // Forwards, backwards and forwards again: the same balls as the replay at that step.
        foreach (var step in new[] { 40, 90, 12, 0, 56, frames.Count - 1, 3 })
        {
            frame.SeekTo(step);
            Assert.Equal(step, frame.ShownStep);
            Assert.Equal(step, frame.Scrubber.Value);
            Assert.Equal(frames[step], Balls(frame.ViewerGame!));
            Assert.False(frame.IsPlaying);
        }

        // Back goes one step back; Step one forward.
        frame.SeekTo(57);
        frame.StepBack();
        Assert.Equal(56, frame.ShownStep);
        Assert.Equal(frames[56], Balls(frame.ViewerGame!));
        frame.StepOnce();
        Assert.Equal(57, frame.ShownStep);
        Assert.Equal(frames[57], Balls(frame.ViewerGame!));

        // After shows the end of the shot; Before its start.
        frame.Action(new ActionEvent(frame.AfterButton));
        Assert.Equal(frame.Scrubber.Maximum, frame.Scrubber.Value);
        frame.StepBack();
        Assert.Equal(frame.Scrubber.Maximum - 1, frame.ShownStep);
        Assert.Equal(frames[^2], Balls(frame.ViewerGame!));
        frame.Action(new ActionEvent(frame.BeforeButton));
        Assert.Equal(0, frame.Scrubber.Value);
    }

    [Fact]
    public void PressingAndDraggingAlongTheTrackMovesToTheStepUnderThePointer()
    {
        var capture = Shot();
        var frames = capture.Replay(recordFrames: true).Frames;
        using var host = Host(capture);
        var frame = ShotRecorderFrame.Open(host.Applet)!;
        host.Paint(frame);
        var scrubber = frame.Scrubber;
        Assert.True(scrubber.Width > 100);

        var steps = new List<int>();

        foreach (var (kind, x) in new[] { (MouseEventKind.Down, scrubber.Width / 4), (MouseEventKind.Drag, scrubber.Width / 2), (MouseEventKind.Drag, scrubber.Width / 3), (MouseEventKind.Up, scrubber.Width / 3) })
        {
            scrubber.DoEvent(new MouseEvent(scrubber, 0, kind, x, 8));
            Assert.Equal(scrubber.StepAt(x), frame.ShownStep);
            Assert.Equal(frames[frame.ShownStep], Balls(frame.ViewerGame!));
            steps.Add(frame.ShownStep);
        }

        Assert.Equal(3, steps.Distinct().Count());
        Assert.Equal(0, scrubber.StepAt(0));
        Assert.Equal(scrubber.Maximum, scrubber.StepAt(scrubber.Width));
    }
}
