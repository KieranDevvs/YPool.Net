using System.Collections.Generic;
using System.Linq;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Core.Tests;

/// <summary>The server racks 9-ball a hair differently each game, and every table has its rack (docs/divergences.md row 66).</summary>
public class NineBallRackTests
{
    private const int Games = 4;

    private readonly InProcessServer _server = new();

    [Fact]
    public void EachGameHasItsOwnRackAndEveryTableTheSame()
    {
        var played = StartGame();
        played.Come("carol");
        var racks = new List<string>();

        for (var game = 0; game < Games; game++)
        {
            if (game > 0)
            {
                played.Guests[0].Table.Resign();
                _server.RunUntil(() => played.Screens.All(table => !table.IsRunning), 5_000);
                played.Start();
            }

            played.Come($"late{game}");
            var rack = played.Places();
            Assert.All(played.Screens, table => Assert.Equal(rack, PlayedTable.Places(table)));
            racks.Add(rack);
        }

        Assert.Equal(Games, racks.Distinct().Count());
    }

    /// <summary>
    /// A break that never reaches the rack puts the cue ball back on its spot, on every table: each used to compare the
    /// rack with one it had shuffled itself, so only the server knew it was still the break.
    /// </summary>
    [Fact]
    public void EveryTableKnowsTheRackIsUntouched()
    {
        var played = StartGame();
        Assert.True(played.Shoot(played.Shooter.Table, new Vec(0, 60 << 16))); // up and down the table
        Assert.All(played.Screens, table =>
        {
            Assert.True(table.Pool.IsBehindLine);
            Assert.Equal(played.Places(), PlayedTable.Places(table));
        });
        Assert.True(BetweenShots.IsUntouched(played.Balls.Balls, played.Balls.Racked, PoolRules.CueBall));
        Assert.True(played.Shooter.Table.Pool.BallInHand);
    }

    private PlayedTable StartGame()
    {
        var played = new PlayedTable(_server, new TableOptions { NineBall = true, Rated = false }, recording: false, "alice", "bob");
        played.Start();

        return played;
    }
}
