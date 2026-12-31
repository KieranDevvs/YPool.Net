using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Messages;

namespace YPool.Server.Tests;

/// <summary>What happens at a room's tables, as the players' screens hear of it.</summary>
public class RoomTablesTests : TableTestBase
{
    /// <summary>Whom a request may name: the players, nobody, somebody who has never been here, and no name at all.</summary>
    private static readonly string[] Named = [.. Names, "", "erin", "no such name!"];

    [Fact]
    public void AShotIsPlayedByEveryoneAndJudgedByTheServer()
    {
        var (alice, bob, carol) = Play(Rated);
        var racked = carol.Table(1).Balls;
        alice.Ask(1, TableCommandKind.Strike, 0, aim: AimAt(alice, 314, 110));

        foreach (var client in new[] { alice, bob, carol })
        {
            var table = client.Table(1);
            Assert.Equal(BallsNews.Struck, table.News);
            Assert.Equal(0, table.Struck);
            Assert.Equal(RulesPhase.Moving, table.State.Game.Phase);
        }

        // Carol's screen plays the shot by itself, and comes to the same.
        var balls = TablePlay.Struck(racked, 0, carol.Table(1).Aim);
        var log = default(ContactLog);
        var logged = 0;
        var ticks = 1;

        while (TablePlay.Roll(ref balls, ref log, ref logged))
        {
            ticks++;
        }

        Tick(ticks - 1);
        Assert.Equal(RulesPhase.Moving, Tables.StateOf(1).Game.Phase);
        Tick(1);
        Assert.Equal(BallsNews.Stopped, carol.Table(1).News);
        var now = carol.Table(1).Balls.Balls;

        for (var ball = 1; ball < Table.Count; ball++)
        {
            Assert.Equal(balls.Balls[ball].Pocket, now[ball].Pocket);
            Assert.True(!Table.IsInPlay(now[ball]) || balls.Balls[ball].Place == now[ball].Place, $"ball {ball}");
        }

        Assert.NotEqual(1, carol.Table(1).State.Turn);

        // All three hear the same of the game and of the balls.
        foreach (var other in new[] { alice, bob })
        {
            Assert.Equal(BallsNews.Stopped, other.Table(1).News);
            Assert.Equal(carol.Table(1).State.Turn, other.Table(1).State.Turn);
            Assert.Equal(carol.Table(1).State.Game, other.Table(1).State.Game);
            Assert.All(Enumerable.Range(0, Table.Count), ball => Assert.Equal(now[ball].Place, other.Table(1).Balls.Balls[ball].Place));
        }
    }

    [Fact]
    public void ARefusedStrikeSendsTheTableAsItIs()
    {
        var (alice, bob, carol) = Play(Rated);
        carol.Drain();
        bob.Drain();
        bob.Ask(1, TableCommandKind.Strike, 0, aim: AimAt(bob, 314, 110));
        var lines = bob.DrainLines();
        Assert.Equal("table 1 refused Strike NotAllowed \"\"", lines[0]);
        Assert.EndsWith("balls Now", lines[1]);
        alice.Ask(1, TableCommandKind.Strike, 0, aim: Straight(121) with { Hint = -1 });
        Assert.Contains("table 1 refused Strike NotAllowed \"\"", alice.DrainLines());
        Assert.Empty(carol.DrainLines());
    }

    [Fact]
    public void TheServerKeepsTheClock()
    {
        var (alice, bob, _) = Play(Rated with { Timer = 5 });
        var turn = alice.Table(1).State.Turn;

        // Alice has the break's time, and does nothing.
        Assert.Equal(0, alice.Table(1).State.Game.Turn);
        Clock.Advance(TimeSpan.FromMilliseconds(TableRules.TurnTime(Tables.StateOf(1)) - 30));
        Tick(1);
        Assert.Equal(turn, bob.Table(1).State.Turn);
        Tick(1);
        Assert.Equal(turn + 1, bob.Table(1).State.Turn);
        Assert.Equal(1, bob.Table(1).State.Game.Turn);
        Assert.True(bob.Table(1).State.Game.BallInHand);
    }

    [Fact]
    public void AStrikeThatComesTooLateIsRefused()
    {
        var (alice, _, _) = Play(Rated with { Timer = 5 });
        Clock.Advance(TimeSpan.FromMilliseconds(TableRules.TurnTime(Tables.StateOf(1))));
        alice.Drain();
        alice.Ask(1, TableCommandKind.Strike, 0, aim: AimAt(alice, 314, 110));
        var lines = alice.DrainLines();
        Assert.Contains("table 1 refused Strike TooLate \"\"", lines);
        Assert.EndsWith("balls Now", lines[^1]);
    }

