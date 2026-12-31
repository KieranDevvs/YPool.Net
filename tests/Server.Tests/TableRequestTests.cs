using System;
using System.Linq;
using Xunit;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Messages;

namespace YPool.Server.Tests;

/// <summary>
/// What the server makes of what players ask of a table: also of what no ordinary client would send, as anyone can write one of their
/// own.
/// </summary>
public class TableRequestTests : TableTestBase
{
    /// <summary>What only somebody in a seat can ask, and what for.</summary>
    private static readonly (TableCommandKind Kind, int Choice)[] ForPlayers =
    [
        (TableCommandKind.Stand, 0),
        (TableCommandKind.Start, 0),
        (TableCommandKind.Confirm, 0),
        (TableCommandKind.Strike, 0),
        (TableCommandKind.PlaceBall, 0),
        (TableCommandKind.CallPocket, 2),
        (TableCommandKind.ChooseGroup, (int)BallGroup.Solids),
        (TableCommandKind.Rerack, 0),
        (TableCommandKind.Resign, 0),
        (TableCommandKind.AskToCancel, 0),
        (TableCommandKind.Agree, 1),
        (TableCommandKind.Refuse, 1),
        (TableCommandKind.CancelAlone, 0),
        (TableCommandKind.Forfeit, 0),
    ];

    /// <summary>It is refused, and nothing has changed or been said to the others.</summary>
    private void AssertRefused(Refusal why, TestClient client, TableCommandKind kind, int choice = 0, string other = "", Aim aim = default, params TestClient[] others)
    {
        foreach (var one in others)
        {
            one.Drain();
        }

        client.Drain();
        var before = Tables.StateOf(1);
        client.Ask(1, kind, choice, other, aim);
        Assert.Equal($"table 1 refused {kind} {why} \"{other}\"", client.DrainLines()[0]);
        Assert.Equal(WithoutTime(before), WithoutTime(Tables.StateOf(1)));
        Assert.All(others, one => Assert.Empty(one.Drain()));
    }

    /// <summary>The time goes by all the same, and with it how long somebody has been kept waiting.</summary>
    private static TableState WithoutTime(TableState table) =>
        table with { Now = 0, Seat0 = table.Seat0 with { Kept = 0 }, Seat1 = table.Seat1 with { Kept = 0 } };

    [Fact]
    public void AWatcherHasNoPartInTheGame()
    {
        var (alice, bob, carol) = Play(Rated);
        var dave = Connect("dave");
        var aim = AimAt(alice, 314, 110);

        foreach (var (kind, choice) in ForPlayers)
        {
            AssertRefused(Refusal.NotSeated, carol, kind, choice, "bob", aim, alice, bob);
            AssertRefused(Refusal.NotThere, dave, kind, choice, "alice", aim, alice, bob, carol);
        }

        AssertNoResult();
    }

    [Fact]
    public void WhoseShotItIsNotCanDoNothingForTheOther()
    {
        var (alice, bob, carol) = Play(Rated);
        var aim = AimAt(bob, 314, 110);

        foreach (var kind in new[] { TableCommandKind.Strike, TableCommandKind.PlaceBall, TableCommandKind.CallPocket, TableCommandKind.ChooseGroup, TableCommandKind.Rerack })
        {
            AssertRefused(Refusal.NotAllowed, bob, kind, kind == TableCommandKind.ChooseGroup ? (int)BallGroup.Solids : 0, "", aim, alice, carol);
        }

        // Nobody has asked to cancel, and Alice hasn't kept him waiting.
        AssertRefused(Refusal.NoRequest, bob, TableCommandKind.Agree, 0, "", default, alice, carol);
        AssertRefused(Refusal.NoRequest, bob, TableCommandKind.Agree, 1, "", default, alice, carol);
        AssertRefused(Refusal.NoRequest, bob, TableCommandKind.Refuse, 1, "", default, alice, carol);
        AssertRefused(Refusal.NotYet, bob, TableCommandKind.CancelAlone, 0, "alice", default, alice, carol);
        AssertRefused(Refusal.NotYet, bob, TableCommandKind.Forfeit, 0, "alice", default, alice, carol);
        AssertNoResult();
    }

