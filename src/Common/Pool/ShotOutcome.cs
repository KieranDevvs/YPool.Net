using System.Collections.Generic;
using System.Linq;
using YPool.Common.Pool.Kernel;

namespace YPool.Common.Pool;

/// <summary>How a shot ended: what the rules go by, and where the balls came to rest, before any of them is put back.</summary>
/// <param name="SideCollided">A ball touched a cushion.</param>
/// <param name="FirstCollidedBall">The first ball the struck one hit, or -1.</param>
/// <param name="Pocketed">The balls that dropped.</param>
/// <param name="Balls">Where they all are.</param>
public sealed record ShotOutcome(bool SideCollided, int FirstCollidedBall, int[] Pocketed, BallPosition[] Balls)
{
    /// <summary>The shot that has just come to rest in <paramref name="game"/>.</summary>
    public static ShotOutcome Of(ShownGame game)
    {
        var report = game.Engine.Report;

        return new ShotOutcome(
            report.Cushion,
            report.FirstHit,
            [.. Enumerable.Range(0, game.Balls.Length).Where(ball => BallSet.Has(report.Potted, ball))],
            BallPosition.AllOf(game));
    }

    /// <summary>Differences from <paramref name="other"/>, one line each (empty: the same).</summary>
    public List<string> Differences(ShotOutcome other)
    {
        var differences = new List<string>();

        if (FirstCollidedBall != other.FirstCollidedBall)
        {
            differences.Add($"first ball hit: {FirstCollidedBall} vs {other.FirstCollidedBall}");
        }

        if (SideCollided != other.SideCollided)
        {
            differences.Add($"cushion hit: {SideCollided} vs {other.SideCollided}");
        }

        if (!Pocketed.Order().SequenceEqual(other.Pocketed.Order()))
        {
            differences.Add($"pocketed: [{string.Join(',', Pocketed)}] vs [{string.Join(',', other.Pocketed)}]");
        }

        differences.AddRange(BallPosition.Differences(Balls, other.Balls));

        return differences;
    }
}
