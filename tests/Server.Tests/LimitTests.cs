using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;
using YPool.Server.Rooms;

namespace YPool.Server.Tests;

/// <summary>What one player can ask of the server, and how much of its memory they can take up.</summary>
public class LimitTests : TableTestBase
{
    private bool IsBanned(string name, string why) =>
        Database.Writes.Any(entry => entry.StartsWith($"ban {name} Ban", StringComparison.Ordinal) && entry.Contains(why, StringComparison.Ordinal));

    [Fact]
    public void AskingForInformationWithoutEndIsAFlood()
    {
        var alice = Connect("alice");
        Connect("bob");

        for (var i = 0; i < 59; i++)
        {
            alice.Send(new ClientMessage.Information("bob"));
        }

        Assert.False(alice.Session.IsClosed);
        Assert.Equal(59, alice.Drain().Count(message => TestClient.Is(message, ServerMessageId.Information)));
        alice.Send(new ClientMessage.Information("bob"));
        Assert.True(IsBanned("alice", "information flood"));
    }

    /// <summary>Everything that can be asked of a table has a limit, whether the rules allow it or not.</summary>
    [Theory]
    [InlineData(TableCommandKind.Come)]
    [InlineData(TableCommandKind.Accept)]
    [InlineData(TableCommandKind.Decline)]
    [InlineData(TableCommandKind.Leave)]
    [InlineData(TableCommandKind.Sit)]
    [InlineData(TableCommandKind.Stand)]
    [InlineData(TableCommandKind.Start)]
    [InlineData(TableCommandKind.Confirm)]
    [InlineData(TableCommandKind.Strike)]
    [InlineData(TableCommandKind.PlaceBall)]
    [InlineData(TableCommandKind.CallPocket)]
    [InlineData(TableCommandKind.ChooseGroup)]
    [InlineData(TableCommandKind.Rerack)]
    [InlineData(TableCommandKind.Resign)]
    [InlineData(TableCommandKind.AskToCancel)]
    [InlineData(TableCommandKind.Agree)]
    [InlineData(TableCommandKind.Refuse)]
    [InlineData(TableCommandKind.CancelAlone)]
    [InlineData(TableCommandKind.Forfeit)]
    [InlineData(TableCommandKind.SetPrivacy)]
    [InlineData(TableCommandKind.Invite)]
    [InlineData(TableCommandKind.Boot)]
    public void AskingATableWithoutEndIsAFlood(TableCommandKind kind)
    {
        var alice = Connect("alice");
        var bob = Connect("bob");
        alice.Send(new ClientMessage.NewTable(Rated with { Rated = false, Training = true }, ""));

        for (var i = 0; i < 150; i++)
        {
            bob.Ask(1, kind);
        }

        Assert.True(IsBanned("bob", "flood"));
    }

    [Fact]
    public void WhatHasNoLimitOfItsOwnHasOneToo()
    {
        var alice = Connect("alice");
        var bob = Connect("bob");

        for (var i = 0; i < 150; i++)
        {
            bob.Send(new ClientMessage.FriendsOnly(true));

            // The client says by itself which results it has: after a while away that may be many, in several rooms.
            alice.Send(new ClientMessage.ResultHeard(1));
        }

        Assert.True(IsBanned("bob", "request flood"));
        Assert.False(alice.Session.IsClosed);
    }

    /// <summary>The client answers every ping by itself: others mustn't be able to have somebody banned by sending many.</summary>
    [Fact]
    public void AnsweringOthersPingsIsNoFlood()
    {
        var alice = Connect("alice");
        var bob = Connect("bob");
        var carol = Connect("carol");

        for (var i = 0; i < 140; i++)
        {
            alice.Send(new ClientMessage.Ping("bob"));
            carol.Send(new ClientMessage.Ping("bob"));
        }

        foreach (var ping in bob.Drain().Where(message => TestClient.Is(message, ServerMessageId.Pinged)))
        {
            bob.Send(new ClientMessage.Pong(TestClient.Reader(ping).ReadString()));
        }

        Assert.False(bob.Session.IsClosed);
        Assert.InRange(alice.Drain().Count(message => TestClient.Is(message, ServerMessageId.PingAnswered)), 1, 140);
    }