    [Fact]
    public void TheShooterCanOnlyDoWhatTheGameAllows()
    {
        var (alice, bob, carol) = Play(Rated);
        var aim = AimAt(alice, 314, 110);

        foreach (var ball in new[] { -1, 1, 6, 15, 16, 99 })
        {
            AssertRefused(Refusal.NotAllowed, alice, TableCommandKind.Strike, ball, "", aim, bob, carol);
            AssertRefused(Refusal.NotAllowed, alice, TableCommandKind.PlaceBall, ball, "", aim, bob, carol);
        }

        foreach (var pocket in new[] { -1, 0, 5, 6, 99 })
        {
            AssertRefused(Refusal.NotAllowed, alice, TableCommandKind.CallPocket, pocket, "", default, bob, carol);
        }

        // When she may choose a group or call a pocket, it has to be one there is.
        var game = Tables.StateOf(1).Game;
        Tables.Arrange(1, game with { Phase = RulesPhase.ChoosingGroup, BallInHand = false });

        foreach (var group in new[] { -1, 0, 1, 2, (int)(BallGroup.Solids | BallGroup.Stripes) })
        {
            AssertRefused(Refusal.NotAllowed, alice, TableCommandKind.ChooseGroup, group, "", default, bob, carol);
        }

        AssertRefused(Refusal.NotAllowed, alice, TableCommandKind.Strike, 0, "", aim, bob, carol);
        Tables.Arrange(1, game with { Break = false, BallInHand = false, Group0 = BallGroup.Solids, OnTable = 1 | (1 << PoolRules.EightBall) });

        foreach (var pocket in new[] { -1, 6, 99 })
        {
            AssertRefused(Refusal.NotAllowed, alice, TableCommandKind.CallPocket, pocket, "", default, bob, carol);
        }

        alice.Ask(1, TableCommandKind.CallPocket, 5);
        Assert.Equal(5, carol.Table(1).State.Game.CalledPocket);
    }

    [Fact]
    public void OnlyTheHostRunsTheTable()
    {
        var (alice, bob, carol) = Meet(Rated);

        foreach (var client in new[] { bob, carol })
        {
            AssertRefused(Refusal.NotHost, client, TableCommandKind.SetPrivacy, 2, "", default, alice);
            AssertRefused(Refusal.NotHost, client, TableCommandKind.Invite, 0, "dave", default, alice);
            AssertRefused(Refusal.NotHost, client, TableCommandKind.Boot, 0, "alice", default, alice);
        }

        // A privacy that isn't one would upset every screen that heard of it.
        AssertRefused(Refusal.NotAllowed, alice, TableCommandKind.SetPrivacy, -1, "", default, bob, carol);
        AssertRefused(Refusal.NotAllowed, alice, TableCommandKind.SetPrivacy, 3, "", default, bob, carol);
    }

    [Fact]
    public void WithoutAGameThereIsNoMove()
    {
        var (alice, bob, carol) = Meet(Rated);
        var moves = new[] { TableCommandKind.Strike, TableCommandKind.PlaceBall, TableCommandKind.CallPocket, TableCommandKind.ChooseGroup, TableCommandKind.Resign, TableCommandKind.AskToCancel };
        Assert.All(moves, kind => AssertRefused(Refusal.NoGame, alice, kind, 0, "", Straight(60), bob, carol));

        // Nor before both have confirmed the start, or once it is over.
        alice.Start(1);
        bob.Start(1);
        Assert.Equal(RulesPhase.Confirming, Tables.StateOf(1).Game.Phase);
        Assert.All(moves, kind => AssertRefused(Refusal.NoGame, alice, kind, 0, "", Straight(60), bob, carol));
        alice.Ask(1, TableCommandKind.Confirm);
        bob.Ask(1, TableCommandKind.Confirm);
        bob.Ask(1, TableCommandKind.Resign);
        Assert.Equal(0, Tables.StateOf(1).Game.Winner);
        Assert.All(moves, kind => AssertRefused(Refusal.NoGame, alice, kind, 0, "", Straight(60), bob, carol));
    }

