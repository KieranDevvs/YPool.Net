using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Common.Pool;

namespace YPool.Client.Core.Tests;

/// <summary>The shot recorder, on two real clients playing on the real server (in process).</summary>
public class ShotRecorderTests
{
    private readonly InProcessServer _server = new();

    private PlayedTable Start()
    {
        var played = new PlayedTable(_server, new TableOptions(), recording: true, "alice", "bob");
        played.Start();

        return played;
    }

    [Fact]
    public void BothPlayersRecordTheShotAndItsReplayMatchesTheServer()
    {
        var played = Start();
        var shooter = played.Shooter;
        Assert.True(played.Shoot(70));

        foreach (var guest in played.Guests)
        {
            var capture = Assert.Single(guest.Shots!.Captures);
            Assert.Equal(guest == shooter, capture.Mine);
            Assert.Equal(shooter.Name, capture.Shooter);
            Assert.Equal(played.Number, capture.Table);
            Assert.Equal("8-ball", capture.GameType);
            Assert.NotNull(capture.Server);
            Assert.NotNull(capture.LocalTicks);
            Assert.False(capture.Interrupted);
            Assert.InRange(capture.Strike.Power(), 59.99, 60.01);

            // Replaying from the captured state reproduces the server's result exactly.
            var replay = capture.Replay();
            Assert.True(replay.Accepted && replay.Stopped);
            Assert.Empty(capture.DifferencesFromServer(replay.Outcome!, replay.PutBack));
            Assert.Equal(replay.Steps + 1, replay.Frames.Count);
            Assert.Contains(replay.Events, replayEvent => replayEvent.What.StartsWith("collision with ball", StringComparison.Ordinal));

            // The news of its end waited for it to end here.
            Assert.False(capture.ServerBeforeLocalStop);
            Assert.NotNull(capture.Local);
            Assert.Empty(capture.ServerDifferences);
            Assert.Equal(capture.LocalTicks, replay.Ticks);
            Assert.InRange(capture.SizeBytes, 1_000, 20_000);
        }
    }

    [Fact]
    public void TheWindowDropsTheOldestShot()
    {
        var played = Start();
        Assert.True(played.Shoot(70));
        var shots = played.Guests[1].Shots!;
        var small = new ShotRecorder(capacity: 2);
        small.AddRange([shots.Captures[0], shots.Captures[0], ShotCapture.Made(9, shots.Captures[0].Before, shots.Captures[0].Strike)]);
        Assert.Equal([1L, 9L], small.Captures.Select(capture => capture.Number));
    }

    [Fact]
    public void NothingIsRecordedWhenOff()
    {
        var played = Start();
        played.Guests[0].Shots!.Enabled = false;
        Assert.True(played.Shoot(70));
        Assert.Empty(played.Guests[0].Shots!.Captures);
        Assert.Single(played.Guests[1].Shots!.Captures);
    }

    [Fact]
    public void ExportedShotsReadBackExactly()
    {
        var played = Start();
        Assert.True(played.Shoot(70));
        Assert.True(played.Shoot(70));
        var captures = played.Guests[1].Shots!.Captures;
        var time = new DateTime(2026, 10, 26, 12, 0, 0, DateTimeKind.Utc);
        var file = ShotCaptureFile.Write(captures, includeFrames: true, time);
        var text = Encoding.UTF8.GetString(file);
        Assert.Contains("\"format\": \"ypool-shots\"", text);
        Assert.Contains("\"angleDegrees\"", text);
        Assert.Contains("\"frames\"", text);

        var read = ShotCaptureFile.Read(file);
        Assert.Equal(captures.Count, read.Count);
        Assert.Equal(file, ShotCaptureFile.Write(read, includeFrames: true, time)); // the exact tables survive the file

        for (var i = 0; i < read.Count; i++)
        {
            var original = captures[i];
            var readBack = read[i];
            Assert.Equal(original.Number, readBack.Number);
            Assert.Equal(original.Shooter, readBack.Shooter);
            Assert.Equal(original.Mine, readBack.Mine);
            Assert.Equal(original.Before.Rules, readBack.Before.Rules);
            Assert.Equal(original.Strike, readBack.Strike);
            Assert.Equal(original.Server, readBack.Server);
            Assert.Equal(original.PutBack, readBack.PutBack);
            Assert.Empty(original.Local!.Differences(readBack.Local!));
            Assert.Empty(original.Replay(false).Outcome!.Differences(readBack.Replay(false).Outcome!));
        }

        Assert.Throws<InvalidDataException>(() => ShotCaptureFile.Read("{\"format\":\"other\"}"u8));
        Assert.Throws<InvalidDataException>(() => ShotCaptureFile.Read("not json"u8));
    }

    [Fact]
    public void TheSummaryDescribesTheShot()
    {
        var played = Start();
        Assert.True(played.Shoot(70));
        var capture = played.Guests[1].Shots!.Captures[0];
        var text = ShotCaptureFile.Describe(capture, capture.Replay(false));
        Assert.Contains("Shot 1, table", text);
        Assert.Contains("angle", text);
        Assert.Contains("power", text);
        Assert.Contains("The server agreed.", text);
    }

    /// <summary>
    /// The original game's desync, fixed. A shot could end with two balls overlapping, and the server took its result before
    /// separating them; each engine then separated them at a different moment, so the first shooter's table ended 41 px out of step
    /// with the server's, and its view of the next shot ended differently (balls then jumped to the server's positions).
    /// </summary>
    [Fact]
    public void TablesStayInStep()
    {
        var played = Start();
        Assert.True(played.Shoot(70));
        Assert.True(played.Shoot(100));

        foreach (var capture in played.Guests.SelectMany(guest => guest.Shots!.Captures))
        {
            Assert.Empty(capture.MovedSinceLastResult);
            Assert.Empty(capture.ServerDifferences);
            var replay = capture.Replay(false);
            Assert.Empty(capture.DifferencesFromServer(replay.Outcome!, replay.PutBack));
        }

        // Both tables ended where the server's last result put them.
        foreach (var guest in played.Guests)
        {
            Assert.All(played.Guests[0].Shots!.Captures[^1].Server!, place => Assert.True(BallPosition.Of(guest.Table.Pool.Balls[place.Index]).IsAt(place)));
        }
    }
}