    /// <summary>Nor does anybody get round a limit by coming in again, or from another room; but they aren't held to it for ever.</summary>
    [Fact]
    public void ComingBackDoesNotStartTheLimitsAfresh()
    {
        var bob = Connect("bob");

        for (var round = 0; round < 20; round++)
        {
            var alice = Connect("alice");

            for (var i = 0; i < 10; i++)
            {
                alice.Send(new ClientMessage.Chat("spam"));
            }

            alice.Session.Close();
        }

        Assert.Equal(59, bob.Drain().Count(message => TestClient.Is(message, ServerMessageId.Chat)));
        Assert.Contains(Database.Writes, entry => entry.StartsWith("ban alice Mute 5 chat flood", StringComparison.Ordinal));

        Clock.Advance(TimeSpan.FromMinutes(5));
        var again = Connect("alice");
        again.Send(new ClientMessage.Chat("sorry"));
        Assert.Single(bob.Drain(), message => TestClient.Is(message, ServerMessageId.Chat));
    }

    [Fact]
    public void MovingTheCueWithoutEndIsAFlood()
    {
        var (alice, _, _) = Play(Rated);

        for (var i = 0; i < 150; i++)
        {
            alice.Send(new ClientMessage.Cue(1, CueAt(alice, i)));
        }

        Assert.True(IsBanned("alice", "cue flood"));
    }

    /// <summary>However long a shot takes. The client sends one move a second; this is sixty.</summary>
    [Fact]
    public void MovingTheCueAllTheTimeIsNone()
    {
        var (alice, _, _) = Play(Rated);

        for (var i = 0; i < 2000; i++)
        {
            alice.Send(new ClientMessage.Cue(1, CueAt(alice, i)));
            Clock.Advance(TimeSpan.FromMilliseconds(16));
        }

        Assert.False(alice.Session.IsClosed);
        Assert.Equal(1999 % 60 * 65536, Tables[1]!.Cue.Pull);
    }

    private static CueView CueAt(TestClient client, int move) =>
        new(client.Table(1).State.Turn, 0, new Vec(0, 150 << 16), move % 60 * 65536, default);

    /// <summary>Asking for tables there can't be, or for players who aren't here, counts too.</summary>
    [Fact]
    public void AskingForWhatThereIsNotIsAFloodToo()
    {
        var alice = Connect("alice");
        var bob = Connect("bob");

        for (var i = 0; i < 60; i++)
        {
            alice.Send(new ClientMessage.Watch("nobody"));
            bob.Send(new ClientMessage.NewTable(Rated with { Timer = 7 }, ""));
        }

        Assert.True(IsBanned("alice", "join table flood"));
        Assert.True(IsBanned("bob", "join table flood"));
    }

    /// <summary>
    /// The log takes what a screen in trouble has to say, but not all day, nor whole books. It is no reason to ban anybody.
    /// </summary>
    [Fact]
    public void ErrorReportsDoNotFillTheLog()
    {
        var alice = Connect("alice");

        for (var i = 0; i < 500; i++)
        {
            alice.Send(new ClientMessage.ErrorReport(new string('x', 60_000)));
        }

        var written = Log.Entries.Where(entry => entry.StartsWith("Client error", StringComparison.Ordinal)).ToList();
        Assert.InRange(written.Count, 5, 10);
        Assert.All(written, entry => Assert.InRange(entry.Length, 1_000, 5_000));
        Assert.False(alice.Session.IsClosed);

        Clock.Advance(TimeSpan.FromMinutes(1));
        alice.Send(new ClientMessage.ErrorReport("something else"));
        Assert.Equal("Client error reported by alice:\nsomething else", Log.Entries[^1]);
    }

