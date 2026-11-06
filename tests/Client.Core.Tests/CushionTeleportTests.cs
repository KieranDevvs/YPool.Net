using System;
using System.IO;
using System.Linq;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Common.Pool;
using YPool.Server.Tests;

namespace YPool.Client.Core.Tests;

/// <summary>
/// A ball jumped through another (baselines/shots/ypool-shots-cushion-teleport-repro.json, an 8-ball shot): ball 4,
/// rolling along the top cushion, was knocked into it by ball 9 and ended the tick inside it. The engine's fix-up
/// pushed it towards the centre until it was clear of every ball, which took it through ball 9 to its far side, 40
/// pixels in one tick (docs/divergences.md row 54).
/// </summary>
public class CushionTeleportTests
{
    private static ShotCapture Shot()
    {
        var path = Path.Combine(TestData.BaselinesDirectory, "shots", "ypool-shots-cushion-teleport-repro.json");

        return ShotCaptureFile.Read(File.ReadAllBytes(path)).Single();
    }

    [Fact]
    public void ABallKnockedIntoTheCushionIsPutBackOnIt()
    {
        var replay = Shot().Replay(recordFrames: true);

        Assert.Empty(replay.Suspicious);
        var putBack = Assert.Single(replay.Events, replayEvent => replayEvent.What == "put back inside the cushion");
        Assert.Equal((97, 4), (putBack.Tick, putBack.Ball));

        // Back on the cushion it went into, touching the ball that knocked it there, not through it.
        var frame = replay.Frames[97];
        Assert.InRange(frame[3 * 4] / 65536.0, 471, 472.5);
        Assert.Equal(45.0, frame[3 * 4 + 1] / 65536.0, 3);
        Assert.True(Closest(replay, 4, 9) >= 19.9, $"balls 4 and 9 came {Closest(replay, 4, 9):F2} px apart");
        Assert.True(LongestStep(replay, 4) < 3, $"ball 4 moved {LongestStep(replay, 4):F2} px in a tick");
        Assert.True(replay.Stopped);
    }

    [Fact]
    public void TheOriginalPushedItThroughTheOtherBall()
    {
        var capture = Shot();
        var game = capture.RestoreBefore();
        game.Context.LegacyOutOfBoundsFix = true;
        var strike = capture.Strike;
        Assert.True(game.DoStrike(strike.Turn, strike.Index, strike.CueTip.NewCopy(), strike.EnglishOffset.NewCopy(),
            strike.FirstContact.NewCopy(), strike.HintBall));
        game.Engine.Active = true;
        var longest = 0.0;

        for (var tick = 0; tick < 100; tick++)
        {
            var (x, y) = (game.Balls[4].X.Raw, game.Balls[4].Y.Raw);
            game.Engine.HandleTimer(15);
            longest = Math.Max(longest, Distance(x, y, game.Balls[4].X.Raw, game.Balls[4].Y.Raw));
        }

        Assert.InRange(longest, 39, 41);
    }

    /// <summary>The closest the two balls' centres came while both were on the table (pixels).</summary>
    private static double Closest(ShotReplay replay, int first, int second) => replay.Frames
        .Where(frame => frame[3 * first + 2] < 0 && frame[3 * second + 2] < 0)
        .Min(frame => Distance(frame[3 * first], frame[3 * first + 1], frame[3 * second], frame[3 * second + 1]));

    /// <summary>The furthest the ball moved between two frames (pixels).</summary>
    private static double LongestStep(ShotReplay replay, int ball) => replay.Frames
        .Zip(replay.Frames.Skip(1))
        .Max(pair => Distance(pair.First[3 * ball], pair.First[3 * ball + 1], pair.Second[3 * ball], pair.Second[3 * ball + 1]));

    private static double Distance(int firstX, int firstY, int secondX, int secondY)
    {
        var deltaX = (firstX - (double)secondX) / 65536;
        var deltaY = (firstY - (double)secondY) / 65536;

        return Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
    }
}
