using System;
using Xunit;
using YPool.Common.Tests.Fuzz;
using YPool.Common.Tests.Reference;
using YPool.Original.Numerics;
using YPool.Original.Pool;

namespace YPool.Common.Tests.Original;

/// <summary>A pocket takes every ball that comes within its reach (docs/divergences.md row 63).</summary>
public class PocketReachTests
{
    /// <summary>A moving ball anywhere in a pocket's reach (every quarter of a pixel, all six pockets) is taken by it.</summary>
    [Fact]
    public void EveryPointInAPocketsReachTakesABall()
    {
        var game = TableWithOnlyTheCueBall();
        var cue = game.Balls[0];
        var pockets = game.Context.Geometry.Pockets;

        foreach (var pocket in pockets)
        {
            for (var x = -56; x <= 56; x++)
            {
                for (var y = -56; y <= 56; y++)
                {
                    var ballX = pocket.X + Fixed.FromRaw(x << 14);
                    var ballY = pocket.Y + Fixed.FromRaw(y << 14);

                    if (!pocket.Captures(ballX, ballY))
                    {
                        continue;
                    }

                    cue.PocketIndex = -1;
                    cue.SetCoordinates(ballX, ballY);
                    cue.Velocity.Set(Fixed.FromRaw(1), Fixed.Zero);
                    cue.CheckSlots(pockets);
                    Assert.True(cue.PocketIndex == pocket.Index, $"pocket {pocket.Index} doesn't take a ball at {ballX.ToDouble()}, {ballY.ToDouble()}");
                }
            }
        }
    }

    /// <summary>
    /// The area where pockets aren't looked for is out of every pocket's reach, its pull included: the point of the
    /// area nearest each pocket is further off than that.
    /// </summary>
    [Fact]
    public void NoPocketReachesTheAreaWhereTheyArentLookedFor()
    {
        var geometry = new PoolContext(() => 0.0).Geometry;
        var area = geometry.ClearOfPocketsArea;

        foreach (var pocket in geometry.Pockets)
        {
            var nearestX = Math.Clamp(pocket.X.ToDouble(), area.Left, area.Left + area.Width);
            var nearestY = Math.Clamp(pocket.Y.ToDouble(), area.Top, area.Top + area.Height);
            var distance = Math.Sqrt(Math.Pow(nearestX - pocket.X.ToDouble(), 2) + Math.Pow(nearestY - pocket.Y.ToDouble(), 2));
            Assert.True(distance > (pocket.Radius + Pocket.Margin).ToDouble() + 0.1, $"pocket {pocket.Index} reaches it: {distance}");
        }
    }

    private static PoolGame TableWithOnlyTheCueBall()
    {
        var game = OriginalShots.BlankTable();
        var pocket = game.Context.Geometry.Pockets[0];

        for (var ball = 1; ball < FuzzShot.BallCount; ball++)
        {
            game.Engine.SetPosition(ball, pocket.X, pocket.Y, pocket.IndexByte);
        }

        return game;
    }
}
