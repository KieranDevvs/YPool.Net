using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Common.Numerics;
using YPool.Common.Pool;

namespace YPool.Client.Core.Tests;

/// <summary>The shot recorder, on two real clients playing on the real server (in process).</summary>
public class ShotRecorderTests
{
    private readonly InProcessServer _server = new();

    private sealed record Players(
        PoolTableClient AliceTable, ShotRecorder AliceShots,
        PoolTableClient BobTable, ShotRecorder BobShots)
    {
        public PoolTableClient Shooter => AliceTable.IsMyTurn ? AliceTable : BobTable;
    }

    private Players Start(int capacity = ShotRecorder.DefaultCapacity, bool aliceRecords = true)
    {
        var aliceShots = new ShotRecorder(capacity) { Enabled = aliceRecords };
        var bobShots = new ShotRecorder(capacity);
        var alice = _server.Connect("alice", options: new ClientOptions { NextRandom = _ => 0, ShotRecorder = aliceShots });
        var bob = _server.Connect("bob", options: new ClientOptions { NextRandom = _ => 0, ShotRecorder = bobShots });

        PoolTableClient? aliceTable = null;
        PoolTableClient? bobTable = null;
        alice.Room.JoinedTable += tableClient => aliceTable = tableClient;
        bob.Room.JoinedTable += tableClient => bobTable = tableClient;

        alice.Room.CreateTable(new TableOptions());
        _server.RunUntil(() => aliceTable is not null, 2_000);
        aliceTable!.Sit(0);
        _server.RunUntil(() => aliceTable.MySeat == 0, 2_000);
        bob.Room.JoinAndSit(aliceTable.Number, 1);
        _server.RunUntil(() => bobTable?.MySeat == 1 && aliceTable.Seats[1] is not null, 2_000);

        _server.RunUntil(() => aliceTable.CanStart && bobTable!.CanStart, 10_000);
        aliceTable.StartGame();
        bobTable!.StartGame();
        _server.RunUntil(() => aliceTable.IsRunning && bobTable.IsRunning, 2_000);

        return new Players(aliceTable, aliceShots, bobTable, bobShots);
    }

    /// <summary>The shooter hits the cue ball at the first ball on the table, then everything settles.</summary>
    private void Shoot(Players players, int power = 70)
    {
        var table = players.Shooter;
        var cue = table.Pool.GetBall(0);
        var target = table.Pool.Balls.First(ball => ball.Index != 0 && !ball.InSlot);
        var deltaX = target.X.Raw - (long)cue.X.Raw;
        var deltaY = target.Y.Raw - (long)cue.Y.Raw;
        var pull = Fixed.FromInt(power).Raw / Math.Sqrt(deltaX * (double)deltaX + deltaY * (double)deltaY);
        var cueTip = new YIPoint(Fixed.FromRaw((int)(cue.X.Raw - deltaX * pull)), Fixed.FromRaw((int)(cue.Y.Raw - deltaY * pull)));

        var turnNumber = table.Pool.TurnNumber;
        Assert.True(table.Strike(new ShotRequest(0, cueTip, new YIPoint(), new YIPoint(), -1, power)));
        _server.RunUntil(() => players.AliceTable.Pool.TurnNumber > turnNumber && players.BobTable.Pool.TurnNumber > turnNumber
            && players.AliceTable.Pool.Phase == GamePhase.Aiming && players.BobTable.Pool.Phase == GamePhase.Aiming
            && (players.AliceShots.Captures.Count == 0 || players.AliceShots.Captures[^1].Server is not null)
            && players.BobShots.Captures[^1].Server is not null, 60_000);
    }

    [Fact]
    public void BothPlayersRecordTheShotAndItsReplayMatchesTheServer()
    {
        var players = Start();
        var shooterName = players.Shooter == players.AliceTable ? "alice" : "bob";
        Shoot(players);

        foreach (var (shots, isShooter) in new[] { (players.AliceShots, shooterName == "alice"), (players.BobShots, shooterName == "bob") })
        {
            var capture = Assert.Single(shots.Captures);
            Assert.Equal(isShooter, capture.Mine);
            Assert.Equal(shooterName, capture.Shooter);
            Assert.Equal(isShooter, capture.Requested is not null);
            Assert.Equal(players.AliceTable.Number, capture.Table);
            Assert.Equal("8-ball", capture.GameType);
            Assert.NotNull(capture.Server);
            Assert.Equal(capture.ServerBeforeLocalStop, capture.Local is null);
            Assert.Equal(capture.ServerBeforeLocalStop, capture.After is null);
            Assert.NotNull(capture.LocalTicks);
            Assert.False(capture.Interrupted);
            Assert.InRange(capture.Strike.Power(capture.RestoreBefore().GetBall(0)), 1, 200);

            // Replaying from the captured state reproduces the server's result exactly.
            var replay = capture.Replay();
            Assert.True(replay.Accepted && replay.Stopped);
            Assert.Empty(replay.Outcome!.Differences(capture.Server!));
            Assert.Equal(replay.Ticks + 1, replay.Frames.Count);
            Assert.Contains(replay.Events, replayEvent => replayEvent.What.StartsWith("collision with ball", StringComparison.Ordinal));

            if (!capture.ServerBeforeLocalStop)
            {
                Assert.Empty(capture.ServerDifferences);
                Assert.Equal(capture.LocalTicks, replay.Ticks);
            }
        }

        // The shooter's own simulation ran to the end before the server answered.
        var mine = (shooterName == "alice" ? players.AliceShots : players.BobShots).Captures[0];
        Assert.False(mine.ServerBeforeLocalStop);
        Assert.InRange(mine.SizeBytes, 1_000, 20_000);
    }

