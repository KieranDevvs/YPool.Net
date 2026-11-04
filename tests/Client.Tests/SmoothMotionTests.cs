using Xunit;
using YPool.Client.Pool;
using YPool.Common.Numerics;
using YPool.Common.Pool;

namespace YPool.Client.Tests;

/// <summary>Motion smoothing (not in the original): balls drawn between their last two engine positions.</summary>
public class SmoothMotionTests
{
    private static Fixed ToFixed(float value) => Fixed.FromFloat(value);

    private static (Headless H, PoolTestTable T) Start()
    {
        var headless = new Headless();
        var table = new PoolTestTable(PoolTestTable.Props());
        headless.Container.Add(table.Area, 1, 1, 0, 0);
        headless.Show();
        table.Start();
        headless.Snapshot(1000).Dispose();

        return (headless, table);
    }

    /// <summary>Moves ball <paramref name="ballIndex"/> in engine step <paramref name="step"/>, as the table window does.</summary>
    private static void Move(PoolTestTable table, int ballIndex, float x, float y, long step)
    {
        table.Area.SetBallPosition(ballIndex, BallPositionKind.Moved, ToFixed(x), ToFixed(y), null, null);
        table.Area.BallSprites[ballIndex].TrackStep(step, false);
    }

    private static (int X, int Y) Centre(BallSprite sprite) => (sprite.Left + sprite.Radius, sprite.Top + sprite.Radius);

    [Fact]
    public void AMovingBallIsDrawnBetweenItsLastTwoPositions()
    {
        var (headless, table) = Start();
        using var _ = headless;
        var ball = table.Area.BallSprites[3];
        Move(table, 3, 100, 100, step: 10);
        Move(table, 3, 120, 110, step: 11);
        // Without smoothing (alpha 1) the ball is where the original draws it: the latest position.
        table.Area.SmoothBalls(11, 1);
        Assert.Equal((120, 110), Centre(ball));
        // A quarter and three quarters into the next step.
        table.Area.SmoothBalls(11, 0.25f);
        Assert.Equal((105, 102), Centre(ball));
        table.Area.SmoothBalls(11, 0.75f);
        Assert.Equal((115, 107), Centre(ball));
    }

    [Fact]
    public void ABallThatStoppedGoesBackToItsEnginePosition()
    {
        var (headless, table) = Start();
        using var _ = headless;
        var ball = table.Area.BallSprites[5];
        Move(table, 5, 200, 150, step: 20);
        Move(table, 5, 210, 150, step: 21);
        table.Area.SmoothBalls(21, 0.5f);
        Assert.Equal((205, 150), Centre(ball));
        // Step 22 didn't move it: it is drawn exactly where it stopped, and left alone from then on.
        table.Area.SmoothBalls(22, 0.5f);
        Assert.Equal((210, 150), Centre(ball));
        ball.SetCenter(50, 60); // e.g. ball in hand, dragged by the player
        table.Area.SmoothBalls(23, 0.5f);
        Assert.Equal((50, 60), Centre(ball));
    }

    [Fact]
    public void JumpsAreNotSmoothed()
    {
        var (headless, table) = Start();
        using var _ = headless;
        var ball = table.Area.BallSprites[2];
        Move(table, 2, 100, 100, step: 30);
        // Put back on the table (kind 0) far away: drawn there at once.
        table.Area.SetBallPosition(2, BallPositionKind.Placed, ToFixed(300), ToFixed(200), null, null);
        ball.TrackStep(31, true);
        table.Area.SmoothBalls(31, 0.5f);
        Assert.Equal((300, 200), Centre(ball));
        // The first move after the jump starts from the jump's position.
        Move(table, 2, 310, 200, step: 32);
        table.Area.SmoothBalls(32, 0.5f);
        Assert.Equal((305, 200), Centre(ball));
    }

    [Fact]
    public void BallsMovedSeveralStepsInOneTickUseTheLastStep()
    {
        var (headless, table) = Start();
        using var _ = headless;
        var ball = table.Area.BallSprites[4];
        Move(table, 4, 100, 100, step: 40);
        // A slow frame: steps 41 and 42 ran in the same tick.
        Move(table, 4, 110, 100, step: 41);
        Move(table, 4, 120, 100, step: 42);
        table.Area.SmoothBalls(42, 0.5f);
        Assert.Equal((115, 100), Centre(ball));
    }
}
