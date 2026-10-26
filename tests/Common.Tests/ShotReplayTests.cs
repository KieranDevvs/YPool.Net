using System.Collections.Generic;
using Xunit;
using YPool.Common.Pool;

namespace YPool.Common.Tests;

public class ShotReplayTests
{
    /// <summary>The engine's out-of-bounds fix-up (a "teleport" on the table) is reported with how far it moved the ball.</summary>
    [Fact]
    public void TheOutOfBoundsFixUpIsReported()
    {
        var game = new PoolGame(new PoolContext(() => 0.0));
        game.Initialize(new Dictionary<string, string>(), new NullPoolHandler(), 2);
        game.Setup();
        var events = new List<(int Ball, string What, int X, int Y)>();
        game.Context.Diagnostic = (movedBall, what, x, y) => events.Add((movedBall.Index, what, x, y));

        var ball = game.GetBall(5);
        var inArea = game.Context.Geometry.InArea;
        // A quarter of the way along the top cushion (clear of the pockets), just outside the area balls may occupy, moving further out.
        int x = inArea.Left + inArea.Width / 4, y = inArea.Top - PoolMath.IntToFixed(3);
        ball.SetCoordinates(x, y);
        ball.Velocity.Set(0, -PoolMath.One);
        ball.NearCushion = true;
        ball.Advance(PoolMath.One);

        var fix = Assert.Single(events, entry => entry.What == "out-of-bounds fix");
        Assert.Equal((5, x, y - PoolMath.One), (fix.Ball, fix.X, fix.Y));
        Assert.True(game.Context.Geometry.PlayAreaBalls.ContainsPoint(ball.X, ball.Y));
    }
}
