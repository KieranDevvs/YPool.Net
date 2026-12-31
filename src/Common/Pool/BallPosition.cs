using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using YPool.Common.Numerics;
using YPool.Common.Pool.Kernel;

namespace YPool.Common.Pool;

/// <summary>Where one ball is between two shots.</summary>
public readonly record struct BallPosition(int Index, Fixed X, Fixed Y, int Slot)
{
    public static BallPosition Of(PoolBall ball) => new(ball.Index, ball.X, ball.Y, ball.PocketIndex);

    /// <summary>Where all the balls of <paramref name="game"/> are.</summary>
    public static BallPosition[] AllOf(ShownGame game) => [.. game.Balls.Select(Of)];

    /// <summary>The same place on the table, or the same pocket: how far a potted ball has rolled along the rail doesn't count.</summary>
    public bool IsAt(BallPosition other) => Index == other.Index && Slot == other.Slot && (Slot >= 0 || (X == other.X && Y == other.Y));

    public double DistanceTo(BallPosition other)
    {
        var deltaX = X.ToDouble() - other.X.ToDouble();
        var deltaY = Y.ToDouble() - other.Y.ToDouble();

        return Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
    }

    /// <summary>The balls that aren't in the same place in both lists, one line each.</summary>
    /// <param name="balls">Where they are.</param>
    /// <param name="others">Where they are according to someone else.</param>
    /// <param name="except">Balls to pass over, as a <see cref="BallSet"/>.</param>
    public static List<string> Differences(IReadOnlyList<BallPosition> balls, IReadOnlyList<BallPosition> others, uint except = 0)
    {
        var differences = new List<string>();

        foreach (var ball in balls.Where(ball => !BallSet.Has(except, ball.Index)))
        {
            if (others.Cast<BallPosition?>().FirstOrDefault(candidate => candidate!.Value.Index == ball.Index) is not { } other)
            {
                differences.Add($"ball {ball.Index}: missing");
            }
            else if (!ball.IsAt(other))
            {
                differences.Add($"ball {ball.Index}: {ball} vs {other} (moved {ball.DistanceTo(other):0.###} px)");
            }
        }

        return differences;
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"{Index}:({X.ToFloat():0.###},{Y.ToFloat():0.###}){(Slot >= 0 ? $" pocket {Slot}" : "")}");
}