    /// <summary>A game that ends while the balls roll ends there: they stop, in the same places for everyone, and nobody judges the shot.</summary>
    [Theory]
    [InlineData("alice")]
    [InlineData("bob")]
    [InlineData(null)]
    public void AGameThatEndsDuringAShotStopsTheBalls(string? resigns)
    {
        var (alice, bob, carol) = Play(Rated);
        alice.Ask(1, TableCommandKind.Strike, 0, aim: AimAt(alice, 314, 110));
        Tick(60);
        Assert.Contains(Moving(), ball => ball != 0);

        if (resigns is null)
        {
            alice.Ask(1, TableCommandKind.AskToCancel);
            bob.Ask(1, TableCommandKind.Agree, bob.Table(1).State.Seat0.Request);
        }
        else
        {
            (resigns == "alice" ? alice : bob).Ask(1, TableCommandKind.Resign);
        }

        var game = Tables.StateOf(1).Game;
        Assert.Equal((RulesPhase.Over, resigns is null ? -1 : resigns == "alice" ? 1 : 0), (game.Phase, game.Winner));
        var balls = Tables[1]!.Balls;

        foreach (var client in new[] { alice, bob, carol })
        {
            Assert.Equal(BallsNews.Now, client.Table(1).News);
            Assert.All(Enumerable.Range(0, Table.Count), ball => Assert.Equal(balls.Balls[ball].Place, client.Table(1).Balls.Balls[ball].Place));
            client.Drain();
        }

        // Nothing more comes of the shot.
        Tick(3_000);
        Assert.Equal(game, Tables.StateOf(1).Game);
        Assert.All(Enumerable.Range(0, Table.Count), ball => Assert.Equal(balls.Balls[ball].Place, Tables[1]!.Balls.Balls[ball].Place));
        Assert.All(new[] { alice, bob, carol }, client => Assert.DoesNotContain(client.DrainLines(), line => line.StartsWith("table 1", StringComparison.Ordinal)));
    }

    /// <summary>The balls on the table that move.</summary>
    private int[] Moving()
    {
        var balls = Tables[1]!.Balls.Balls;

        return [.. Enumerable.Range(0, Table.Count).Where(ball => Table.IsInPlay(balls[ball]) && balls[ball].Motion.Velocity != default)];
    }

    [Fact]
    public void TheTimeToChooseAGroupRunsOutToo()
    {
        var (alice, bob, carol) = Play(Rated with { Timer = 5 });
        Tables.Arrange(1, Tables.StateOf(1).Game with { Phase = RulesPhase.ChoosingGroup, BallInHand = false });
        Wait(4_970);
        Assert.Equal(RulesPhase.ChoosingGroup, alice.Table(1).State.Game.Phase);
        Tick(2);

        foreach (var client in new[] { alice, bob, carol })
        {
            var game = client.Table(1).State.Game;
            Assert.Equal((RulesPhase.Aiming, 1, BallGroup.None), (game.Phase, game.Turn, game.Group0));
        }

        // Her choice was on its way.
        var seen = alice.Table(1).State;
        alice.Drain();
        alice.Send(new ClientMessage.Ask(1, TableCommandKind.ChooseGroup, seen.Opening, seen.GameNumber, seen.Turn - 1, "", (int)BallGroup.Solids, false));
        Assert.Contains("table 1 refused ChooseGroup TooLate \"\"", alice.DrainLines());
    }