    /// <summary>A line in a text box can be 1,024 characters long. Nobody has to take in more than that.</summary>
    [Fact]
    public void WhatIsSaidIsNoLongerThanATextBoxHolds()
    {
        var alice = Connect("alice");
        var bob = Connect("bob");
        alice.Send(new ClientMessage.NewTable(Rated, ""));
        bob.Ask(1, TableCommandKind.Come);
        alice.Ask(1, TableCommandKind.Invite, other: "carol");
        var carol = Connect("carol");
        alice.Ask(1, TableCommandKind.Invite, other: "carol");
        var line = string.Concat(Enumerable.Range(0, 1024).Select(place => (char)('a' + place % 26)));

        foreach (var text in new[] { line, $"{line}and so on", $"{line}{new string('x', 60_000)}" })
        {
            alice.Drain();
            bob.Send(new ClientMessage.Chat(text));
            bob.Send(new ClientMessage.TableChat(1, text));
            bob.Send(new ClientMessage.PrivateChat("alice", text));
            carol.Ask(1, TableCommandKind.Decline, reason: text);
            alice.Ask(1, TableCommandKind.Invite, other: "carol");
            var heard = alice.Drain();
            Assert.Equal(line, Said(heard, ServerMessageId.Chat, TestClient.Reader));
            Assert.Equal(line, Said(heard, ServerMessageId.PrivateChat, TestClient.Reader));
            Assert.Equal(line, Said(heard, ServerMessageId.TableChat, TestClient.TableReader));
            Assert.Equal(line, Said(heard, ServerMessageId.Notice, message => new WireReader(message.AsMemory(3))));
        }

        // What takes two characters isn't cut in half.
        bob.Send(new ClientMessage.Chat($"{line[1..]}\U0001F3B1"));
        Assert.Equal(line[1..], Said(alice.Drain(), ServerMessageId.Chat, TestClient.Reader));
    }

    /// <summary>The second text of the message with that id: what somebody said, after who it was.</summary>
    private static string Said(List<byte[]> messages, ServerMessageId id, Func<byte[], WireReader> reader)
    {
        var said = reader(Assert.Single(messages, message => TestClient.Is(message, id)));
        said.ReadString();

        return said.ReadString();
    }

    /// <summary>The client sends its whole list each time it comes in, so a long one is no flood; but the server keeps only so many.</summary>
    [Fact]
    public void TheListOfIgnoredNamesHasALimit()
    {
        var alice = Connect("alice");

        for (var i = 0; i < 5000; i++)
        {
            alice.Send(new ClientMessage.Ignore($"player{i}"));
        }

        Assert.False(alice.Session.IsClosed);
        Assert.Equal(1000, alice.Session.IgnoredNames.Count);
        Assert.True(alice.Session.IsIgnored("player0"));

        // There is room again for another.
        alice.Send(new ClientMessage.Unignore("player0"));
        alice.Send(new ClientMessage.Ignore(new string('x', 60_000)));
        alice.Send(new ClientMessage.Ignore("bob"));
        Assert.Equal(1000, alice.Session.IgnoredNames.Count);
        Assert.True(alice.Session.IsIgnored("bob"));
    }

    /// <summary>
    /// A result waits for a player who isn't there to hear it, but not for ever, nor any number of them: one whose client never says
    /// that it has them, or who never comes back.
    /// </summary>
    [Fact]
    public void ResultsAreNotKeptForEver()
    {
        var (alice, bob, carol) = Meet(Rated with { Rated = false });

        for (var i = 0; i < 80; i++)
        {
            Start(alice, bob);
            alice.Ask(1, TableCommandKind.Resign);
            Wait(1000);
        }

        Assert.Equal(80, Tables.State.Results);
        Assert.Equal(Enumerable.Range(31, 50).Select(number => (long)number), Tables.State.News.Keys.Order());
        carol.Session.Close();
        bob.Session.Close();
        alice.Session.Close();

        // The newest are the ones that are kept.
        var again = Connect("alice");
        Assert.Equal(50, again.DrainLines().Count(line => line.StartsWith("result ", StringComparison.Ordinal)));
        again.Session.Close();

        for (var day = 0; day < 29; day++)
        {
            Wait(24 * 60 * 60 * 1000);
        }

        Assert.Equal(50, Tables.State.News.Count);
        Wait(24 * 60 * 60 * 1000);
        Wait(24 * 60 * 60 * 1000);
        Assert.Empty(Tables.State.News);
    }

