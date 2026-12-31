using Xunit;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Tests;

/// <summary>Motion smoothing (not in the original): balls drawn on their way between their last two engine positions.</summary>
public class SmoothMotionTests
{
    /// <summary>The cue ball rolls across the table, and has just gone on by a step.</summary>
    private static (Headless Headless, PoolTestTable Table, Vec From, Vec To) Rolling()
    {
        var headless = new Headless();
        var table = new PoolTestTable(PoolTestTable.EightBall);
        headless.Container.Add(table.Area, 1, 1, 0, 0);
        headless.Show();
        table.Start();
        headless.Snapshot(1000).Dispose();
        table.LeaveTwo((150, 150), (400, 250));
        table.Pool.Engine.Strike(PoolRules.CueBall, new Common.Pool.Kernel.Aim(new Vec(-70 << 16, 0), default, -1, default));
        table.Pool.Engine.Tick();
        var from = PlaceOf(table);
        table.Pool.Engine.Tick();

        return (headless, table, from, PlaceOf(table));
    }

    private static Vec PlaceOf(PoolTestTable table) => table.Pool.Engine.Now.Balls[PoolRules.CueBall].Place;

    private static (int X, int Y) Centre(PoolTestTable table) =>
        (table.Area.BallSprites[PoolRules.CueBall].CentreX, table.Area.BallSprites[PoolRules.CueBall].CentreY);

    [Fact]
    public void AMovingBallIsDrawnBetweenItsLastTwoPositions()
    {
        var (headless, table, from, to) = Rolling();
        using var _ = headless;
        Assert.True(to.X - from.X > 3 << 16, "the ball is too slow to tell");

        // Without smoothing the ball is where the original draws it: at the latest position.
        Assert.Equal((to.X >> 16, to.Y >> 16), Centre(table));

        foreach (var part in new[] { 0, 64, 128, 192, BallView.Whole })
        {
            table.Area.ShowBalls(part);
            Assert.Equal(((int)((from.X + (long)(to.X - from.X) * part / BallView.Whole) >> 16), from.Y >> 16), Centre(table));
        }

        Assert.Equal((to.X - from.X) / 65536.0, table.Area.MovedInTick(PoolRules.CueBall), 3);
    }

    [Fact]
    public void ABallAtRestIsDrawnWhereItIs()
    {
        var (headless, table, _, _) = Rolling();
        using var _ = headless;

        for (var tick = 0; tick < 4000 && table.Pool.Engine.Moving; tick++)
        {
            table.Pool.Engine.Tick();
        }

        Assert.False(table.Pool.Engine.Moving);
        table.Pool.Engine.Tick();
        var place = PlaceOf(table);

        foreach (var part in new[] { 0, 100, BallView.Whole })
        {
            table.Area.ShowBalls(part);
            Assert.Equal((place.X >> 16, place.Y >> 16), Centre(table));
        }

        Assert.Equal(0, table.Area.MovedInTick(PoolRules.CueBall));
    }

    [Fact]
    public void JumpsAreNotSmoothed()
    {
        var (headless, table, _, _) = Rolling();
        using var _ = headless;
        table.Pool.Engine.SetPosition(PoolRules.CueBall, Fixed.FromInt(300), Fixed.FromInt(200));

        foreach (var part in new[] { 0, 128, BallView.Whole })
        {
            table.Area.ShowBalls(part);
            Assert.Equal((300, 200), Centre(table));
        }
    }

    /// <summary>The server has the ball somewhere else.</summary>
    [Fact]
    public void CorrectionsAreNotSmoothed()
    {
        var (headless, table, _, _) = Rolling();
        using var _ = headless;
        var now = table.Pool.Engine.Now;
        var balls = now.Balls;
        balls[PoolRules.CueBall] = balls[PoolRules.CueBall] with { Place = new Vec(250 << 16, 180 << 16) };
        table.Pool.Engine.Load(now with { Balls = balls }, table.Pool.Engine.RailState, BallPositionKind.Moved, isRolling: true);

        foreach (var part in new[] { 0, 128, BallView.Whole })
        {
            table.Area.ShowBalls(part);
            Assert.Equal((250, 180), Centre(table));
        }
    }

    [Fact]
    public void BallsMovedSeveralStepsInOneTickUseTheLastStep()
    {
        var (headless, table, _, before) = Rolling();
        using var _ = headless;

        // A slow frame: two more steps before it.
        table.Pool.Engine.Tick();
        var from = PlaceOf(table);
        table.Pool.Engine.Tick();
        table.Area.ShowBalls(0);
        Assert.Equal((from.X >> 16, from.Y >> 16), Centre(table));
        Assert.NotEqual(before.X >> 16, from.X >> 16);
    }
}
