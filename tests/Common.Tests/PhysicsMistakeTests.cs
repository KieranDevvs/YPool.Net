using System.Linq;
using Xunit;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;

namespace YPool.Common.Tests;

/// <summary>
/// The mistakes in the original's physics that proving it turned up, each as a small shot that shows it
/// (docs/divergences.md rows 68 to 77).
/// </summary>
public class PhysicsMistakeTests
{
    /// <summary>How far a pocket reaches, from its centre.</summary>
    private const double PocketReach = 14;

    private static readonly (double X, double Y)[] Pockets = [(33, 33), (272, 20), (515, 33), (515, 265), (272, 278), (33, 265)];

    /// <summary>
    /// The ball the shooter's screen names moves nothing and steers nothing: a made-up one used to throw the cue ball across
    /// the table, and to strike the ball it named from there.
    /// </summary>
    [Theory]
    [InlineData("0:6553600,9830400 1:19660800,9830400")] // the ball ahead
    [InlineData("0:6553600,9830400 1:19660800,3932160")] // a ball the shot never meets
    public void NamingABallChangesNothing(string balls)
    {
        var plain = TestShot.Play(balls, (-50 << 16, 0));
        var named = TestShot.Play(balls, (-50 << 16, 0), hint: 1);

        Assert.Equal(plain.LastTick, named.LastTick);
        Assert.Equal(plain.FirstHit, named.FirstHit);

        for (var tick = 0; tick <= plain.LastTick; tick++)
        {
            Assert.All(plain.Balls, ball => Assert.Equal(plain.At(tick, ball), named.At(tick, ball)));
        }
    }

    /// <summary>A cue ball that has almost stopped used to be said to hit a ball hundreds of pixels away.</summary>
    [Fact]
    public void ABallAcrossTheTableIsntHit()
    {
        var shot = TestShot.Play("0:33095680,16252928 4:6750208,16252928", (786432, 0));

        Assert.True(shot.Closest() > 400);
        Assert.Equal(-1, shot.FirstHit);
    }

    /// <summary>
    /// The first ball hit is the one the cue ball meets first, not the first one looked at. It meets ball 2 after 198 pixels, and
    /// would meet ball 1 after 201, in the same tick.
    /// </summary>
    [Fact]
    public void TheBallNamedIsTheOneHit()
    {
        var shot = TestShot.Play("0:7602176,15532032 1:20643840,9633792 2:19333120,9437184", (-4587520, 1835008));
        Assert.Equal(2, shot.FirstHit);
    }

    /// <summary>However softly it is touched, a ball that moves was hit.</summary>
    [Fact]
    public void TheSoftestTouchCounts()
    {
        var shot = TestShot.Play("0:13361408,11347456 1:13589504,10029312", (-514048, 583424));

        Assert.NotEqual(shot.At(0, 1), shot.At(shot.LastTick, 1));
        Assert.Equal(1, shot.FirstHit);
    }

    /// <summary>A cue ball that only brushes a ball goes on: it used to touch it dozens of times in a tick, and stop.</summary>
    [Fact]
    public void AGrazeDoesntStopABall()
    {
        var shot = TestShot.Play("0:8912896,8781824 1:27983872,7471104", (-4128768, 0));
        var beside = Enumerable.Range(1, shot.LastTick).First(tick => shot.At(tick, 0).X > 427);

        Assert.True(shot.Moved(beside + 1, 0) > 5, $"the cue ball went on at {shot.Moved(beside + 1, 0):F2} pixels a tick");
    }

    /// <summary>
    /// Out of the top right pocket's mouth: a ball there stays between the jaws, and never goes through the tip of one. (A ball
    /// touches the upper jaw where its x and y add up to 540, the lower one where they add up to 556.)
    /// </summary>
    [Theory]
    [InlineData("0:34522737,1595095 1:32964608,2968167", 589192, -529623)]
    [InlineData("0:34144256,1245184 2:32964608,3276800", 851968, -65536)]
    public void NoBallCutsAPocketsCorner(string balls, int tipX, int tipY)
    {
        var shot = TestShot.Play(balls, (tipX, tipY));

        for (var tick = 0; tick <= shot.LastTick; tick++)
        {
            foreach (var (x, y) in shot.Balls.Where(ball => shot.PocketAt(tick, ball) < 0).Select(ball => shot.At(tick, ball)).Where(place => place.X > 480 && place.Y < 80))
            {
                Assert.True(y >= 44.9 || x + y > 539.8, $"through the upper jaw at {x:F2}, {y:F2}, tick {tick}");
                Assert.True(x <= 503.1 || x + y < 556.2, $"through the lower jaw at {x:F2}, {y:F2}, tick {tick}");
            }
        }
    }

    /// <summary>A ball drops as it comes within a pocket's reach, and touches nothing beyond it.</summary>
    [Theory]
    [InlineData("0:10158080,12386304 3:34603008,1638400", -7536640, 3080192, 3)]
    [InlineData("0:5767168,9633792 1:1769472,1310720", 2752512, 7667712, 1)]
    public void APottedBallTouchesNothingMore(string balls, int tipX, int tipY, int inTheMouth)
    {
        var shot = TestShot.Play(balls, (tipX, tipY));

        Assert.True(shot.PocketAt(shot.LastTick, 0) >= 0);
        Assert.Equal(shot.At(0, inTheMouth), shot.At(shot.LastTick, inTheMouth));
        Assert.Equal(-1, shot.FirstHit);
    }

