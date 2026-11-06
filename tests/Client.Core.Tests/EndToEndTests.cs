using System;
using System.Linq;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Core.Tests;

/// <summary>Two C# clients playing on the real C# server, in-process on a simulated clock.</summary>
public class EndToEndTests
{
    private readonly InProcessServer _server = new();

    private sealed record Game(
        InProcessServer.Connection Alice, PoolTableClient AliceTable,
        InProcessServer.Connection Bob, PoolTableClient BobTable)
    {
        public int Number => AliceTable.Number;

        public (InProcessServer.Connection Connection, PoolTableClient Table) Shooter =>
            AliceTable.IsMyTurn ? (Alice, AliceTable) : (Bob, BobTable);

        public (InProcessServer.Connection Connection, PoolTableClient Table) Other =>
            AliceTable.IsMyTurn ? (Bob, BobTable) : (Alice, AliceTable);
    }

    private Game StartGame(TableOptions options)
    {
        var alice = _server.Connect("alice");
        var bob = _server.Connect("bob");
        PoolTableClient? aliceTable = null;
        PoolTableClient? bobTable = null;
        alice.Room.JoinedTable += tableClient => aliceTable = tableClient;
        bob.Room.JoinedTable += tableClient => bobTable = tableClient;

        alice.Room.CreateTable(options);
        _server.RunUntil(() => aliceTable is not null, 2_000);
        aliceTable!.Sit(0);
        _server.RunUntil(() => aliceTable.MySeat == 0, 2_000);
        Assert.NotNull(bob.Room.Tables[aliceTable.Number]);
        bob.Room.JoinAndSit(aliceTable.Number, 1);
        _server.RunUntil(() => bobTable?.MySeat == 1 && aliceTable.Seats[1] is not null, 2_000);

        _server.RunUntil(() => aliceTable.CanStart && bobTable!.CanStart, 10_000);
        aliceTable.StartGame();
        bobTable!.StartGame();
        _server.RunUntil(() => aliceTable.IsRunning && bobTable.IsRunning, 2_000);
        Assert.True(aliceTable.IsMyTurn ^ bobTable.IsMyTurn);

        return new Game(alice, aliceTable, bob, bobTable);
    }

    /// <summary>A firm shot of the cue ball straight at the 1 ball.</summary>
    private static ShotRequest ShotAtOneBall(PoolTableClient table, int power = 80)
    {
        var cue = table.Pool.GetBall(0);
        var target = table.Pool.Balls.First(ball => ball.Index != 0 && !ball.InSlot);
        var deltaX = target.X.Raw - (long)cue.X.Raw;
        var deltaY = target.Y.Raw - (long)cue.Y.Raw;
        var length = Math.Sqrt(deltaX * (double)deltaX + deltaY * (double)deltaY);
        var pull = Fixed.FromInt(power).Raw / length;
        var cueTip = new YIPoint(Fixed.FromRaw((int)(cue.X.Raw - deltaX * pull)), Fixed.FromRaw((int)(cue.Y.Raw - deltaY * pull)));

        return new ShotRequest(0, cueTip, new YIPoint(), new YIPoint(), -1, power);
    }

    private static string Hex(ShotResult result)
    {
        var writer = new JavaDataWriter();
        result.Write(writer);

        return Convert.ToHexStringLower(writer.WrittenSpan);
    }

    [Fact]
    public void TheShootersSimulationMatchesTheServerAndBothTablesEndUpTheSame()
    {
        var game = StartGame(new TableOptions { Rated = true });
        var (shooter, table) = game.Shooter;
        var (other, otherTable) = game.Other;
        string? local = null;
        table.BallsStopped += result => local ??= Hex(result);
        var turn = table.Pool.TurnNumber;

        Assert.True(table.Strike(ShotAtOneBall(table)));
        _server.RunUntil(() => other.Received(game.Number, 0x9b).Any() && otherTable.Pool.Phase == GamePhase.Aiming
            && table.Pool.Phase == GamePhase.Aiming && table.Pool.TurnNumber > turn, 60_000);

        // The shooter's balls stopped a network hop before the server's, where the server took its result.
        var server = Convert.ToHexStringLower(shooter.Received(game.Number, 0x9b).Single().AsSpan(3));
        Assert.Equal(server, local);
        // …so it reported its own result too (0x85: turn number, then the same body).
        var report = Assert.Single(shooter.TableCommands(game.Number, 0x85)).Message;
        Assert.Equal(server, Convert.ToHexStringLower(report.AsSpan(7)));
        Assert.Empty(other.TableCommands(game.Number, 0x85));
        // The other player's table, wherever its own replay of the shot had got to, ends where the server's did.
        Assert.Equal(server, Convert.ToHexStringLower(other.Received(game.Number, 0x9b).Single().AsSpan(3)));
        Assert.Equal(Hex(table.Pool.BuildShotResult()), Hex(otherTable.Pool.BuildShotResult()));
        Assert.Equal(table.Pool.TurnNumber, otherTable.Pool.TurnNumber);
        Assert.True(game.AliceTable.IsMyTurn ^ game.BobTable.IsMyTurn);
    }

