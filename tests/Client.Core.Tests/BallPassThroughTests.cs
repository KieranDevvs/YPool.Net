using System;
using System.IO;
using System.Linq;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Common.Pool;
using YPool.Server.Tests;

namespace YPool.Client.Core.Tests;

/// <summary>
/// A ball slid through another (baselines/shots/ypool-shots-pass-through-repro.json, recorded in a training game):
/// after a cushion, ball 15 rolled at ball 2 and ended the tick a hair inside it, and from then on the time to
/// meet was below zero, so they never collided (docs/divergences.md row 44).
/// </summary>
public class BallPassThroughTests
{
    private static ShotCapture Shot()
    {
        var path = Path.Combine(TestData.BaselinesDirectory, "shots", "ypool-shots-pass-through-repro.json");

        return ShotCaptureFile.Read(File.ReadAllBytes(path)).Single();
    }

    [Fact]
    public void BallsThatEndATickTouchingStillCollide()
    {
        var replay = Shot().Replay(recordFrames: true);

        Assert.Contains(replay.Events, replayEvent => replayEvent is { Ball: 15, What: "collision with ball 2" });
        Assert.True(Closest(replay, 2, 15) >= 19.9, $"balls 2 and 15 came {Closest(replay, 2, 15):F2} px apart");
    }

    /// <summary>The closest the two balls' centres came while both were on the table (pixels).</summary>
    private static double Closest(ShotReplay replay, int first, int second) => replay.Frames
        .Where(frame => frame[3 * first + 2] < 0 && frame[3 * second + 2] < 0)
        .Min(frame => Distance(frame[3 * first], frame[3 * first + 1], frame[3 * second], frame[3 * second + 1]));

    private static double Distance(int firstX, int firstY, int secondX, int secondY)
    {
        var deltaX = (firstX - (double)secondX) / 65536;
        var deltaY = (firstY - (double)secondY) / 65536;

        return Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
    }
}
