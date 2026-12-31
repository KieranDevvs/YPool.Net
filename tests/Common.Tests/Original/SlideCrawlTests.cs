using System;
using Xunit;
using YPool.Common.Tests.Fuzz;
using YPool.Common.Tests.Reference;
using YPool.Original.Numerics;
using YPool.Original.Pool;

namespace YPool.Common.Tests.Original;

/// <summary>A slow ball whose sliding goes round the same states for ever rolls to a stop (docs/divergences.md row 65).</summary>
public class SlideCrawlTests
{
    /// <summary>Six seconds: a soft shot used to take up to 227.</summary>
    private const int Limit = 400;

    /// <summary>Every soft shot stops, whatever its spin, and no other shot changes at all.</summary>
    [Fact]
    public void OnlyAStuckBallChanges()
    {
        var random = new Random(65);
        var stuck = 0;

        for (var i = 0; i < 12_000; i++)
        {
            var x = Pixels(100 + random.NextDouble() * 340);
            var y = Pixels(90 + random.NextDouble() * 110);
            var angle = random.NextDouble() * Math.Tau;
            var behind = 10 + (i % 4 == 0 ? random.NextDouble() * 120 : 0.05 + random.NextDouble() * 8);
            var tip = new YIPoint(x - Pixels(behind * Math.Cos(angle)), y - Pixels(behind * Math.Sin(angle)));
            var spinX = random.Next(-4, 5);
            var spinY = random.Next(-4, 5);
            var before = Play(x, y, tip, spinX, spinY, legacy: true);
            var after = Play(x, y, tip, spinX, spinY, legacy: false);

            Assert.True(after.Ticks < Limit * 2, $"shot {i} took {after.Ticks} ticks");

            if (before != after)
            {
                stuck++;
                Assert.True(before.Ticks > after.Ticks, $"shot {i}: {before} became {after}");
            }
        }

        Assert.InRange(stuck, 1, 100);
    }

    private static (int X, int Y, int Pocket, int Ticks) Play(Fixed x, Fixed y, YIPoint tip, int spinX, int spinY, bool legacy)
    {
        var game = OriginalShots.BlankTable();
        game.Context.LegacySlideCrawl = legacy;
        var pocket = game.Context.Geometry.Pockets[0];

        for (var ball = 1; ball < FuzzShot.BallCount; ball++)
        {
            game.Engine.SetPosition(ball, pocket.X, pocket.Y, pocket.IndexByte);
        }

        game.Engine.SetPosition(0, x, y, -1);
        Assert.True(game.DoStrike(game.Turn, 0, tip, new YIPoint(Fixed.FromInt(spinX), Fixed.FromInt(spinY)), new YIPoint(), -1));
        var ticks = 0;

        while (ticks < 20_000 && (game.Engine.Moving || game.Engine.MovingExist()))
        {
            game.Engine.HandleTimer(15);
            ticks++;
        }

        var cue = game.Balls[0];

        return (cue.X.Raw, cue.Y.Raw, cue.PocketIndex, ticks);
    }

    private static Fixed Pixels(double value) => Fixed.FromRaw((int)Math.Round(value * 65536));
}
