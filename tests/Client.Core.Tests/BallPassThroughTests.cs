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

        Assert.Contains(replay.Events, replayEvent => replayEvent is { Tick: 56, Ball: 2, What: "collision with ball 15" });
        Assert.True(Closest(replay, 2, 15) >= 19.9, $"balls 2 and 15 came {Closest(replay, 2, 15):F2} px apart");
    }

    [Fact]
    public void TheOriginalLetThemPassThrough()
    {
        var capture = Shot();
        var game = capture.RestoreBefore();
        game.Context.LegacyOverlapPassThrough = true;
        var strike = capture.Strike;
        Assert.True(game.DoStrike(strike.Turn, strike.Index, strike.CueTip.NewCopy(), strike.EnglishOffset.NewCopy(),
            strike.FirstContact.NewCopy(), strike.HintBall));
        game.Engine.Active = true;
        var closest = double.MaxValue;

        for (var tick = 0; tick < 100; tick++)
        {
            game.Engine.HandleTimer(15);
            closest = Math.Min(closest, Distance(game.Balls[2].X.Raw, game.Balls[2].Y.Raw, game.Balls[15].X.Raw, game.Balls[15].Y.Raw));
        }

        Assert.InRange(closest, 5, 6);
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