    [Fact]
    public void ARequestToCancelIsAnsweredByItsNumberAndOnlyUntilTheNextShot()
    {
        var (alice, bob, _) = Play(Rated);
        alice.Ask(1, TableCommandKind.AskToCancel);
        var first = bob.Table(1).State.Seat0.Request;

        // Whoever comes in sees the open request too.
        var dave = Connect("dave");
        dave.Ask(1, TableCommandKind.Come);
        Assert.Equal(first, dave.Table(1).State.Seat0.Request);

        // It is refused, she is told, and can't ask again and again.
        AssertRefused(Refusal.AskedAlready, alice, TableCommandKind.AskToCancel, 0, "", default, bob);
        alice.Drain();
        bob.Ask(1, TableCommandKind.Refuse, first);
        Assert.Contains("table 1 notice WontCancel \"bob\" \"\"", alice.DrainLines());
        AssertRefused(Refusal.RefusedAlready, alice, TableCommandKind.AskToCancel, 0, "", default, bob);
        AssertRefused(Refusal.NoRequest, bob, TableCommandKind.Agree, first, "", default, alice);

        // After a shot she can. A yes that was for the first request says nothing about the second, and one shot later that is over too.
        alice.Ask(1, TableCommandKind.Strike, 0, aim: AimAt(alice, 314, 110));
        alice.Ask(1, TableCommandKind.AskToCancel);
        var second = bob.Table(1).State.Seat0.Request;
        Assert.NotEqual(first, second);
        AssertRefused(Refusal.NoRequest, bob, TableCommandKind.Agree, first, "", default, alice);
        Tick(3_000);
        Assert.Equal(0, bob.Table(1).State.Seat0.Request);
        AssertRefused(Refusal.NoRequest, bob, TableCommandKind.Agree, second, "", default, alice);
        Assert.True(TableRules.IsRunning(Tables.StateOf(1)));
    }

    /// <summary>Pressing start is for a game against the player who sits opposite then, and counts for three minutes.</summary>
    [Fact]
    public void AStartIsOnlyForWhoeverSatOppositeThen()
    {
        var (alice, bob, carol) = Meet(Rated);

        // Alice gets up, and Carol takes her place.
        alice.Start(1);
        Assert.True(bob.Table(1).State.Seat0.Pressed >= 0);
        alice.Ask(1, TableCommandKind.Stand);
        carol.Sit(1, 0);
        Assert.False(bob.Table(1).State.Seat0.Pressed >= 0);
        bob.Start(1);
        Assert.False(TableRules.IsRunning(Tables.StateOf(1)));

        // Bob's own start is no more, as he pressed it against Carol; and one against her that comes late isn't for Alice.
        carol.Ask(1, TableCommandKind.Stand);
        alice.Sit(1, 0);
        AssertRefused(Refusal.NobodyOpposite, bob, TableCommandKind.Start, 0, "carol", default, alice, carol);
        alice.Start(1);
        Assert.False(TableRules.IsRunning(Tables.StateOf(1)));
        bob.Start(1);
        Assert.True(TableRules.IsRunning(Tables.StateOf(1)));
    }

    [Fact]
    public void AStartCountsForThreeMinutes()
    {
        var (alice, bob, _) = Meet(Rated);
        bob.Start(1);
        Wait(TableRules.PressTime);
        alice.Start(1);
        Assert.False(TableRules.IsRunning(Tables.StateOf(1)));
        Wait(TableRules.PressTime - 15);
        bob.Start(1);
        Assert.True(TableRules.IsRunning(Tables.StateOf(1)));
    }

    /// <summary>The server draws who breaks, and from then on the two take turns, wherever they sit.</summary>
    [Fact]
    public void WhoBreaksIsDrawnAndThenTheyTakeTurns()
    {
        Lobby.Drawn = count => count - 1;
        var (alice, bob, _) = Meet(Rated);
        alice.Start(1);
        bob.Start(1);

        // The draw is made, and nobody can know it yet.
        Assert.Equal(1, Tables.StateOf(1).Game.Turn);
        Assert.Equal((RulesPhase.Confirming, 0), (bob.Table(1).State.Game.Phase, bob.Table(1).State.Game.Turn));
        alice.Ask(1, TableCommandKind.Confirm);
        Assert.Equal(0, bob.Table(1).State.Game.Turn);
        bob.Ask(1, TableCommandKind.Confirm);
        Assert.Equal(1, bob.Table(1).State.Game.Turn);
        bob.Ask(1, TableCommandKind.Strike, 0, aim: AimAt(bob, 314, 110));
        alice.Ask(1, TableCommandKind.Resign);

        Assert.Equal("alice", NextBreaker(alice, bob));
        alice.Ask(1, TableCommandKind.Strike, 0, aim: AimAt(alice, 314, 110));
        alice.Ask(1, TableCommandKind.Resign);

        // Now they change places.
        alice.Ask(1, TableCommandKind.Stand);
        bob.Ask(1, TableCommandKind.Stand);
        alice.Sit(1, 1);
        bob.Sit(1, 0);
        Assert.Equal("bob", NextBreaker(alice, bob));

        // A game cancelled before anyone struck starts again as it was.
        alice.Ask(1, TableCommandKind.AskToCancel);
        bob.Ask(1, TableCommandKind.Agree, bob.Table(1).State.Seat1.Request);
        Assert.Equal("bob", NextBreaker(alice, bob));
    }