    /// <summary>No ball comes to rest within a pocket's reach and stays up.</summary>
    [Theory]
    [InlineData("0:1638400,18219008 2:2949120,16580608", -655360, 524288)]
    [InlineData("0:34537472,18153472 3:32964608,16580608", 720896, 131072)]
    public void ABallThatStopsOverAPocketDrops(string balls, int tipX, int tipY)
    {
        var shot = TestShot.Play(balls, (tipX, tipY));

        Assert.All(shot.Balls.Where(ball => shot.PocketAt(shot.LastTick, ball) < 0),
            ball => Assert.All(Pockets, pocket => Assert.True(TestShot.Distance(pocket, shot.At(shot.LastTick, ball)) >= PocketReach)));
    }

    /// <summary>Balls packed against a cushion and struck hard aren't put into one another.</summary>
    [Fact]
    public void AStruckPackDoesntOverlap() =>
        Assert.True(TestShot.Play("0:3356390,16489396 1:5505024,16580608 2:6115612,15420772 3:6016069,14113818", (-4114928, -76289)).Closest() > 19.125);

    /// <summary>
    /// A ball that bounces off a cushion, hits another and is knocked back bounces again, all in one tick: here off the bottom
    /// cushion, at y 253. It used to go 5 pixels into the cushion, and to be put back on it.
    /// </summary>
    [Fact]
    public void ABallCanBounceTwiceInATick()
    {
        var (x, y) = TestShot.Play("0:25113032,16580608 1:26231914,15897877", (-5941015, -487539)).At(1, 0);

        Assert.Equal(385.55, x, 0.1);
        Assert.Equal(249.0, y, 0.1);
    }

    /// <summary>Two balls that touch and close very slowly don't sink into each other.</summary>
    [Fact]
    public void SlowBallsDontSinkIntoEachOther() =>
        Assert.True(TestShot.Play("0:5381951,13181647 1:4599093,14232909 2:3457712,14877322", (453440, -1169487), (4, -5)).Closest() > 19.95);

    /// <summary>Once the balls are still they stay where they are, however tightly packed.</summary>
    [Fact]
    public void NothingMovesAfterTheStop()
    {
        var shot = TestShot.Play("0:17432576,12058624 4:10682368,2949120 5:11993088,2949120 6:13303808,2949120 7:14614528,2949120 8:15925248,2949120 "
            + "9:17235968,2949120 10:18546688,2949120 11:19857408,2949120 12:21168128,2949120 13:22478848,2949120 14:23789568,2949120", (-1375508, 2113668));
        var stopped = shot.LastTick;

        for (var i = 0; i < 5; i++)
        {
            shot.Tick();
        }

        Assert.All(shot.Balls, ball => Assert.Equal(shot.At(stopped, ball), shot.At(shot.LastTick, ball)));
    }

    /// <summary>A ball rolling along a long cushion goes straight past the side pocket, whose far jaw ends on the cushion's line.</summary>
    [Theory]
    [InlineData(30)]
    [InlineData(75)]
    [InlineData(120)]
    public void ABallAlongTheCushionPassesTheSidePocket(int pull)
    {
        var right = TestShot.Play("0:9830400,2949120 1:29491200,2949120", (-(10 + pull) << 16, 0));
        var left = TestShot.Play("0:29491200,16580608 1:9830400,16580608", ((10 + pull) << 16, 0));

        Assert.Equal(1, right.FirstHit);
        Assert.Equal(1, left.FirstHit);
    }

    /// <summary>A ball put back on its spot goes to a free place on the table: it used to land in the top cushion, where nobody could hit it.</summary>
    [Theory]
    [InlineData(0, 154, 148)]
    [InlineData(9, 431, 149)]
    public void ARespottedBallIsOnTheTable(int index, int spotX, int spotY)
    {
        var game = new ShownGame(PlayedGame.SettingsOf("9ball"), new NullEngineHandler());

        game.Engine.Settle([.. game.Balls.Where(ball => ball.Index != index).Select(ball => new BallPosition(ball.Index, Fixed.FromInt(470 - 20 * ball.Index), Fixed.FromInt(317), 0))]);

        game.Engine.SetPosition(2, Fixed.FromInt(spotX), Fixed.FromInt(spotY + 17));
        game.Engine.SetPosition(3, Fixed.FromInt(spotX), Fixed.FromInt(spotY + 57));
        var balls = game.Engine.Now.Balls;
        BetweenShots.PutBack(ref balls, BallSet.Only(index));
        var respotted = balls[index].Place;

        Assert.InRange(respotted.X / 65536.0, 45, 503);
        Assert.InRange(respotted.Y / 65536.0, 45, 253);
        Assert.All([2, 3], other => Assert.True(TestShot.Distance((respotted.X, respotted.Y), (game.Balls[other].X.Raw, game.Balls[other].Y.Raw)) >= 20 * 65536));
    }

    /// <summary>
    /// The ball said to be ahead of the cue ball is the one the shot hits first: also when it's met just at the end of 20 pixels, when the
    /// two touch, and in or from a pocket's mouth.
    /// </summary>
    [Theory]
    [InlineData(100, 150, 140, 150)]
    [InlineData(94, 217, 279, 153)]
    [InlineData(200, 150, 220, 150)]
    [InlineData(200, 150, 212, 166)]
    [InlineData(272, 42, 272, 150)]
    [InlineData(266, 40, 300, 200)]
    [InlineData(238, 51, 284, 39)]
    [InlineData(298, 47, 262, 37)]
    public void TheBallAheadIsTheOneHit(int cueX, int cueY, int ballX, int ballY)
    {
        var length = TestShot.Distance((cueX, cueY), (ballX, ballY));
        var tip = ((int)((cueX - ballX) * 60 / length * 65536), (int)((cueY - ballY) * 60 / length * 65536));
        var shot = TestShot.Play($"0:{cueX << 16},{cueY << 16} 1:{ballX << 16},{ballY << 16}", tip);

        Assert.Equal(1, shot.Ahead);
        Assert.Equal(1, shot.FirstHit);
    }
}
