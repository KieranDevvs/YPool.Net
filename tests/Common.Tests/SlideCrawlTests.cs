using System;
using Xunit;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;
using YPool.Common.Tests.Fuzz;

namespace YPool.Common.Tests;

/// <summary>A slow ball whose sliding goes round the same states for ever rolls to a stop (docs/divergences.md row 65).</summary>
public class SlideCrawlTests
{
    /// <summary>Six seconds: a soft shot used to take up to 227.</summary>
    private const int Limit = 400;

    /// <summary>
    /// Soft shots with spin on an empty table (raw 1/65536 pixels) that crawled for minutes: stuck in one state, flipping
    /// between two, and going round three.
    /// </summary>
    [Theory]
    [InlineData(28396221, 12287134, 29032448, 12517376, -1, -6)]
    [InlineData(12419564, 12788797, 12999664, 13154063, 2, -5)]
    [InlineData(26436936, 8252873, 27131880, 8356791, -3, -5)]
    public void ASlowBallStops(int x, int y, int tipX, int tipY, int spinX, int spinY)
    {
        var tip = new Vec(tipX, tipY);
        var ticks = Play(Fixed.FromRaw(x), Fixed.FromRaw(y), tip, spinX, spinY).Ticks;

        Assert.True(ticks < Limit, $"took {ticks} ticks");
    }

    /// <summary>A table that has seen earlier shots, even the same one, stops the ball where a newcomer's table does.</summary>
    [Fact]
    public void EarlierShotsMakeNoDifference()
    {
        var x = Fixed.FromRaw(12419564);
        var y = Fixed.FromRaw(12788797);
        var tip = new Vec(12999664, 13154063);
        var fresh = Play(x, y, tip, 2, -5);
        var used = FuzzShot.BlankTable();

        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(fresh, Play(x, y, tip, 2, -5, used));
            Play(x, y, new Vec((x - Pixels(11 + i)).Raw, (y - Pixels(i)).Raw), i % 5, -3, used);
        }
    }

    private static (int X, int Y, int Pocket, int Ticks) Play(Fixed x, Fixed y, Vec tip, int spinX, int spinY, ShownGame? table = null)
    {
        var game = table ?? FuzzShot.BlankTable();
        FuzzShot.PotTheRest(game);
        game.Engine.SetPosition(0, x, y);
        var aim = new Vec(tip.X - x.Raw, tip.Y - y.Raw);
        game.Engine.Strike(0, new Aim(aim, new Vec(spinX << 16, spinY << 16), Aiming.NoBall, default));
        var ticks = 0;

        while (game.Engine.Moving && ticks < 20_000)
        {
            game.Engine.Tick();
            ticks++;
        }

        var cue = game.Balls[0];

        return (cue.X.Raw, cue.Y.Raw, cue.PocketIndex, ticks);
    }

    private static Fixed Pixels(double value) => Fixed.FromRaw((int)Math.Round(value * 65536));
}