    [Fact]
    public void WhoLosesByGoingAwayLosesTheGameAndTheirRating()
    {
        var (alice, bob, _) = Play(Rated);
        alice.Session.Close();
        Clock.Advance(TimeSpan.FromMilliseconds(TableRules.Patience));
        Tick(1);
        Assert.False(Lobby.Profiles.ContainsKey("alice"));
        bob.Ask(1, TableCommandKind.Forfeit, other: "alice");
        RunPending();
        Assert.Contains("result alice Loss -20", Database.Writes);
        Assert.Contains("result bob Win +20", Database.Writes);
        Assert.Contains("result 1 table 1 opening 1 game 1 \"alice\" \"bob\" winner 1 rated True", bob.DrainLines());

        // She hears of it when she comes back, until her screen has answered.
        var again = Connect("alice");
        Assert.Contains("result 1 table 1 opening 1 game 1 \"alice\" \"bob\" winner 1 rated True", again.DrainLines());
        again.Send(new ClientMessage.ResultHeard(1));
        again.Session.Close();
        Assert.DoesNotContain(Connect("alice").DrainLines(), line => line.StartsWith("result 1", StringComparison.Ordinal));
        Assert.Equal((1180, 1220), (Database.Accounts["alice"].Rating, Database.Accounts["bob"].Rating));
    }

    [Fact]
    public void ANoticeGoesToWhomItConcerns()
    {
        var alice = Connect("alice");
        var bob = Connect("bob");
        var carol = Connect("carol");
        alice.Send(new ClientMessage.NewTable(Rated, "come and play"));
        bob.Drain();
        carol.Drain();
        alice.Ask(1, TableCommandKind.Invite, other: "bob");
        Assert.Contains("table 1 notice Invited \"alice\" \"\"", bob.DrainLines());
        Assert.Empty(carol.DrainLines());
        alice.Drain();
        bob.Ask(1, TableCommandKind.Decline, reason: "busy");
        Assert.Contains("table 1 notice Declined \"bob\" \"busy\"", alice.DrainLines());

        // An invitation that can't reach anyone.
        alice.Ask(1, TableCommandKind.Invite, other: "nobody");
        Assert.Contains("table 1 refused Invite NotReached \"nobody\"", alice.DrainLines());
        Assert.False(alice.Session.IsClosed);

        // Nor can anyone be kept away whom no player can be.
        alice.Ask(1, TableCommandKind.Boot, other: "no such name!");
        Assert.Contains("table 1 refused Boot NotReached \"no such name!\"", alice.DrainLines());
        Assert.False(alice.Session.IsClosed);

        // Dave can be kept away before he has ever been here, and Carol isn't told that she is until she tries to come.
        alice.Ask(1, TableCommandKind.Boot, other: "dave");
        alice.Ask(1, TableCommandKind.Boot, other: "carol");
        Assert.Empty(carol.DrainLines());
        var dave = Connect("dave");
        dave.Ask(1, TableCommandKind.Come);
        Assert.Contains("table 1 refused Come Barred \"\"", dave.DrainLines());
        carol.Ask(1, TableCommandKind.Come);
        Assert.Contains("table 1 refused Come Barred \"\"", carol.DrainLines());
        Assert.Contains(carol.Number, carol.Table(1).State.Barred);

        // Bob is told, and is off the table.
        bob.Ask(1, TableCommandKind.Come);
        bob.Sit(1, 0);
        bob.Drain();
        alice.Ask(1, TableCommandKind.Boot, other: "bob");
        Assert.Contains("table 1 notice Booted \"alice\" \"\"", bob.DrainLines());
        Assert.Equal(TableRules.Nobody, alice.Table(1).State.Seat0.Sitter);
        Assert.DoesNotContain(bob.Number, bob.Table(1).State.There);
    }

    /// <summary>A player who isn't there can be barred, but not hundreds of times in a moment.</summary>
    [Fact]
    public void BootingWithoutEndIsAFlood()
    {
        var alice = Connect("alice");
        Connect("bob");
        alice.Send(new ClientMessage.NewTable(Rated, ""));

        for (var i = 0; i < 160; i++)
        {
            alice.Ask(1, TableCommandKind.Boot, other: "bob");
        }

        Assert.Contains(Database.Writes, entry => entry.StartsWith("ban alice", StringComparison.Ordinal) && entry.Contains("invite flood", StringComparison.Ordinal));
    }

