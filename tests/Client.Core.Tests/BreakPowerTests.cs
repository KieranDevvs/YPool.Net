using System.Collections.Generic;
using System.Linq;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Core.Tests;

/// <summary>The server draws each game's break power as it starts, and every table plays the break with it (docs/divergences.md row 67).</summary>
public class BreakPowerTests
{
    private const int Games = 5;

    private readonly InProcessServer _server = new();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheSameBreakIsPlayedWithADifferentPowerEachGameAndTheSameOnEveryTable(bool nineBall)
    {
        var played = new PlayedTable(_server, new TableOptions { NineBall = nineBall, Rated = false }, recording: true, "alice", "bob");
        var speeds = new List<double>();

        for (var game = 0; game < Games; game++)
        {
            played.Start();

            // Someone who comes in after the start has the game's power too.
            played.Come($"late{game}");
            speeds.Add(Break(played));

            foreach (var guest in played.Guests)
            {
                var capture = guest.Shots!.Captures[^1];
                Assert.NotNull(capture.Server);
                Assert.Empty(capture.ServerDifferences);
                var replay = capture.Replay();
                Assert.Empty(capture.DifferencesFromServer(replay.Outcome!, replay.PutBack));
            }

            if (played.Guests[0].Table.IsRunning)
            {
                played.Guests[0].Table.Resign();
                _server.RunUntil(() => played.Screens.All(table => !table.IsRunning), 5_000);
            }
        }

        Assert.Equal(Games, speeds.Distinct().Count());
        // A break pulled all the way back loses up to 10 of its 120.
        Assert.InRange(speeds.Min() / speeds.Max(), 109.5 / 120, 0.9999);
    }

    [Fact]
    public void InTrainingEveryRackHasItsOwn()
    {
        var played = new PlayedTable(_server, new TableOptions { Training = true }, recording: false, "alice");
        played.Start();
        var speeds = new List<double>();
        var racks = 0;
        played.Guests[0].Table.TableReset += () => racks++;

        for (var rack = 0; rack < Games; rack++)
        {
            speeds.Add(Break(played));
            played.Guests[0].Table.Reset();
            _server.RunUntil(() => racks == rack + 1, 2_000);
            Assert.True(BetweenShots.IsUntouched(played.Balls.Balls, played.Balls.Racked, PoolRules.CueBall));
            Assert.Equal(played.Places(), PlayedTable.Places(played.Guests[0].Table));
        }

        Assert.Equal(Games, speeds.Distinct().Count());
    }

    /// <summary>A break pulled all the way back, straight at the rack: the speed it leaves with, at once, on the shooter's table.</summary>
    private static double Break(PlayedTable played)
    {
        var shooter = played.Shooter.Table;
        var speed = 0.0;
        shooter.Collision += kind =>
            speed = kind == CollisionKind.Cue ? Vectors.Length(shooter.Pool.Balls[0].Motion.Velocity) / 65536.0 : speed;
        Assert.True(played.Shoot(shooter, new Vec(-130 << 16, 0))); // 120 pixels from the ball's edge

        return speed;
    }
}
