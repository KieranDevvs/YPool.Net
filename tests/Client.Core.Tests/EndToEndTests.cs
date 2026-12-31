using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Messages;
using YPool.Server.Tests;

namespace YPool.Client.Core.Tests;

/// <summary>
/// The C# client against the C# server: two real <see cref="RoomClient"/>s play on a real <see cref="Server.Rooms.Lobby"/>,
/// with physics on all three sides.
/// </summary>
public class EndToEndTests
{
    private readonly InProcessServer _server = new();

    private PlayedTable StartGame(TableOptions options)
    {
        var played = new PlayedTable(_server, options, recording: false, "alice", "bob");
        played.Start();

        return played;
    }

    [Fact]
    public void AGameStartsOnceBothTablesHaveConfirmedIt()
    {
        var played = new PlayedTable(_server, new TableOptions(), recording: false, "alice", "bob");
        var (alice, bob) = (played.Guests[0], played.Guests[1]);
        Assert.All(played.Screens, table => Assert.True(table.IsReadyToStart));
        alice.Table.StartGame();
        _server.RunUntil(() => bob.Table.SitBegin[0], 2_000);
        Assert.Equal(RulesPhase.Over, played.State.Game.Phase);
        bob.Table.StartGame();
        _server.RunUntil(() => alice.Table.State.Game.Phase == RulesPhase.Confirming, 2_000);
        Assert.False(alice.Table.IsRunning);
        _server.RunUntil(() => played.Screens.All(table => table.IsRunning), 2_000);

        Assert.Single(alice.Connection.Commands<ClientMessage.Ask>(), sent => sent.Message.Kind == TableCommandKind.Confirm);
        Assert.Single(bob.Connection.Commands<ClientMessage.Ask>(), sent => sent.Message.Kind == TableCommandKind.Confirm);
        Assert.True(alice.Table.IsMyTurn ^ bob.Table.IsMyTurn);
        Assert.All(played.Screens, table => Assert.Equal(played.Places(), PlayedTable.Places(table)));
    }

    [Fact]
    public void TheShootersBallsStopWhereTheServersDoAndBothTablesEndUpTheSame()
    {
        var played = StartGame(new TableOptions());
        var shooter = played.Shooter.Table;
        TableBalls? local = null;
        shooter.BallsStopped += () => local ??= shooter.Pool.Engine.Now;
        var turn = played.State.Turn;

        Assert.True(played.Shoot(80));

        Assert.True(local.HasValue);
        var stopped = local.Value;
        Assert.True(played.State.Turn > turn);

        for (var ball = 1; ball < Common.Pool.Kernel.Table.Count; ball++)
        {
            Assert.Equal(played.Balls.Balls[ball].Place, stopped.Balls[ball].Place);
            Assert.Equal(played.Balls.Balls[ball].Pocket, stopped.Balls[ball].Pocket);
        }

        Assert.All(played.Screens, table =>
        {
            Assert.Equal(played.Places(), PlayedTable.Places(table));
            Assert.Equal(played.State.Turn, table.State.Turn);
            Assert.Equal(played.State.Game, table.Pool.Rules);
        });
        Assert.True(played.Guests[0].Table.IsMyTurn ^ played.Guests[1].Table.IsMyTurn);
    }

    [Fact]
    public void WhoeverComesInTheMiddleOfAShotSeesTheRestOfIt()
    {
        var played = StartGame(new TableOptions());
        var shooter = played.Shooter.Table;
        var turn = played.State.Turn;
        Assert.True(shooter.Strike(0, TestStrike.At(shooter.Pool, 120), default));
        _server.RunFor(900);
        var carol = played.Come("carol").Table;
        Assert.True(carol.Pool.Engine.IsRolling);
        Assert.Equal(RulesPhase.Moving, carol.Pool.Phase);
        string? local = null;
        carol.BallsStopped += () => local = PlayedTable.Places(carol);
        string? server = null;
        _server.RunUntil(() =>
        {
            server ??= played.State.Turn > turn ? played.Places() : null;

            return played.Screens.All(table => table.State.Turn > turn);
        }, 60_000);

        Assert.Equal(server, local);
        Assert.Equal(played.Places(), PlayedTable.Places(carol));
    }

    /// <summary>Whoever comes during a shot sees the potted balls roll where, and when, everybody else does.</summary>
    [Fact]
    public void TheRailIsTheSameForWhoeverComesDuringAShot()
    {
        var played = StartGame(new TableOptions());

        // Not at the start of the rail's own count, which a strike starts again.
        _server.RunFor(300);
        played.Put((PoolRules.CueBall, new Vec(130 << 16, 130 << 16)), (1, new Vec(65 << 16, 65 << 16)));
        _server.RunFor(300);
        var shooter = played.Shooter.Table;
        Assert.True(shooter.Strike(PoolRules.CueBall, TestStrike.At(shooter.Pool, 60, 1), default));
        _server.RunUntil(() => Rail.HasDropped(played.Balls.Balls[1]), 5_000);
        var watcher = played.Others.Single().Table;
        var carol = played.Come("carol").Table;
        var (theirs, hers) = (new List<string>(), new List<string>());

        for (var i = 0; i < 100; i++)
        {
            theirs.Add(OnTheRail(watcher));
            hers.Add(OnTheRail(carol));
            _server.RunFor(15);
        }

        // Her window opened a tick after the news of the table came.
        Assert.Equal(theirs[..^1], hers[1..]);
        Assert.Equal(1, carol.Pool.Engine.RailState.Out);
    }