    /// <summary>A host can keep away players who aren't here, by name; but not a whole telephone book of them.</summary>
    [Fact]
    public void AHostCanOnlyBarSoManyNames()
    {
        var alice = Connect("alice");
        var bob = Connect("bob");
        alice.Send(new ClientMessage.NewTable(Rated, ""));
        bob.Ask(1, TableCommandKind.Come);
        var opening = Tables.StateOf(1).Opening;

        for (var i = 0; i < 1200; i++)
        {
            Clock.Advance(TimeSpan.FromMilliseconds(40));

            // Naming them at a table that isn't there first makes no difference.
            alice.Send(new ClientMessage.Ask(2, TableCommandKind.Boot, 0, 0, 0, $"player{i}", 0, false));
            alice.Send(new ClientMessage.Ask(1, TableCommandKind.Boot, opening, 0, 0, $"player{i}", 0, false));
        }

        Assert.False(alice.Session.IsClosed);
        Assert.Equal(1000, Tables.StateOf(1).Barred.Count);

        // Once for each at the table that isn't there, and once for each that was too many.
        Assert.Equal(1200 + 200, alice.Link.Sent.Count(message => TestClient.Is(message, ServerMessageId.Refused)));

        // Whoever is here can always be booted.
        alice.Send(new ClientMessage.Ask(1, TableCommandKind.Boot, opening, 0, 0, "bob", 0, false));
        Assert.DoesNotContain(Tables.NumberOf("bob"), Tables.StateOf(1).There);
        Assert.Contains(Tables.NumberOf("bob"), Tables.StateOf(1).Barred);
    }

    /// <summary>The server forgets the names that nothing goes by any more, and only those: a game is on meanwhile.</summary>
    [Fact]
    public void NamesThatNobodyNeedsAreForgotten()
    {
        var (alice, bob, carol) = Play(Rated);
        var dave = Connect("dave");
        dave.Send(new ClientMessage.NewTable(Rated, ""));
        dave.Ask(2, TableCommandKind.Invite, other: "carol");
        var known = Tables.NamesKnown;

        // Dave goes on booting strangers, from one table after another.
        for (var number = 0; number < 4500; number++)
        {
            if (number % 900 == 899)
            {
                dave.Ask(2, TableCommandKind.Leave);
                dave.Send(new ClientMessage.NewTable(Rated, ""));
            }

            Clock.Advance(TimeSpan.FromMilliseconds(20));
            dave.Ask(2, TableCommandKind.Boot, other: $"stranger{number}");
        }

        Tick(1);
        Assert.False(dave.Session.IsClosed);
        Assert.InRange(Tables.NamesKnown, known + 1, 2500);
        dave.Session.Close();
        Tick(1);
        Assert.Equal("alice", Tables.NameOf(Tables.StateOf(1).Seat0.Sitter));

        // The game goes on as if nothing had happened, with the same two.
        alice.Ask(1, TableCommandKind.Resign);
        RunPending();
        Assert.Contains("result 1 table 1 opening 1 game 1 \"alice\" \"bob\" winner 1 rated True", carol.DrainLines());
        Assert.Contains("result alice Loss -20", Database.Writes);
        Assert.False(bob.Session.IsClosed);
    }

    /// <summary>Every place in a table's state that a player's number can stand in is looked at before a name is forgotten.</summary>
    [Fact]
    public void NoPlayerThatATableKnowsIsForgotten()
    {
        var number = 100;
        ImmutableHashSet<int> Some() => [++number, ++number];
        Seat Taken() => TableRules.Idle(++number) with { Owner = ++number };
        var table = TableRules.Open(1, Rated, ++number, 0) with
        {
            There = [++number],
            Invited = Some(),
            Barred = Some(),
            Told = Some(),
            Unaware = Some(),
            Invitations = ImmutableDictionary<int, ImmutableHashSet<int>>.Empty.Add(++number, Some()),
            Seat0 = Taken(),
            Seat1 = Taken(),
            Last0 = ++number,
            Last1 = ++number,
        };
        Assert.Equal(Enumerable.Range(101, number - 100), RoomTables.PlayersOf(table).Order());

        // If the state gets a part that isn't in this list, see whether players are in it: PlayersOf has to know.
        Assert.Equal(
            [
                "Opening", "Settings", "Now", "Privacy", "Host", "There", "Invited", "Barred", "Told", "Unaware", "Invitations", "Seat0", "Seat1", "Game",
                "GameNumber", "Turn", "Since", "Empty", "First", "Struck", "Last0", "Last1", "SameStart", "Requests",
            ],
            typeof(TableState).GetProperties().Select(property => property.Name));
    }
}
