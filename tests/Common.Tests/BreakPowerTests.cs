using System;
using Xunit;
using YPool.Common.Numerics;
using YPool.Common.Pool.Kernel;

namespace YPool.Common.Tests;

/// <summary>A game's break varies by the draw the server made as it started (docs/divergences.md row 67).</summary>
public class BreakPowerTests
{
    /// <summary>The break is played exactly as struck. (The server draws from 1.)</summary>
    private const int AsStruck = 0;

    private const int Least = 1;
    private const int Middle = 32768;
    private const int Most = 65536;
    private const int Radius = 10;

    /// <summary>How much longer the pull of a boosted break is made, from the ball's centre.</summary>
    private const double Boost = 1.4;

    /// <summary>The speed a ball leaves with for each pixel pulled: 30 × 0.001 / 0.157, each cut to 1/65536.</summary>
    private const double SpeedPerPixel = 30.0 * 65 / 10289;

    [Theory]
    [InlineData(120, Least, 110)]
    [InlineData(120, Middle, 115)]
    [InlineData(120, Most, 120)]
    [InlineData(119, Most, 120)] // just short of full power: never cut to exactly full, whatever the draw
    [InlineData(119, Middle, 114.5)]
    [InlineData(60, Least, 50)]
    [InlineData(60, Middle, 60)]
    [InlineData(60, Most, 70)]
    [InlineData(5, Least, 1)]
    [InlineData(5, Most, 15)]
    [InlineData(1, Least, 1)] // the least pull that varies, boosted or not
    [InlineData(1, Most, 11)]
    public void ThePullEndsUpWithinTenPixels(int pull, int draw, double expected)
    {
        foreach (var boosted in new[] { true, false })
        {
            // The boost makes the whole of the pull longer, from the ball's centre.
            var struck = Strike(NewGame(draw), pull, boosted) / SpeedPerPixel + Radius;
            Assert.Equal(expected, (boosted ? struck / Boost : struck) - Radius, 0.05);
        }
    }

    /// <summary>What the window sends for a pull just short of full power can come out weaker or stronger, as any other.</summary>
    [Fact]
    public void ABreakJustShortOfFullPowerIsNotCutToIt()
    {
        var asStruck = Strike(NewGame(AsStruck), 118, boosted: true);
        Assert.True(Strike(NewGame(Least), 118, boosted: true) < asStruck);
        Assert.True(Strike(NewGame(Most), 118, boosted: true) > asStruck);
        Assert.True(Strike(NewGame(Most - 4096), 118, boosted: true) < Strike(NewGame(AsStruck), 120, boosted: true));
    }

    [Fact]
    public void ThePowerGrowsWithTheDrawAndTheDirectionStays()
    {
        var before = 0.0;

        for (var draw = Least; draw <= Most; draw += 4095)
        {
            var game = NewGame(draw);
            var speed = Strike(game, 120, boosted: true);
            Assert.True(speed > before);
            Assert.InRange(Math.Abs(game.Balls.Balls[0].Motion.Velocity.Y / 65536.0), 0, 0.001);
            before = speed;
        }
    }

    /// <summary>Every shot at a rack nobody has touched is a break, whatever ball it names and wherever the cue ball is.</summary>
    [Theory]
    [InlineData("8ball", 0)]
    [InlineData("9ball", 0)]
    [InlineData("training", 0)]
    [InlineData("training", 5)] // in training any ball may be struck
    public void AnyShotAtAnUntouchedRackVaries(string kind, int index)
    {
        foreach (var moved in new[] { false, true })
        {
            var game = NewGame(Least, kind);

            if (moved)
            {
                Assert.True(game.Place(index, Fixed.FromInt(100), Fixed.FromInt(100)));
            }

            var tip = new Vec(0, -(60 + Radius) << 16);
            var hint = Aiming.Ahead(game.Balls.Balls, index, tip).Ball;
            var boost = Aiming.IsBoosted(game.Balls.Balls, game.Balls.Racked, index, hint) ? Boost : 1;
            Assert.True(game.Strike(index, tip));
            Assert.Equal((50 + Radius) * boost - Radius, Speed(game, index) / SpeedPerPixel, 0.05);
        }
    }

    /// <summary>Only a break, and any shot the break's boost acts on: not the shots after it.</summary>
    [Fact]
    public void LaterShotsPlayAsStruck()
    {
        Assert.Equal(LaterShot(AsStruck), LaterShot(Least));

        static double LaterShot(int draw)
        {
            var game = NewGame(draw);
            Assert.True(game.Strike(0, new Vec(-(120 + Radius) << 16, 0)));
            game.Finish();
            Assert.False(BetweenShots.IsUntouched(game.Balls.Balls, game.Balls.Racked, 0));

            // The balls lie somewhere else after another break, but the cue ball leaves the same way.
            Assert.True(game.Strike(0, new Vec(0, 100 << 16)));

            return Speed(game, 0);
        }
    }

    /// <summary>The cue ball's speed as it leaves, struck straight at the rack (<paramref name="boosted"/>) or straight up, past it.</summary>
    private static double Strike(PlayedGame game, int pull, bool boosted)
    {
        var length = pull + Radius << 16;
        var tip = boosted ? new Vec(-length, 0) : new Vec(0, length);
        Assert.Equal(boosted ? 1 : Aiming.NoBall, Aiming.Ahead(game.Balls.Balls, 0, tip).Ball);
        Assert.True(game.Strike(0, tip));

        return Speed(game, 0);
    }

    /// <summary>In pixels a tick.</summary>
    private static double Speed(PlayedGame game, int ball) => Vectors.Length(game.Balls.Balls[ball].Motion.Velocity) / 65536.0;

    private static PlayedGame NewGame(int draw, string kind = "8ball")
    {
        var game = new PlayedGame(PlayedGame.SettingsOf(kind)) { Draws = new Draws(default, default, default, draw) };
        game.Start();

        return game;
    }
}