    private static string OnTheRail(PoolTableClient table)
    {
        var rail = table.Pool.Engine.RailState;

        return $"{rail.Out} out, {rail.Waiting} waiting, {rail.Ticks} ticks, the first at {rail.Line[0].X}";
    }

    [Fact]
    public void ResigningEndsTheGameForBothAndRecordsIt()
    {
        var played = StartGame(new TableOptions { Rated = true });
        var winners = new List<int>();
        var ended = new List<GameNews>();
        var alice = played.Guests[0];

        foreach (var guest in played.Guests)
        {
            guest.Table.GameOver += winners.Add;
            guest.Connection.Room.GameEnded += ended.Add;
        }

        alice.Table.Resign();
        _server.RunUntil(() => winners.Count == 2 && ended.Count == 2, 5_000);

        Assert.All(winners, winner => Assert.Equal(1, winner));
        Assert.All(ended, news => Assert.Equal(new GameNews(played.Number, "alice", "bob", 1, true), news));
        Assert.All(played.Screens, table =>
        {
            Assert.False(table.IsRunning);
            Assert.Equal(1, table.FinishedGameCount);
        });
        _server.RunUntil(() => _server.Database.Games.Count > 0, 2_000);
        Assert.Single(_server.Database.Games);
        Assert.True(_server.Database.Accounts["bob"].Rating > _server.Database.Accounts["alice"].Rating);
    }

    /// <summary>A result that was never heard of comes again with the next login, once.</summary>
    [Fact]
    public void WhoeverWasAwayWhenTheGameEndedIsToldOfItOnce()
    {
        var played = StartGame(new TableOptions { Rated = true });
        var (alice, bob) = (played.Guests[0], played.Guests[1]);
        var told = new List<GameNews>();
        alice.Connection.Room.GameEnded += told.Add;
        alice.Connection.Room.Exit();
        _server.RunUntil(() => played.State.Seat0.Sitter == TableRules.Nobody, 2_000);
        bob.Table.Resign();
        _server.RunUntil(() => !played.State.Game.Phase.Equals(RulesPhase.Aiming), 2_000);
        Assert.Empty(told);

        for (var login = 0; login < 2; login++)
        {
            var again = _server.Connect("alice", options: alice.Connection.Room.Options, attach: room => room.GameEnded += told.Add);
            _server.RunFor(500);
            Assert.Equal(new GameNews(played.Number, "alice", "bob", 0, true), Assert.Single(told));
            again.Room.Exit();
            _server.RunFor(500);
        }
    }

    [Fact]
    public void AimIsRelayedAtMostOncePerSecond()
    {
        var played = StartGame(new TableOptions());
        var shooter = played.Shooter;
        var watcher = played.Others.Single().Table;
        var before = shooter.Connection.Commands<ClientMessage.Cue>().Count();
        var start = _server.NowMilliseconds;
        var cue = shooter.Table.Cue;

        for (var i = 0; i < 300; i++) // 4.5 s of continuous aiming
        {
            shooter.Table.SetCue(cue with { Pull = i % 100, Mark = new Vec(i % 13 << 16, 0) });
            _server.Step();
        }

        var sent = shooter.Connection.Commands<ClientMessage.Cue>().Skip(before).Select(command => command.TimeMs).ToList();
        Assert.InRange(sent.Count, 4, 5);
        Assert.All(sent.Zip(sent.Skip(1)), pair => Assert.True(pair.Second - pair.First >= 1000, $"{pair.First} → {pair.Second}"));
        _server.RunFor(1_100);
        Assert.Equal(cue with { Pull = 99, Mark = new Vec(299 % 13 << 16, 0) }, watcher.Cue); // the last aim made it across
        Assert.True(sent[0] - start <= 1_000);
    }

    [Fact]
    public void AnUntimedTableHasNoClock()
    {
        var played = StartGame(new TableOptions());
        var turn = played.State.Turn;
        _server.RunFor(200_000);
        Assert.All(played.Screens, table => Assert.False(table.ClockRunning));
        Assert.Equal(turn, played.State.Turn);
    }

