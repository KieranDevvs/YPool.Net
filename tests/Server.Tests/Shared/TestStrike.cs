using System;
using System.Linq;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;

namespace YPool.Server.Tests;

/// <summary>Strikes the tests make.</summary>
internal static class TestStrike
{
    /// <summary>
    /// Where to put the cue's tip, from the cue ball's centre (16.16), to send it straight at ball <paramref name="target"/> (or the
    /// first other ball on the table).
    /// </summary>
    /// <param name="game">The table.</param>
    /// <param name="length">How far the tip is from the centre, in pixels: 10 more than the pull.</param>
    /// <param name="target">The ball to aim at.</param>
    public static Vec At(ShownGame game, int length, int? target = null)
    {
        var cue = game.Balls[PoolRules.CueBall];
        var other = game.Balls.First(ball => target is null ? ball.Index != PoolRules.CueBall && !ball.InSlot : ball.Index == target);
        double deltaX = other.X.Raw - cue.X.Raw;
        double deltaY = other.Y.Raw - cue.Y.Raw;
        var scale = (length << 16) / Math.Sqrt(deltaX * deltaX + deltaY * deltaY);

        return new Vec((int)(-deltaX * scale), (int)(-deltaY * scale));
    }

    /// <summary>A spin of whole pixels.</summary>
    public static Vec Spin(int x, int y) => new(x << 16, y << 16);
}