    [Fact]
    public void TheWindowDropsTheOldestShot()
    {
        var players = Start(capacity: 2);

        for (var i = 0; i < 3; i++)
        {
            Shoot(players);
        }

        Assert.Equal([2L, 3L], players.BobShots.Captures.Select(capture => capture.Number));
        Assert.Equal(2, players.AliceShots.Captures.Count);
    }

    [Fact]
    public void NothingIsRecordedWhenOff()
    {
        var players = Start(aliceRecords: false);
        Shoot(players);
        Assert.Empty(players.AliceShots.Captures);
        Assert.Single(players.BobShots.Captures);
    }

    [Fact]
    public void ExportedShotsReadBackExactly()
    {
        var players = Start();
        Shoot(players);
        Shoot(players);
        var captures = players.BobShots.Captures;
        var file = ShotCaptureFile.Write(captures, includeFrames: true, new DateTime(2026, 10, 26, 12, 0, 0, DateTimeKind.Utc));
        var text = Encoding.UTF8.GetString(file);
        Assert.Contains("\"format\": \"ypool-shots\"", text);
        Assert.Contains("\"angleDegrees\"", text);
        Assert.Contains("\"frames\"", text);

        var read = ShotCaptureFile.Read(file);
        Assert.Equal(captures.Count, read.Count);

        for (var i = 0; i < read.Count; i++)
        {
            var original = captures[i];
            var readBack = read[i];
            Assert.Equal(original.Number, readBack.Number);
            Assert.Equal(original.Shooter, readBack.Shooter);
            Assert.Equal(original.Mine, readBack.Mine);
            Assert.Equal(original.Before.Bytes.ToArray(), readBack.Before.Bytes.ToArray()); // the exact state survives the file
            Assert.Equal(original.Strike, readBack.Strike with { CueTip = original.Strike.CueTip, EnglishOffset = original.Strike.EnglishOffset, FirstContact = original.Strike.FirstContact });
            Assert.Equal((original.Strike.CueTip.X, original.Strike.CueTip.Y), (readBack.Strike.CueTip.X, readBack.Strike.CueTip.Y));
            Assert.Empty(original.Server!.Differences(readBack.Server!));
            Assert.Equal(original.Local is null, readBack.Local is null);

            if (original.Local is not null)
            {
                Assert.Empty(original.Local.Differences(readBack.Local!));
            }

            Assert.Empty(original.Replay(false).Outcome!.Differences(readBack.Replay(false).Outcome!));
        }

        Assert.Throws<InvalidDataException>(() => ShotCaptureFile.Read("{\"format\":\"other\"}"u8));
        Assert.Throws<InvalidDataException>(() => ShotCaptureFile.Read("not json"u8));
    }

    [Fact]
    public void TheSummaryDescribesTheShot()
    {
        var players = Start();
        Shoot(players);
        var capture = players.BobShots.Captures[0];
        var text = ShotCaptureFile.Describe(capture, capture.Replay(false));
        Assert.Contains("Shot 1, table", text);
        Assert.Contains("angle", text);
        Assert.Contains("power", text);
        Assert.Contains("The server agreed.", text);
    }

    /// <summary>
    /// The original game's desync, fixed. The first shot ends with two balls overlapping (ball 3 is 16 px from
    /// ball 6). Originally the server took its result before separating them, and each engine then separated them at
    /// a different moment, so the first shooter's table ended 41 px out of step with the server's and its view of the
    /// next shot ended differently (balls then jumped to the server's positions). Now every engine separates them
    /// before the stop is reported, so the server's result includes it and every table agrees.
    /// </summary>
    [Fact]
    public void TablesStayInStepWhenAShotEndsWithBallsOverlapping()
    {
        var players = Start();
        Shoot(players);
        var first = players.AliceShots.Captures[0];
        var firstReplay = first.Replay(false);
        // Separated as the table settled: nudged apart (docs/divergences.md row 56), or pushed clear as before.
        Assert.Contains(firstReplay.Events, replayEvent => replayEvent.Ball == 3
            && (replayEvent.What == "nudged apart" || replayEvent.What.StartsWith("shift from intersect", StringComparison.Ordinal)));
        Shoot(players, 100);

        foreach (var capture in players.AliceShots.Captures.Concat(players.BobShots.Captures))
        {
            Assert.Empty(capture.MovedSinceLastResult);
            Assert.Empty(capture.ServerDifferences);
            Assert.Empty(capture.Replay(false).Outcome!.Differences(capture.Server!));
        }

        // Both tables ended where the server's last result put them.
        foreach (var table in new[] { players.AliceTable, players.BobTable })
        {
            Assert.All(players.AliceShots.Captures[^1].Server!.Balls, ballPosition => Assert.Equal((ballPosition.X, ballPosition.Y), (table.Pool.GetBall(ballPosition.Index).X, table.Pool.GetBall(ballPosition.Index).Y)));
        }
    }
}