    [Fact]
    public void ATimedTurnPassesWhenItsTimeIsUp()
    {
        var played = StartGame(new TableOptions { TimerSeconds = 30 });
        // The break is ball in hand, which always gets three minutes.
        Assert.True(played.Shooter.Table.Pool.BallInHand);
        Assert.InRange(played.Shooter.Table.ClockRemainingMilliseconds, 178_000, 180_000);
        Assert.True(played.Shoot(80));

        var (shooter, watcher) = (played.Shooter.Table, played.Others.Single().Table);
        Assert.False(shooter.Pool.BallInHand); // a clean break: a normal turn
        var turn = played.State.Turn;
        Assert.InRange(shooter.ClockRemainingMilliseconds, 28_000, 30_000);
        var elapsed = 0;
        shooter.TurnTimeElapsed += () => elapsed++;
        watcher.TurnTimeElapsed += () => elapsed++;

        // The screen's clock runs out first, and from then on it takes no strike.
        _server.RunUntil(() => !shooter.ClockRunning, 30_000);
        Assert.Equal(turn, played.State.Turn);
        Assert.False(shooter.Strike(0, TestStrike.At(shooter.Pool, 80), default));
        _server.RunFor(2_000);
        Assert.Equal(turn + 1, played.State.Turn);
        Assert.Equal(2, elapsed);
        Assert.True(watcher.IsMyTurn);
        Assert.True(watcher.Pool.BallInHand);
        Assert.InRange(watcher.ClockRemainingMilliseconds, 170_000, 180_000);
    }

    [Fact]
    public void AvatarChangesAreSentOnceTheArrowsStop()
    {
        var played = StartGame(new TableOptions());
        var alice = played.Guests[0];
        int Sent() => alice.Connection.Commands<ClientMessage.SetAvatar>().Count();

        alice.Table.CycleAvatar(false);
        _server.RunFor(4_000);
        alice.Table.CycleAvatar(false);
        alice.Table.CycleAvatar(false);
        _server.RunFor(7_900);

        Assert.Equal(0, Sent()); // 533 client ticks (~8 s) after the last click
        _server.RunFor(200);
        Assert.Equal(1, Sent());

        var avatarMessage = alice.Connection.Commands<ClientMessage.SetAvatar>().Single().Message;
        Assert.Equal(alice.Table.SeatAvatars[0], avatarMessage.Avatar);

        _server.RunFor(9_000);
        Assert.Equal(1, Sent());
    }

    /// <summary>
    /// The ball goes where it is put once the server has said so, on every screen at the same time; where it can't go it isn't sent.
    /// </summary>
    [Fact]
    public void ABallInHandGoesWhereTheServerSaysOnEveryScreen()
    {
        var played = StartGame(new TableOptions());
        var shooter = played.Shooter.Table;
        var watcher = played.Others.Single().Table;
        var from = played.Balls.Balls[0].Place;
        var to = new Vec(from.X - (20 << 16), from.Y + (30 << 16));
        var placed = 0;
        shooter.BallPlaced += ball => placed += ball.Index == 0 ? 1 : 100;
        watcher.BallPlaced += ball => placed += ball.Index == 0 ? 1 : 100;

        Assert.False(shooter.PlaceBall(0, 5 << 16, 5 << 16)); // off the table
        Assert.False(watcher.PlaceBall(0, to.X, to.Y)); // not their shot
        Assert.True(shooter.PlaceBall(0, to.X, to.Y));
        Assert.False(shooter.Strike(0, TestStrike.At(shooter.Pool, 80), default)); // until the server has answered
        _server.RunFor(500);

        Assert.Equal(to, played.Balls.Balls[0].Place);
        Assert.All(played.Screens, table => Assert.Equal(played.Places(), PlayedTable.Places(table)));
        Assert.Equal(2, placed);
        Assert.True(played.Shoot(80));
    }

    [Fact]
    public void ARequestToCancelIsAnsweredAndEndsTheGame()
    {
        var played = StartGame(new TableOptions { Rated = true });
        var (alice, bob) = (played.Guests[0].Table, played.Guests[1].Table);
        var heard = new List<string>();
        bob.CancelRequested += seat => heard.Add($"asked by {seat}");
        bob.CancelRequestClosed += seat => heard.Add($"closed {seat}");
        alice.CancelRefused += name => heard.Add($"{name} won't");
        alice.Refused += (kind, why, _) => heard.Add($"{kind} {why}");
        bob.GameCancelled += () => heard.Add("cancelled for bob");
        played.Guests[0].Connection.Room.GameEnded += news => heard.Add($"{news.WinnerName ?? "nobody"} won for alice");

        alice.RequestCancel(toLeave: false);
        _server.RunFor(500);
        bob.AnswerCancel(accept: false);
        _server.RunFor(500);
        Assert.Equal(["asked by 0", "bob won't", "closed 0"], heard);
        Assert.True(alice.IsRunning);
        heard.Clear();

        // Not again until the next shot.
        Assert.False(alice.MayAsk(TableCommandKind.AskToCancel));
        alice.RequestCancel(toLeave: true);
        _server.RunFor(500);
        Assert.Equal(["AskToCancel RefusedAlready"], heard);
        Assert.True(played.Shoot(80));
        Assert.True(alice.MayAsk(TableCommandKind.AskToCancel));
        alice.RequestCancel(toLeave: true);
        _server.RunFor(500);
        bob.AnswerCancel(accept: true);
        _server.RunFor(500);
        Assert.Contains("cancelled for bob", heard);
        Assert.Contains("nobody won for alice", heard);
        Assert.False(bob.IsRunning);
        Assert.True(alice.IsClosed); // and has left, as they asked for
        Assert.Null(bob.Seats[0]);
        Assert.Empty(_server.Database.Games);
    }
}
