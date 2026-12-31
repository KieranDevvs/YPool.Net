using System;
using System.Linq;
using Xunit;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;

namespace YPool.Common.Tests;

/// <summary>Each 9-ball game's rack is a hair different, so no break wins every time (docs/divergences.md row 66).</summary>
public class NineBallRackTests
{
    private const int Games = 60;

    /// <summary>
    /// Full breaks that pot the 9 and win on every exact rack, whatever its shuffle: where the cue ball is put, then where the
    /// cue tip is from it (raw 1/65536 pixels).
    /// </summary>
    [Theory]
    [InlineData(81, 83, -8371733, -1577295)]
    [InlineData(121, 81, -8213410, -2261343)]
    [InlineData(89, 169, -8457865, 1018963)]
    [InlineData(51, 192, -8447272, 1103346)]
    [InlineData(153, 81, -8128711, -2549085)]
    [InlineData(131, 213, -8258844, 2089323)]
    [InlineData(103, 139, -8515324, 251071)]
    [InlineData(134, 247, -7866273, 3270401)]
    public void ABreakThatAlwaysWonNoLongerDoes(int cueBallX, int cueBallY, int tipX, int tipY)
    {
        Assert.Equal(Games, Wins(exact: true));
        Assert.InRange(Wins(exact: false), 0, Games / 2);

        int Wins(bool exact) => Enumerable.Range(1, Games).Count(seed =>
        {
            // The break's own draw is left out of it: these are played as struck.
            var draws = RackDraws.From(new Random(seed).Next) with { Power = 0 };
            var game = NewGame("9ball", exact ? draws with { Right = default, Down = default } : draws);
            Assert.True(game.Place(0, Fixed.FromInt(cueBallX), Fixed.FromInt(cueBallY)));
            var breaker = game.Rules.Turn;
            Assert.True(game.Strike(0, new Vec(tipX, tipY)));
            Assert.True(game.Balls.Stroke.Boost.On);
            game.Finish();

            return game.Rules.Winner == breaker;
        });
    }

    /// <summary>A ball is never more than a tenth of a pixel off its spot, however many games the table has seen, and is drawn where it was.</summary>
    [Fact]
    public void TheRackLooksTheSame()
    {
        var random = new Random(1);
        var game = new PlayedGame(PlayedGame.SettingsOf("9ball"), random.Next);
        var before = default(Balls);

        for (var i = 0; i < 2_000; i++)
        {
            game.Start();
            var racked = game.Balls.Racked;
            Assert.Equal(new Vec(Racks.NineX[0] << 16, Racks.NineY[0] << 16), racked[0].Place);
            Assert.Contains(Enumerable.Range(1, 9), ball => racked[ball].Place != before[ball].Place);

            // One ball on each spot, and the 1 and the 9 on their own.
            var spots = Enumerable.Range(0, 10).Select(ball => SpotOf(racked[ball].Place)).ToArray();
            Assert.Equal(Enumerable.Range(0, 10), spots.Order());
            Assert.Equal((0, 1, 9), (spots[0], spots[1], spots[9]));
            before = racked;
            Assert.Equal(Refusal.None, game.Do(0, TableCommandKind.Resign));
        }
    }

    /// <summary>The spot a ball is racked on, or -1 if it is more than a tenth of a pixel right of it or below it.</summary>
    private static int SpotOf(Vec place)
    {
        for (var spot = 0; spot < Racks.NineX.Length; spot++)
        {
            var (right, down) = (place.X - (Racks.NineX[spot] << 16), place.Y - (Racks.NineY[spot] << 16));

            if (right is >= 0 and < 6554 && down is >= 0 and < 6554)
            {
                return spot;
            }
        }

        return -1;
    }

    [Theory]
    [InlineData("8ball")]
    [InlineData("training")]
    [InlineData("9training")]
    public void OtherRacksStayExact(string kind)
    {
        var racked = NewGame(kind, RackDraws.From(new Random(1).Next)).Balls.Racked;

        for (var ball = 0; ball < 10; ball++)
        {
            Assert.Equal((0, 0), (racked[ball].Place.X & 0xFFFF, racked[ball].Place.Y & 0xFFFF));
        }
    }

    private static PlayedGame NewGame(string kind, Draws draws)
    {
        var game = new PlayedGame(PlayedGame.SettingsOf(kind)) { Draws = draws };
        game.Start();

        return game;
    }
}