    private string NextBreaker(TestClient alice, TestClient bob)
    {
        Wait(20_000);
        Start(alice, bob);
        var state = alice.Table(1).State;
        Assert.Equal(RulesPhase.Aiming, state.Game.Phase);

        return alice.Name(TableRules.SeatAt(state, state.Game.Turn).Sitter);
    }

    /// <summary>Nobody else can lose a rated game for a player who has left it.</summary>
    [Fact]
    public void ASeatInARatedGameIsKeptForItsPlayer()
    {
        var (alice, bob, carol) = Play(Rated);
        bob.Session.Close();
        Assert.Equal("bob", carol.Name(carol.Table(1).State.Seat1.Owner));
        AssertRefused(Refusal.SeatKept, carol, TableCommandKind.Sit, 1, "", default, alice);

        // Nor can Alice keep him out of it.
        alice.Ask(1, TableCommandKind.SetPrivacy, (int)TablePrivacy.Private);
        AssertRefused(Refusal.RatedGameRunning, alice, TableCommandKind.Boot, 0, "bob", default, carol);
        bob = Connect("bob");
        Assert.Equal("bob", bob.Name(bob.Table(1).State.Seat1.Owner));
        bob.Ask(1, TableCommandKind.Come);
        bob.Sit(1, 1);
        Assert.Equal("bob", carol.Name(carol.Table(1).State.Seat1.Sitter));
        Assert.True(TableRules.IsRunning(Tables.StateOf(1)));
        AssertNoResult();
    }

    [Fact]
    public void ARatedGameThatBothHaveLeftWaitsForThreeMinutes()
    {
        var (alice, bob, carol) = Play(Rated);
        alice.Session.Close();
        bob.Session.Close();
        carol.Session.Close();

        // Nobody is at the table, but it is there, and Alice may go on.
        Wait(TableRules.ComeBackTime - 60);
        alice = Connect("alice");
        alice.Ask(1, TableCommandKind.Come);
        alice.Sit(1, 0);
        Assert.Equal("alice", alice.Name(alice.Table(1).State.Host));
        Assert.True(TableRules.IsRunning(alice.Table(1).State));

        // This time nobody comes back.
        alice.Session.Close();
        carol = Connect("carol");
        carol.Ask(1, TableCommandKind.Come);
        AssertRefused(Refusal.SeatKept, carol, TableCommandKind.Sit, 0);
        Wait(TableRules.ComeBackTime);
        Assert.Equal((RulesPhase.Over, -1), (carol.Table(1).State.Game.Phase, carol.Table(1).State.Game.Winner));
        carol.Session.Close();
        Assert.Equal(0, Tables.Count);
        AssertNoResult();
    }

    private void AssertNoResult()
    {
        RunPending();
        Assert.DoesNotContain(Database.Writes, write => write.StartsWith("result", StringComparison.Ordinal));
    }

    /// <summary>The result is by name, wherever its players are by then; and watchers who come in between change nothing about it.</summary>
    [Fact]
    public void AWinnerWhoIsAwayWinsAllTheSame()
    {
        var (alice, bob, _) = Play(Rated);
        alice.Session.Close();
        var dave = Connect("dave");
        dave.Ask(1, TableCommandKind.Come);
        bob.Ask(1, TableCommandKind.Resign);
        RunPending();
        Assert.Contains("result alice Win +20", Database.Writes);
        Assert.Contains("result bob Loss -20", Database.Writes);
        Assert.Equal((1220, 1180), (Database.Accounts["alice"].Rating, Database.Accounts["bob"].Rating));
        Assert.Contains("result 1 table 1 opening 1 game 1 \"alice\" \"bob\" winner 0 rated True", Connect("alice").DrainLines());
    }

