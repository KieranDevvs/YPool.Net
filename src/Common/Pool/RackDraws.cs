using System;
using YPool.Common.Pool.Kernel;

namespace YPool.Common.Pool;

/// <summary>The random numbers a game is racked by, as the rules want them.</summary>
public static class RackDraws
{
    /// <summary>The balls that are shuffled among their spots: 2 to 8.</summary>
    private const int FirstShuffled = 2;
    private const int LastShuffled = 8;

    /// <summary>For a command that racks nothing: every ball on the spot with its own number.</summary>
    public static Draws None { get; } = From(_ => 0);

    /// <summary>For a command that racks the balls.</summary>
    /// <param name="draw">Draws one of so many numbers from 0, each as likely as the others.</param>
    public static Draws From(Func<int, int> draw)
    {
        var order = default(Numbers);
        var right = default(Numbers);
        var down = default(Numbers);

        for (var ball = FirstShuffled; ball <= LastShuffled; ball++)
        {
            order[ball] = draw(PoolRules.NineBall - ball);
        }

        // The cue ball is exactly on its spot.
        for (var ball = 1; ball <= PoolRules.NineBall; ball++)
        {
            right[ball] = draw(Racks.OffSpot);
            down[ball] = draw(Racks.OffSpot);
        }

        return new Draws(order, right, down, 1 + draw(Fix.One));
    }
}