    [Fact]
    public void OnlyTheShootersCueIsShown()
    {
        var (alice, bob, carol) = Play(Rated);
        var first = carol.Table(1).Cue;
        var turned = new CueView(alice.Table(1).State.Turn, 0, new Vec(0, 150 << 16), 60 << 16, new Vec(4, -8));

        foreach (var client in new[] { alice, bob, carol })
        {
            client.Drain();
        }

        bob.Send(new ClientMessage.Cue(1, turned));
        carol.Send(new ClientMessage.Cue(1, turned));
        alice.Send(new ClientMessage.Cue(1, turned with { Shot = turned.Shot + 1 }));
        Assert.Empty(carol.Drain());
        Assert.Equal(first, carol.Table(1).Cue);
        alice.Send(new ClientMessage.Cue(1, turned));
        Assert.Equal(turned, carol.Table(1).Cue);
        Assert.Equal(turned, bob.Table(1).Cue);
        Assert.Empty(alice.Drain());

        // Whoever comes now sees it too.
        var dave = Connect("dave");
        dave.Ask(1, TableCommandKind.Come);
        Assert.Equal(turned, dave.Table(1).Cue);
    }

    /// <summary>
    /// A changed client can send any numbers for its cue. Those that no player's controls make are shown to nobody: a ball that isn't
    /// there or isn't theirs, another length, a pull further than it goes, a mark off the spin ball.
    /// </summary>
    [Fact]
    public void ACueNoControlsMakeIsShownToNobody()
    {
        var (alice, bob, carol) = Play(Rated);
        var right = new CueView(alice.Table(1).State.Turn, 0, new Vec(0, 150 << 16), 60 << 16, new Vec(4, -8));
        bob.Drain();
        carol.Drain();
        CueView[] wrong =
        [
            right with { Ball = 100 }, right with { Ball = -100 }, right with { Ball = 3 },
            right with { Cue = default }, right with { Cue = new Vec(int.MaxValue, int.MaxValue) }, right with { Cue = new Vec(int.MinValue, 0) },
            right with { Pull = (120 << 16) + 1 }, right with { Pull = -1 }, right with { Pull = int.MinValue },
            right with { Mark = new Vec(20, 20) }, right with { Mark = new Vec(0, int.MinValue) },
        ];

        foreach (var view in wrong)
        {
            alice.Send(new ClientMessage.Cue(1, view));
            Assert.Empty(bob.Drain());
            Assert.Empty(carol.Drain());
        }

        alice.Send(new ClientMessage.Cue(1, right));
        Assert.Equal(right, carol.Table(1).Cue);
    }

    /// <summary>In training the next cue is laid on the ball the last one was on.</summary>
    [Fact]
    public void ACueOnNoBallThereIsHurtsNoPracticeTable()
    {
        var alice = Connect("alice");
        alice.Send(new ClientMessage.NewTable(new TableSettings(GameKind.EightBall, true, false, 0, false), ""));
        alice.Sit(1, 0);
        alice.Ask(1, TableCommandKind.Start);
        alice.Send(new ClientMessage.Cue(1, new CueView(Tables.StateOf(1).Turn, 100, new Vec(0, 150 << 16), 0, default)));
        alice.Ask(1, TableCommandKind.Rerack);
        Assert.False(alice.Session.IsClosed);
        Assert.Equal(PoolRules.CueBall, alice.Table(1).Cue.Ball);
    }

    /// <summary>
    /// Whatever players do, in whatever order, every screen knows just what the rules say it may, after every message: a room where
    /// four players ask for things at random, come and go, and lose their connections.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void EveryScreenKnowsWhatItMay(int seed)
    {
        var random = new Random(seed);
        Lobby.Drawn = random.Next;
        var clients = Names.ToDictionary(name => name, Connect);
        var strikes = 0;
        var results = 0L;

        for (var step = 0; step < 4_000; step++)
        {
            var name = Names[random.Next(Names.Length)];
            var client = clients[name];

            if (random.Next(150) == 0)
            {
                client.Session.Close();
                clients[name] = Connect(name);
            }
            else if (random.Next(200) == 0)
            {
                Clock.Advance(TimeSpan.FromMilliseconds(random.Next(100_000)));
            }
            else if (random.Next(4) == 0)
            {
                Tick(random.Next(1, 120));
            }
            else
            {
                Something(random, client);
            }

            foreach (var (viewer, screen) in clients)
            {
                Assert.False(screen.Session.IsClosed, $"step {step}: the server threw {viewer} out");
                Check(viewer, screen);
            }

            strikes += clients.Values.Count(screen => screen.Tables.Any(number => screen.Table(number).News == BallsNews.Struck));
            results = Tables.State.Results;
        }

        Assert.True(strikes > 100 && results > 10, $"{strikes} strikes seen, {results} games over");
    }