    [Fact]
    public void ResigningEndsTheGameForBothAndRecordsIt()
    {
        var game = StartGame(new TableOptions { Rated = true });
        var over = 0;
        var games = game.AliceTable.FinishedGameCount;
        game.AliceTable.GameOver += _ => over++;
        game.BobTable.GameOver += _ => over++;
        game.AliceTable.Resign();
        _server.RunUntil(() => over == 2, 5_000);
        Assert.False(game.AliceTable.IsRunning);
        Assert.False(game.BobTable.IsRunning);
        Assert.Equal(games + 1, game.AliceTable.FinishedGameCount); // the server counts from 1, as the original did
    }

    [Fact]
    public void AimIsRelayedAtMostOncePerSecond()
    {
        var game = StartGame(new TableOptions());
        var (shooter, table) = game.Shooter;
        var (_, watcher) = game.Other;
        var before = shooter.TableCommands(game.Number, 0x80).Count();
        var start = _server.NowMilliseconds;

        for (var i = 0; i < 300; i++) // 4.5 s of continuous aiming
        {
            table.SetCue(new CueState { TipX = i << 16, Power = i % 100 });
            _server.Step();
        }

        var sent = shooter.TableCommands(game.Number, 0x80).Skip(before).Select(command => command.TimeMs).ToList();
        Assert.InRange(sent.Count, 4, 5);
        Assert.All(sent.Zip(sent.Skip(1)), pair => Assert.True(pair.Second - pair.First >= 1000, $"{pair.First} → {pair.Second}"));
        _server.RunFor(1_100);
        Assert.Equal(299 << 16, watcher.RemoteCue.TipX); // the last aim made it across
        Assert.True(sent[0] - start <= 1_000);
    }

    [Fact]
    public void AnUntimedTurnExpiresAfterThreeMinutes()
    {
        var game = StartGame(new TableOptions());
        var (shooter, table) = game.Shooter;
        Assert.True(table.ClockRunning);
        _server.RunFor(179_000);
        Assert.Empty(shooter.TableCommands(game.Number, '('));
        _server.RunFor(1_100);
        var expired = Assert.Single(shooter.TableCommands(game.Number, '('));
        Assert.Empty(shooter.TableCommands(game.Number, 0x91)); // no per-move timer on this table
        Assert.InRange(expired.TimeMs, 179_000, 181_000);
    }

    [Fact]
    public void ATimedTableAsksForTheTurnWhenThePerMoveTimeRunsOut()
    {
        var game = StartGame(new TableOptions { TimerSeconds = 30 });
        // The break is ball in hand, which always gets three minutes.
        Assert.True(game.Shooter.Table.Pool.InitialAimState);
        Assert.InRange(game.Shooter.Table.ClockRemainingMilliseconds, 179_000, 180_000);
        Break(game);

        var (shooter, table) = game.Shooter;
        Assert.False(table.Pool.InitialAimState); // a clean break: a normal turn
        var turn = table.Pool.TurnNumber;
        Assert.InRange(table.ClockRemainingMilliseconds, 29_000, 30_000);
        var start = _server.NowMilliseconds;
        _server.RunFor(31_000);
        var request = shooter.TableCommands(game.Number, 0x91).First();
        Assert.Equal(turn, new JavaDataReader(request.Message.AsMemory(3)).ReadInt());
        Assert.InRange(request.TimeMs - start, 29_000, 30_100);
    }

    /// <summary>Breaks and waits until the next shot can be played.</summary>
    private void Break(Game game)
    {
        var table = game.Shooter.Table;
        var turn = table.Pool.TurnNumber;
        Assert.True(table.Strike(ShotAtOneBall(table)));
        _server.RunUntil(() => game.AliceTable.Pool.TurnNumber > turn && game.BobTable.Pool.TurnNumber > turn
            && game.AliceTable.Pool.Phase == GamePhase.Aiming && game.BobTable.Pool.Phase == GamePhase.Aiming, 60_000);
    }

    [Fact]
    public void AvatarChangesAreSentOnceTheArrowsStop()
    {
        var game = StartGame(new TableOptions());
        var alice = game.Alice;
        int Sent() => alice.Sent.Count(sentMessage => sentMessage.Message[0] == 'F');

        game.AliceTable.CycleAvatar(false);
        _server.RunFor(4_000);
        game.AliceTable.CycleAvatar(false);
        game.AliceTable.CycleAvatar(false);
        _server.RunFor(7_900);

        Assert.Equal(0, Sent()); // 533 client ticks (~8 s) after the last click
        _server.RunFor(200);
        Assert.Equal(1, Sent());

        var avatarMessage = alice.Sent.Single(sentMessage => sentMessage.Message[0] == 'F').Message;
        Assert.Equal(game.AliceTable.SeatAvatars[0], avatarMessage[1]);

        _server.RunFor(9_000);
        Assert.Equal(1, Sent());
    }
}
