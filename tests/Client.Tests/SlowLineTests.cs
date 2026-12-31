using System.Collections.Generic;
using System.Linq;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Client.Table;
using YPool.Common.Pool.Kernel;
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>What the windows show when messages take their time, or come all at once.</summary>
[Collection("windows")]
public class SlowLineTests
{
    private static readonly TableOptions Unrated = new() { Rated = false };

    private static string Places(PoolTableWindow window) => string.Join(" ", window.Client.Pool.Balls.Select(ball => $"{ball.X.Raw},{ball.Y.Raw},{ball.PocketIndex}"));

    /// <summary>
    /// The pocket for the eight ball is called, and the strike follows before anybody has answered the call. The shooter wins, and every
    /// screen says so.
    /// </summary>
    [Fact]
    public void ACallAndAStrikeAtOnceEndTheGameTheSameOnEveryScreen()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Unrated, "alice", "bob");
        table.Start(breaker: 0);
        const int pocket = 5;
        var corner = Pockets.Centre(pocket);
        room.Tables.Arrange(
            table.Number,
            table.State.Game with { Break = false, BallInHand = false, Group0 = BallGroup.Solids, OnTable = 1 | (1 << PoolRules.EightBall) },
            (PoolRules.CueBall, new Vec(corner.X + (100 << 16), corner.Y - (100 << 16))),
            (PoolRules.EightBall, new Vec(corner.X + (35 << 16), corner.Y - (35 << 16))));
        room.RunFor(300);
        var turn = table.State.Turn;
        var alice = table.WindowOf("alice").Client;

        room.Latency = 1_000;
        alice.CallPocket(pocket);
        Assert.NotEqual(pocket, alice.State.Game.CalledPocket);
        Assert.True(alice.Strike(PoolRules.CueBall, TestStrike.At(alice.Pool, 60, PoolRules.EightBall), default));
        table.Settle(turn);
        room.RunFor(1_100);

        Assert.Equal(0, table.State.Game.Winner);
        var text = "alice wins the game.";
        Assert.All(table.Windows, window => Assert.Contains(text, Pointer.Text(Assert.Single(Pointer.Find<GameOverDialog>(window.Container!)))));
    }

    /// <summary>
    /// A strike that is held up on its way to a watcher, and the result behind it: the whole shot is played, step by step as the shooter saw
    /// it, and what comes of it waits until the balls lie still.
    /// </summary>
    [Theory]
    [InlineData(300)]
    [InlineData(1_500)]
    [InlineData(9_000)]
    public void AShotThatArrivesLateIsPlayedOut(int late)
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Unrated, "alice", "bob");
        table.Start(breaker: 0);
        var alice = table.WindowOf("alice");
        var bob = table.WindowOf("bob");
        var turn = table.State.Turn;
        var seen = new Dictionary<PoolTableWindow, List<(string Places, int Turn)>> { [alice] = [(Places(alice), turn)], [bob] = [(Places(bob), turn)] };
        room.Stepped = () =>
        {
            foreach (var (window, steps) in seen)
            {
                if (Places(window) is var now && now != steps[^1].Places)
                {
                    steps.Add((now, window.State.Turn));
                }
            }
        };

        Assert.True(alice.Client.Strike(PoolRules.CueBall, TestStrike.At(alice.Client.Pool, 90), default));
        room.Latency = late;
        room.RunUntil(() => table.State.Game.Phase == RulesPhase.Moving, "the strike");
        room.Latency = 45;
        table.Settle(turn);

        Assert.True(seen[alice].Count > 100, "a break rolls for longer than that");
        Assert.Equal(seen[alice].Select(step => step.Places), seen[bob].Select(step => step.Places));

        // The turn passes when the last ball has come to rest here.
        Assert.All(seen.Values, steps => Assert.All(steps.SkipLast(1), step => Assert.Equal(turn, step.Turn)));
    }
}