    private void Something(Random random, TestClient client)
    {
        if (Tables.Count < 2 && random.Next(3) == 0)
        {
            client.Send(new ClientMessage.NewTable(new TableSettings((GameKind)random.Next(2), false, random.Next(2) == 0, random.Next(2) * 10, true), ""));

            return;
        }

        var numbers = client.Tables.ToArray();

        if (numbers.Length == 0)
        {
            return;
        }

        var number = numbers[random.Next(numbers.Length)];
        var seen = client.Table(number).State;
        var seat = TableRules.SeatOf(seen, client.Number);

        if (random.Next(6) == 0)
        {
            // Anything at all.
            var kind = (TableCommandKind)random.Next((int)TableCommandKind.Boot + 1);

            if (kind != TableCommandKind.LeaveRoom)
            {
                client.Ask(number, kind, random.Next(-1, 4), Named[random.Next(Named.Length)], Straight(random.Next(130)), "because", random.Next(2) == 0);
            }
        }
        else if (!seen.There.Contains(client.Number))
        {
            client.Ask(number, TableCommandKind.Come);
        }
        else if (seat < 0)
        {
            client.Sit(number, random.Next(2));
        }
        else if (!TableRules.IsRunning(seen))
        {
            client.Start(number);
        }
        else if (seen.Game.Phase == RulesPhase.Confirming)
        {
            client.Ask(number, TableCommandKind.Confirm);
        }
        else if (seen.Game.Phase == RulesPhase.ChoosingGroup)
        {
            client.Ask(number, TableCommandKind.ChooseGroup, (int)BallGroup.Solids);
        }
        else if (seen.Game.Phase == RulesPhase.Aiming && seen.Game.Turn == seat)
        {
            var turned = random.NextDouble() * Math.Tau;
            var length = random.Next(12, 130) * 65536.0;
            var tip = new Vec((int)(Math.Cos(turned) * length), (int)(Math.Sin(turned) * length));
            var balls = client.Table(number).Balls.Balls;
            client.Ask(number, TableCommandKind.Strike, 0, aim: new Aim(tip, default, Table.IsInPlay(balls[0]) ? Aiming.Ahead(balls, 0, tip).Ball : -1, default));
        }
    }

    private void Check(string viewer, TestClient screen)
    {
        var room = Tables.State;
        Assert.Equal(room.Tables.Keys.Order(), screen.Tables.Order());

        foreach (var (number, table) in room.Tables)
        {
            var player = Tables.NumberOf(viewer);
            var expected = Screens.Seen(table, player);
            var seen = screen.Table(number);
            Assert.Equal(table.Settings, seen.Settings);
            Assert.Equal(table.Opening, seen.State.Opening);
            Assert.Equal(expected.There.Select(Tables.NameOf), seen.State.There.Select(screen.Name));
            Assert.Equal(expected.Privacy, seen.State.Privacy);
            Assert.Equal(Tables.NameOf(expected.Host), screen.Name(seen.State.Host));
            Assert.Equal(expected.Game, seen.State.Game);
            Assert.Equal((expected.GameNumber, expected.Turn), (seen.State.GameNumber, seen.State.Turn));
            Assert.Equal(Text(expected.Seat0, Tables.NameOf), Text(seen.State.Seat0, screen.Name));
            Assert.Equal(Text(expected.Seat1, Tables.NameOf), Text(seen.State.Seat1, screen.Name));
            Assert.Equal(expected.Invited.Contains(player), seen.State.Invited.Contains(screen.Number));
            Assert.Equal(expected.Barred.Contains(player), seen.State.Barred.Contains(screen.Number));
            Assert.Equal(expected.Invitations.GetValueOrDefault(player, []).Select(Tables.NameOf).Order(), seen.State.Invitations.GetValueOrDefault(screen.Number, []).Select(screen.Name).Order());

            // Whoever is there has the balls too, but while they roll: those the screen moves by itself.
            if (table.There.Contains(player) && TableRules.IsWaiting(table))
            {
                var balls = Tables[number]!.Balls;

                for (var ball = 0; ball < Table.Count; ball++)
                {
                    Assert.Equal(balls.Balls[ball].Pocket, seen.Balls.Balls[ball].Pocket);
                    Assert.True(!Table.IsInPlay(balls.Balls[ball]) || balls.Balls[ball].Place == seen.Balls.Balls[ball].Place);
                    Assert.Equal(balls.Racked[ball], seen.Balls.Racked[ball]);
                }

                Assert.Equal(Tables[number]!.Cue, seen.Cue.Shot == table.Turn ? seen.Cue : Tables[number]!.Cue);
            }
        }
    }

    private static string Text(Seat seat, Func<int, string> name) =>
        $"{name(seat.Sitter)}/{name(seat.Owner)} {seat.Pressed >= 0} {seat.Confirmed} {seat.Request} {seat.ToLeave} {seat.Refused}";
}