    [Fact]
    public void WhoeverWasInvitedMaySitDownAgain()
    {
        var (alice, bob, carol) = Meet(Rated);
        var dave = Connect("dave");
        bob.Ask(1, TableCommandKind.Stand);
        alice.Ask(1, TableCommandKind.SetPrivacy, (int)TablePrivacy.Private);
        dave.Drain();
        AssertRefused(Refusal.NotInvited, dave, TableCommandKind.Come);
        AssertRefused(Refusal.NotInvited, carol, TableCommandKind.Sit, 1);
        alice.Ask(1, TableCommandKind.Invite, other: "dave");
        dave.Ask(1, TableCommandKind.Accept);

        for (var time = 0; time < 3; time++)
        {
            dave.Sit(1, 1);
            Assert.Equal(1, TableRules.SeatOf(dave.Table(1).State, dave.Number));
            dave.Ask(1, TableCommandKind.Stand);
            dave.Ask(1, TableCommandKind.Leave);
            dave.Ask(1, TableCommandKind.Come);
            Wait(20_000);
        }

        // Bob sat here before it was private.
        bob.Sit(1, 1);
        Assert.Equal(1, TableRules.SeatOf(bob.Table(1).State, bob.Number));
    }

    /// <summary>Both the message window and the information window can ignore someone: once more changes nothing.</summary>
    [Fact]
    public void WhoeverIsIgnoredTwiceIsHeardAgainAfterOneChange()
    {
        var (alice, _, carol) = Meet(Rated);
        carol.Ask(1, TableCommandKind.Leave);
        carol.Send(new ClientMessage.Ignore("alice"));
        carol.Send(new ClientMessage.Ignore("alice"));
        alice.Ask(1, TableCommandKind.Invite, other: "carol");
        Assert.Empty(Tables.StateOf(1).Invitations);
        carol.Send(new ClientMessage.Unignore("alice"));
        alice.Ask(1, TableCommandKind.Invite, other: "carol");
        Assert.Single(Tables.StateOf(1).Invitations);
    }

    [Fact]
    public void WhoeverIsBootedHasNoSeatAndNoStartLeft()
    {
        var (alice, bob, carol) = Meet(Rated);
        bob.Start(1);
        alice.Ask(1, TableCommandKind.Boot, other: "bob");
        Assert.Equal((TableRules.Nobody, false), (carol.Table(1).State.Seat1.Sitter, carol.Table(1).State.Seat1.Pressed >= 0));
        AssertRefused(Refusal.NobodyOpposite, alice, TableCommandKind.Start, 0, "bob", default, carol);
        AssertRefused(Refusal.NotThere, bob, TableCommandKind.Sit, 1, "", default, alice, carol);
        AssertRefused(Refusal.Barred, bob, TableCommandKind.Come);
        Assert.False(TableRules.IsRunning(Tables.StateOf(1)));
    }

    /// <summary>Whoever comes into the room later knows as much of a table as those who were there.</summary>
    [Fact]
    public void NewcomersKnowWhoMayComeWhoIsReadyAndWhoWon()
    {
        var (alice, bob, _) = Meet(Rated);
        alice.Ask(1, TableCommandKind.SetPrivacy, (int)TablePrivacy.Protected);
        bob.Start(1);
        var dave = Connect("dave");
        Assert.Equal(TablePrivacy.Protected, dave.Table(1).State.Privacy);
        dave.Ask(1, TableCommandKind.Come);
        Assert.True(dave.Table(1).State.Seat1.Pressed >= 0);
        dave.Session.Close();
        alice.Start(1);
        alice.Ask(1, TableCommandKind.Confirm);
        bob.Ask(1, TableCommandKind.Confirm);
        alice.Ask(1, TableCommandKind.Resign);
        dave = Connect("dave");
        dave.Ask(1, TableCommandKind.Come);
        Assert.Equal((RulesPhase.Over, 1), (dave.Table(1).State.Game.Phase, dave.Table(1).State.Game.Winner));
    }
}
