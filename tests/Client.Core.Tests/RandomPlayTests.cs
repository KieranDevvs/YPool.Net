using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Common.Pool.Kernel;
using YPool.Server.Rooms;
using YPool.Server.Tests;

namespace YPool.Client.Core.Tests;

/// <summary>
/// Players who do anything at any moment, on lines from quick to very slow: whatever crosses on the way, every screen soon shows
/// what the server has, and a screen never shows a game that the server didn't have.
/// </summary>
public class RandomPlayTests
{
    private const int Actions = 120;

    private static readonly string[] Names = ["alice", "bob", "carol"];

    [Theory]
    [InlineData(1, 0, false, false)]
    [InlineData(2, 45, false, false)]
    [InlineData(3, 45, true, false)]
    [InlineData(4, 150, false, false)]
    [InlineData(5, 400, true, false)]
    [InlineData(6, 1_500, false, false)]
    [InlineData(7, 3_500, false, false)]
    [InlineData(8, 45, false, true)]
    [InlineData(9, 700, true, true)]
    public void EveryScreenEndsUpWithWhatTheServerHas(int seed, int latency, bool nineBall, bool training) =>
        Assert.NotEqual(0, Play(seed, latency, nineBall, training));

    /// <summary>More of the same: YPOOL_RANDOM_PLAY says how many games, and from which seed on ("500 from 1000").</summary>
    [Fact]
    public void ManyMoreWhenAskedFor()
    {
        if (Environment.GetEnvironmentVariable("YPOOL_RANDOM_PLAY")?.Split(" from ") is not [var count, var first])
        {
            return;
        }

        int[] latencies = [0, 15, 45, 150, 400, 1_500, 3_500];
        Parallel.For(int.Parse(first, CultureInfo.InvariantCulture), int.Parse(first, CultureInfo.InvariantCulture) + int.Parse(count, CultureInfo.InvariantCulture),
            new ParallelOptions { MaxDegreeOfParallelism = Math.Max(Environment.ProcessorCount / 2, 1) }, seed =>
            {
                try
                {
                    Play(seed, latencies[seed % latencies.Length], seed % 5 < 2, seed % 4 == 3);
                }
                catch (Exception exception)
                {
                    throw new InvalidOperationException($"seed {seed}: {exception.Message}", exception);
                }
            });
    }

    /// <summary>One table, from first to last. Gives how many shots were struck at it.</summary>
    private static int Play(int seed, int latency, bool nineBall, bool training)
    {
        var random = new Random(seed);
        var server = new InProcessServer { LatencyMilliseconds = latency };
        var players = Names.Select(name => server.Connect(name, wait: false)).ToList();
        server.RunUntil(() => players.All(player => player.Room.State == Room.RoomState.InRoom), 6L * latency + 1_000);
        players[0].Room.CreateTable(new TableOptions { NineBall = nineBall, Training = training, Rated = seed % 2 == 0, TimerSeconds = training || seed % 3 != 0 ? null : 20 });
        server.RunFor(4L * latency + 100);
        Assert.NotNull(players[0].Room.Tables[1]);
        var shots = 0;

        for (var action = 0; action < Actions && players[0].Room.Tables[1] is not null; action++)
        {
            Act(random, players[random.Next(players.Count)].Room, ref shots);
            server.RunFor(random.Next(4) switch
            {
                0 => 0,
                1 => random.Next(200),
                2 => random.Next(2_000),
                _ => random.Next(9_000),
            });
        }

        // Until nothing has happened for long enough that any shot has ended and all news has come.
        var tables = server.Lobby.FindRoom("beginner_lounge")!.Tables;
        (int Turn, RulesState? Game) before;

        do
        {
            before = tables[1] is null ? default : (tables.StateOf(1).Turn, tables.StateOf(1).Game);
            server.RunFor(2L * latency + 11_000);
        }
        while (tables[1] is not null && (tables.StateOf(1).Turn, tables.StateOf(1).Game) != before);

        Compare(tables, players.Select(player => player.Room));

        return shots;
    }

    private static void Compare(RoomTables tables, IEnumerable<RoomClient> rooms)
    {
        foreach (var room in rooms)
        {
            Assert.Equal(tables[1] is null, room.Tables[1] is null);

            if (tables[1] is not { } table || room.Tables[1] is not { } info)
            {
                continue;
            }

            var state = tables.StateOf(1);
            Assert.Equal(state.There.Select(tables.NameOf), info.Watchers.Select(player => player.Name));
            Assert.Equal([tables.NameOf(state.Seat0.Sitter), .. table.Settings.Training ? Array.Empty<string>() : [tables.NameOf(state.Seat1.Sitter)]],
                info.Seats.Select(player => player?.Name ?? ""));

            if (info.Client is { } client)
            {
                Assert.Equal((state.GameNumber, state.Turn), (client.State.GameNumber, client.State.Turn));
                Assert.Equal(Screens.Seen(state, tables.NumberOf(room.MyName!)).Game, client.Pool.Rules);
                Assert.Equal(PlayedTable.Places(table.Balls), PlayedTable.Places(client));
                Assert.Equal(tables.NameOf(state.Host), client.Host);
            }
        }
    }

    /// <summary>One thing that a player's screen lets them ask, or that a slow or changed one asks all the same.</summary>
    private static void Act(Random random, RoomClient room, ref int shots)
    {
        if (room.Tables[1]?.Client is not { } table)
        {
            room.JoinAndSit(1, random.Next(2));

            return;
        }

        if (table.MySeat < 0)
        {
            table.Sit(random.Next(table.Seats.Length));

            return;
        }

        switch (random.Next(28))
        {
            case 0:
                table.Stand();
                break;
            case 1:
                table.Leave();
                break;
            case 2:
                table.Resign();
                break;
            case 3:
                table.RequestCancel(random.Next(3) == 0);
                break;
            case 4 or 5:
                table.AnswerCancel(random.Next(4) == 0);
                break;
            case 6:
                table.EndAlone(random.Next(2) == 0);
                break;
            case 7:
                table.Reset();
                break;
            case 8 or 9 or 10:
                Place(random, table);
                break;
            case 11:
                table.SetCue(table.Cue with { Pull = random.Next(121) });
                break;
            case 12:
                // A cue pulled back further than it goes: refused.
                if (table.IsMyTurn && table.Pool.IsAiming)
                {
                    table.SendStrike(0, new Vec(-200 << 16, 0), default, 1);
                }

                break;
            default:
                Play(random, table, ref shots);
                break;
        }
    }

    private static void Place(Random random, PoolTableClient table)
    {
        var ball = table.Settings.Training ? random.Next(table.Pool.Balls.Length) : 0;
        table.PlaceBall(ball, random.Next(40, 510) << 16, random.Next(40, 255) << 16);
    }

    private static void Play(Random random, PoolTableClient table, ref int shots)
    {
        if (!table.Pool.Running)
        {
            table.StartGame();
        }
        else if (table.Pool.Phase == RulesPhase.ChoosingGroup)
        {
            table.ChooseMyGroup(random.Next(2) == 0 ? BallGroup.Solids : BallGroup.Stripes);
        }
        else if (table.IsMyTurn && !table.Pool.Balls[0].InSlot)
        {
            table.CallPocket(random.Next(6));
            var targets = table.Pool.Balls.Where(ball => ball.Index != 0 && !ball.InSlot).ToList();
            shots += targets.Count > 0 && table.Strike(0, TestStrike.At(table.Pool, random.Next(20, 131), targets[random.Next(targets.Count)].Index),
                TestStrike.Spin(random.Next(-3, 4), random.Next(-3, 4))) ? 1 : 0;
        }
    }
}
