using System.Collections.Generic;
using Xunit;
using YPool.Common.Numerics;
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
        var events = new List<(int Ball, string What, Fixed X, Fixed Y)>();
        game.Context.Diagnostic = (movedBall, what, x, y) => events.Add((movedBall.Index, what, x, y));

        var ball = game.GetBall(5);
        var inArea = game.Context.Geometry.InArea;
        // A quarter of the way along the top cushion (clear of the pockets), just outside the area balls may occupy, moving further out.
        var x = inArea.Left + inArea.Width / 4;
        var y = inArea.Top - Fixed.FromInt(3);
        ball.SetCoordinates(x, y);
        ball.Velocity.Set(Fixed.Zero, -Fixed.One);
        ball.NearCushion = true;
        ball.Advance(Fixed.One);

        var fix = Assert.Single(events, entry => entry.What == "out-of-bounds fix");
        Assert.Equal((5, x, y - Fixed.One), (fix.Ball, fix.X, fix.Y));
        Assert.True(game.Context.Geometry.PlayAreaBalls.ContainsPoint(ball.X, ball.Y));
    }
}
