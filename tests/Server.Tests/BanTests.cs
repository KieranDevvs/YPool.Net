using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Messages;
using YPool.Data;
using YPool.Server.Rooms;

namespace YPool.Server.Tests;

/// <summary>Bans and mutes: which one stays when there are two, and whom an admin's reaches.</summary>
public class BanTests
{
    private readonly FakePersistence _database = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero));
    private readonly ManualScheduler _scheduler = new();
    private readonly Lobby _lobby;

    public BanTests()
    {
        _database.Add("alice");
        _database.Add("bob");
        _database.Add("carol", account => account.Flags = 4);
        _lobby = new Lobby(_scheduler, _database, _clock, new ServerOptions(), NullLogger<Lobby>.Instance);
        _lobby.LoadRooms(_database.RoomRows);
    }

    private TestClient Connect(string name, string room = "beginner_lounge")
    {
        var client = new TestClient(_lobby, _scheduler, room);
        client.Login(name);

        return client;
    }

    private BanSnapshot Lasting(BanType type) => new(type, _clock.GetUtcNow().UtcDateTime, -1, "for good");

    /// <summary>Whether what a player says in the room reaches somebody else there.</summary>
    private static bool IsHeard(TestClient speaker, TestClient other)
    {
        other.Drain();
        speaker.Send(new ClientMessage.Chat("hello"));

        return other.Drain().Any(message => TestClient.Is(message, ServerMessageId.Chat));
    }

    /// <summary>A flood bans for five minutes. It mustn't put an end to a mute that goes on for longer.</summary>
    [Fact]
    public void AFloodDoesNotEndAMuteForGood()
    {
        _database.Accounts["alice"].Ban = Lasting(BanType.Mute);
        var bob = Connect("bob");
        var alice = Connect("alice");

        for (var i = 0; i < 160; i++)
        {
            alice.Send(new ClientMessage.Ping("bob"));
        }

        Assert.Equal(RoomExit.Banned, alice.ShownOut()?.Why);

        // They are kept out for as long as they were told.
        _clock.Advance(TimeSpan.FromMinutes(4));
        Assert.Equal((RoomExit.Banned, "Your are banned from the game until Sun Oct 25 12:05:00 UTC 2026.\r\nReason: ping flood"), Connect("alice").ShownOut());

        _clock.Advance(TimeSpan.FromMinutes(1));
        var back = Connect("alice");
        Assert.False(back.Session.IsClosed);
        Assert.False(IsHeard(back, bob));
        Assert.Equal((BanType.Mute, -1L), (_database.Accounts["alice"].Ban!.Type, _database.Accounts["alice"].Ban!.Minutes));
    }

    [Fact]
    public void AnAdminsShortBanDoesNotEndAMuteForGoodEither()
    {
        _database.Accounts["alice"].Ban = Lasting(BanType.Mute);
        var bob = Connect("bob");
        var alice = Connect("alice");
        var carol = Connect("carol");
        carol.Send(new ClientMessage.Ban("alice", 2, "rude"));
        Assert.True(alice.Session.IsClosed);
        Assert.True(Connect("alice").Session.IsClosed);

        _clock.Advance(TimeSpan.FromMinutes(2));
        var back = Connect("alice");
        Assert.False(back.Session.IsClosed);
        Assert.False(IsHeard(back, bob));
    }

    /// <summary>An admin's word counts: a short ban in place of a long one, or a short mute in place of a long one, is how to end it.</summary>
    [Fact]
    public void AnAdminCanShortenABanOrAMute()
    {
        _database.Accounts["alice"].Ban = Lasting(BanType.Ban);
        _database.Accounts["bob"].Ban = Lasting(BanType.Mute);
        Assert.True(Connect("alice").Session.IsClosed);
        var bob = Connect("bob");
        var carol = Connect("carol");
        Assert.False(IsHeard(bob, carol));

        carol.Send(new ClientMessage.Ban("alice", 1, "enough"));
        carol.Send(new ClientMessage.Mute("bob", 1, "enough"));
        Assert.True(Connect("alice").Session.IsClosed);
        Assert.False(IsHeard(bob, carol));

        _clock.Advance(TimeSpan.FromMinutes(1));
        Assert.False(Connect("alice").Session.IsClosed);
        Assert.True(IsHeard(bob, carol));
    }

    /// <summary>An admin's ban or mute reaches a player at once, whichever room they are in.</summary>
    [Fact]
    public void AnAdminReachesAPlayerInAnyRoom()
    {
        var carol = Connect("carol");
        var alice = Connect("alice", "advanced_lounge");
        var bob = Connect("bob", "advanced_lounge");
        bob.Drain();

        carol.Send(new ClientMessage.Mute("bob", 5, "rude"));
        Assert.Contains(bob.Drain(), message => TestClient.Is(message, ServerMessageId.SystemMessage));
        Assert.False(IsHeard(bob, alice));

        carol.Send(new ClientMessage.Ban("bob", 5, "rude"));
        Assert.Equal((RoomExit.Banned, "You are banned from the room  for 5 minutes (rude)"), bob.ShownOut());
        Assert.True(Connect("bob", "advanced_lounge").Session.IsClosed);
    }

    /// <summary>Even one who is just signing in, and whose player was looked up a moment before the ban.</summary>
    [Theory]
    [InlineData(5)]
    [InlineData(-1)]
    public void AnAdminReachesAPlayerWhoIsSigningIn(int minutes)
    {
        var carol = Connect("carol");
        var answer = new TaskCompletionSource();
        _database.HoldUp = answer.Task;
        var bob = new TestClient(_lobby, _scheduler, "beginner_lounge");
        bob.Login("bob");
        _database.HoldUp = null;
        Assert.False(bob.Session.IsClosed);

        carol.Send(new ClientMessage.Ban("bob", minutes, "rude"));
        answer.SetResult();
        SpinWait.SpinUntil(
            () =>
            {
                _scheduler.RunPending();

                return bob.Session.IsClosed || bob.Session.State == 1;
            },
            10_000);
        Assert.Equal(RoomExit.Banned, bob.ShownOut()?.Why);
    }

    /// <summary>A ban that only the database knows of, as the server has been started again since: a short mute doesn't let them in early.</summary>
    [Fact]
    public void AMuteDoesNotLetABannedPlayerInEarly()
    {
        _database.Accounts["alice"].Ban = new BanSnapshot(BanType.Ban, _clock.GetUtcNow().UtcDateTime, 5, "ping flood");
        var carol = Connect("carol");
        _clock.Advance(TimeSpan.FromSeconds(30));
        carol.Send(new ClientMessage.Mute("alice", 5, "rude"));
        Assert.True(Connect("alice").Session.IsClosed);

        // One for good counts for more.
        carol.Send(new ClientMessage.Mute("alice", -1, "rude"));
        Assert.Equal(BanType.Mute, _database.Accounts["alice"].Ban!.Type);
    }

    [Fact]
    public void ABanForGoodCountsForMoreThanAMuteForGood()
    {
        _database.Accounts["alice"].Ban = Lasting(BanType.Mute);
        var carol = Connect("carol");
        carol.Send(new ClientMessage.Ban("alice", -1, "that's it"));
        Assert.Equal((RoomExit.Banned, "Your are banned from the game forever.\r\nReason: that's it"), Connect("alice").ShownOut());

        carol.Send(new ClientMessage.Mute("alice", -1, "rude"));
        Assert.True(Connect("alice").Session.IsClosed);
    }

    /// <summary>What they write reaches nobody, in whatever form.</summary>
    [Fact]
    public void AMutedPlayerHasNoOtherWayToTalk()
    {
        _database.Accounts["alice"].Ban = Lasting(BanType.Mute);
        var alice = Connect("alice");
        var bob = Connect("bob");
        alice.Send(new ClientMessage.NewTable(RoomRules.PlayNowSettings(), "you are all idiots"));
        bob.Send(new ClientMessage.NewTable(RoomRules.PlayNowSettings(), "come and play"));
        bob.Ask(2, TableCommandKind.Invite, other: "alice");
        alice.Ask(2, TableCommandKind.Decline, reason: "you idiot");
        alice.Send(new ClientMessage.TableChat(1, "idiots"));
        alice.Send(new ClientMessage.PrivateChat("bob", "idiot"));
        var heard = bob.DrainLines();
        Assert.DoesNotContain(heard, line => line.Contains("idiot", StringComparison.Ordinal));
        Assert.Contains("table 2 notice Declined \"alice\" \"\"", heard);
        Assert.Equal([1, 2], bob.Tables.Order());
    }
}
