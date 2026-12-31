using System;
using System.Collections.Generic;
using System.Linq;
using YPool.Original.Numerics;

namespace YPool.Original.Pool;

/// <summary>The outcome of a shot: a compact copy of a <see cref="ShotResult"/>.</summary>
public sealed record ShotOutcome(bool TurnCollided, bool SideCollided, int FirstCollidedBall, int[] Pocketed, BallPosition[] Balls)
{
    public static ShotOutcome From(ShotResult result)
    {
        var balls = new BallPosition[result.TurnInArea.Count / 4];

        for (var i = 0; i < balls.Length; i++)
        {
            balls[i] = new BallPosition(result.TurnInArea[4 * i], Fixed.FromRaw(result.TurnInArea[4 * i + 1]), Fixed.FromRaw(result.TurnInArea[4 * i + 2]),
                result.TurnInArea[4 * i + 3]);
        }

        var pocketed = new int[result.TurnPocketed.Count];

        for (var i = 0; i < pocketed.Length; i++)
        {
            pocketed[i] = result.TurnPocketed[i];
        }

        return new ShotOutcome(result.TurnCollided, result.SideCollided, result.TurnCollided ? result.FirstCollidedBall : -1, pocketed, balls);
    }

    /// <summary>Differences from <paramref name="other"/>, one line each (empty: the same).</summary>
    public List<string> Differences(ShotOutcome other)
    {
        var differences = new List<string>();

        if (TurnCollided != other.TurnCollided || FirstCollidedBall != other.FirstCollidedBall)
        {
            differences.Add($"first ball hit: {FirstCollidedBall} vs {other.FirstCollidedBall}");
        }

        if (SideCollided != other.SideCollided)
        {
            differences.Add($"cushion hit: {SideCollided} vs {other.SideCollided}");
        }

        if (!Pocketed.SequenceEqual(other.Pocketed))
        {
            differences.Add($"pocketed: [{string.Join(',', Pocketed)}] vs [{string.Join(',', other.Pocketed)}]");
        }

        foreach (var ball in Balls)
        {
            var otherBall = other.Balls.Cast<BallPosition?>().FirstOrDefault(candidate => candidate!.Value.Index == ball.Index);

            if (otherBall is null)
            {
                differences.Add($"ball {ball.Index}: missing");
            }
            else if (ball != otherBall.Value)
            {
                differences.Add($"ball {ball.Index}: {ball} vs {otherBall.Value} (moved {Distance(ball, otherBall.Value):0.###} px)");
            }
        }

        return differences;
    }

    public static double Distance(BallPosition first, BallPosition second)
    {
        var deltaX = first.X.ToDouble() - second.X.ToDouble();
        var deltaY = first.Y.ToDouble() - second.Y.ToDouble();

        return Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
    }
}
