using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol;
using YPool.Common.Protocol.Messages;
using YPool.Data;
using YPool.Server.Rooms;

namespace YPool.Server.Tests;

/// <summary>Server behaviour outside the reference capture: logins, bans, floods, permissions, ratings.</summary>
public class LobbyTests
{
    private readonly FakePersistence _database = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero));
    private readonly ManualScheduler _scheduler = new();
    private Lobby _lobby;

    public LobbyTests()
    {
        _database.Add("alice");
        _database.Add("bob");
        _database.Add("carol");
        _lobby = new Lobby(_scheduler, _database, _clock, new ServerOptions(), NullLogger<Lobby>.Instance);
        _lobby.LoadRooms(_database.RoomRows);
    }

    private TestClient Connect(string? login = null, string room = "beginner_lounge")
    {
        var client = new TestClient(_lobby, _scheduler, room);

        if (login is not null)
        {
            client.Login(login);
            Assert.Equal(1, client.Session.State);
        }

        return client;
    }

    [Fact]
    public void RoomIndexesFollowNameOrderLikeTheOriginalServer()
    {
        Assert.Equal(RoomSeed.Count, _lobby.Rooms.Count);
        Assert.Equal(33, _lobby.FindRoom("beginner_lounge")!.Index);
        Assert.Null(_lobby.FindRoom("corner_pocket"));
        Assert.Null(_lobby.OpenSession("corner_pocket", _ => new FakeLink()));
    }

    [Fact]
    public void OpeningARoomSaysItIsReady()
    {
        var client = Connect();
        Assert.Equal([(byte)ServerMessageId.RoomReady], client.Drain().Single());
    }

    [Theory]
    [InlineData("alice", "token", "nocookie", "Invalid cookie")]
    [InlineData("nobody", "token", null, "Login invalid or not exist")]
    [InlineData("alice", "wrong", null, "Invalid login")]
    public void BadLoginsAreRefused(string name, string token, string? cookieOverride, string alert)
    {
        var client = Connect();
        client.Drain();
        client.Send(new ClientMessage.Login(cookieOverride ?? $"id={name}", token, "agent", "us", 0, 0));
        Assert.Equal((RoomExit.SignInAgain, alert), client.ShownOut());
        Assert.True(client.Session.IsClosed);
        Assert.True(client.Link.Closed);
    }

    [Fact]
    public void ClientHashIsCheckedWhenConfigured()
    {
        var lobby = new Lobby(_scheduler, _database, _clock, new ServerOptions { RequiredClientHash = "ABC123" }, NullLogger<Lobby>.Instance);
        lobby.LoadRooms(_database.RoomRows);
        var bad = new TestClient(lobby, _scheduler);
        bad.Login("alice", agent: "Java|rph-client-hash=ffff");
        Assert.Equal(RoomExit.OtherVersion, bad.ShownOut()?.Why);
        Assert.True(bad.Session.IsClosed);
        // It never came in, so it hasn't taken anybody's place.
        Assert.Empty(_database.RoomLogins);
        var good = new TestClient(lobby, _scheduler);
        good.Login("bob", agent: "Java|rph-client-hash=abc123");
        Assert.Equal(1, good.Session.State);
        Assert.Equal("Java", good.Session.Agent);
    }

    [Fact]
    public void LoginReplyThenRoomStateInTheOriginalOrder()
    {
        var client = Connect();
        client.Drain();
        client.Login("alice");
        var messages = client.Drain();
        // The answer, then everything about the room in one message.
        Assert.Equal(2, messages.Count);
        Assert.True(TestClient.Is(messages[0], ServerMessageId.LoggedIn));
        Assert.True(TestClient.Is(messages[1], ServerMessageId.RoomSnapshot));
        var lines = new MessageText().Lines(messages).Select(line => line.Split(' ')[0]).ToList();
        // What the original sent as separate messages: enter, public flags, avatar, welcome, rating ×2, friends,
        // ignored, 11 preferences, flags.
        Assert.Equal(["logged-in", "enter", "public-flags", "avatar", "system", "rating", "rating", "friends", "ignored", .. Enumerable.Repeat("preference", 11), "flags"], lines);
        Assert.Contains("occupancy beginner_lounge 1", _database.Writes);
    }

    [Fact]
    public void EveryoneElseHearsOfAnArrivalInOneMessage()
    {
        _database.Accounts["bob"].MoreFlags = 3;
        _database.Accounts["bob"].Wins = 30;
        var alice = Connect("alice");
        alice.Drain();
        var bob = Connect("bob");
        var arrival = Assert.Single(alice.Drain());
        Assert.True(TestClient.Is(arrival, ServerMessageId.PlayerArrived));
        Assert.Equal(["enter \"bob\" \"bob\"", "public-flags \"bob\" 3", "avatar \"bob\" 1", "rating \"bob\" 1200"], new MessageText().Current(arrival));
        _ = bob;
    }

    [Fact]
    public void SecondLoginReplacesTheFirstInTheSameRoom()
    {
        var first = Connect("alice");
        var second = Connect();
        first.Drain();
        second.Drain();
        second.Login("alice");
        Assert.Equal((RoomExit.OtherScreen, "A new connection has established with your login on the room"), first.ShownOut());
        Assert.True(first.Session.IsClosed);
        Assert.Contains("Your previous connection has been closed", second.Alerts());
        Assert.Same(second.Session, _lobby.FindRoom("beginner_lounge")!.GetId("alice"));
    }

    [Fact]
    public void ProfilesAreSharedAcrossRoomsAndReleasedWhenTheLastSessionCloses()
    {
        var beginnerClient = Connect("alice", "beginner_lounge");
        var advancedClient = Connect("alice", "advanced_lounge");
        Assert.Same(beginnerClient.Session.Profile, advancedClient.Session.Profile);
        beginnerClient.Session.Close();
        Assert.True(_lobby.Profiles.ContainsKey("alice"));
        advancedClient.Session.Close();
        Assert.False(_lobby.Profiles.ContainsKey("alice"));
    }

    [Fact]
    public void BannedPlayersAreRefusedUntilTheBanExpires()
    {
        _database.Accounts["alice"].Ban = new BanSnapshot(BanType.Ban, _clock.GetUtcNow().UtcDateTime, 5, "cheating");
        var client = Connect();
        client.Drain();
        client.Login("alice");
        var (why, alert) = client.ShownOut()!.Value;
        Assert.Equal(RoomExit.Banned, why);
        Assert.StartsWith("Your are banned from the game until ", alert);
        Assert.EndsWith(".\r\nReason: cheating", alert);
        Assert.True(client.Session.IsClosed);

        _clock.Advance(TimeSpan.FromMinutes(6));
        var again = Connect("alice");
        Assert.False(again.Session.IsClosed);
        Assert.Contains("unban alice", _database.Writes);
    }

    [Fact]
    public void ChatGoesToEveryoneExceptThoseIgnoringTheSender()
    {
        var alice = Connect("alice");
        var bob = Connect("bob");
        var carol = Connect("carol");
        carol.Send(new ClientMessage.Ignore("alice"));

        foreach (var client in new[] { alice, bob, carol })
        {
            client.Drain();
        }

        alice.Send(new ClientMessage.Chat("hi"));
        Assert.Single(alice.Drain(), message => TestClient.Is(message, ServerMessageId.Chat));
        Assert.Single(bob.Drain(), message => TestClient.Is(message, ServerMessageId.Chat));
        Assert.Empty(carol.Drain());
    }

    [Fact]
    public void ChatFloodMutesTheSender()
    {
        var alice = Connect("alice");
        var bob = Connect("bob");

        for (var i = 0; i < 61; i++)
        {
            alice.Send(new ClientMessage.Chat("spam"));
        }

        Assert.Contains(_database.Writes, entry => entry.StartsWith("ban alice Mute 5 chat flood", StringComparison.Ordinal));
        Assert.Contains(alice.Drain(), message => TestClient.Is(message, ServerMessageId.SystemMessage));
        bob.Drain();
        alice.Send(new ClientMessage.Chat("muted"));
        Assert.Empty(bob.Drain());
    }

    /// <summary>The computer's clock is set back: messages from before then don't count as sent just now.</summary>
    /// <summary>A rated game that a player has left can end just as they come back in: they come back to the rating it gave them.</summary>
    [Fact]
    public void AGameThatEndsDuringASignInCountsInIt()
    {
        // Not a newcomer, whose rating isn't shown yet.
        _database.Accounts["alice"].Wins = 30;
        var answer = new TaskCompletionSource();
        _database.HoldUp = answer.Task;
        var alice = new TestClient(_lobby, _scheduler, "beginner_lounge");
        alice.Login("alice");
        _database.HoldUp = null;
        _lobby.RecordGame(new RatedGame(GameKind.EightBall, _clock.GetUtcNow(), "alice", "bob", 0), _ => { });
        _scheduler.RunPending();
        var rating = _database.Accounts["alice"].Rating;
        Assert.True(rating > PoolProfile.InitialRating);

        answer.SetResult();
        SpinWait.SpinUntil(
            () =>
            {
                _scheduler.RunPending();

                return _lobby.FindRoom("beginner_lounge")!.GetId("alice") is not null;
            },
            10_000);
        Assert.Equal(rating, alice.Session.Rating);
    }

    [Fact]
    public void SettingTheClockBackIsNoFlood()
    {
        var clock = new SettableClock();
        _lobby = new Lobby(_scheduler, _database, clock, new ServerOptions(), NullLogger<Lobby>.Instance);
        _lobby.LoadRooms(_database.RoomRows);
        var alice = Connect("alice");

        for (var i = 0; i < 100; i++)
        {
            alice.Send(new ClientMessage.Chat("hello"));
            clock.Pass(TimeSpan.FromSeconds(1));
        }

        clock.Set(TimeSpan.FromMinutes(-10));
        alice.Send(new ClientMessage.Chat("hello"));
        Assert.DoesNotContain(_database.Writes, entry => entry.StartsWith("ban", StringComparison.Ordinal));

        // Nor has anybody been idle for less than no time.
        var bob = Connect("bob");
        clock.Pass(TimeSpan.FromSeconds(5));
        clock.Set(TimeSpan.FromMinutes(-10));
        bob.Drain();
        bob.Send(new ClientMessage.Information("alice"));
        var reader = TestClient.Reader(Assert.Single(bob.Drain(), message => TestClient.Is(message, ServerMessageId.Information)));
        reader.ReadString();
        reader.ReadString();
        Assert.Equal(5_000, reader.ReadInt());
    }

    [Fact]
    public void OnlyAdminsCanBan()
    {
        _database.Accounts["carol"].Flags = 4;
        var alice = Connect("alice");
        var bob = Connect("bob");
        var carol = Connect("carol");
        alice.Send(new ClientMessage.Ban("bob", 60, "no reason"));
        Assert.False(bob.Session.IsClosed);
        carol.Send(new ClientMessage.Ban("bob", 60, "rude"));
        Assert.True(bob.Session.IsClosed);
        Assert.Contains("ban bob Ban 5 rude by carol", _database.Writes); // clamped to 5 minutes, as in the original
        carol.Send(new ClientMessage.Ban("dave", -1, "offline"));
        Assert.Contains("ban dave Ban -1 offline by carol", _database.Writes);
    }

    [Theory]
    [InlineData("7a")] // an unknown message
    [InlineData("")] // nothing at all
    [InlineData("02")] // a chat without its text
    [InlineData("020000")] // a chat with a byte too many
    [InlineData("1502")] // a boolean that is neither
    [InlineData("01000000" + "00")] // a second login
    public void MalformedOrUnexpectedMessagesCloseTheSession(string hex)
    {
        var alice = Connect("alice");
        var bob = Connect("bob");
        alice.SendBytes(Convert.FromHexString(hex));
        Assert.True(alice.Session.IsClosed);
        Assert.True(alice.Link.Closed);
        Assert.False(bob.Session.IsClosed);
    }

    [Fact]
    public void AnythingButALoginFirstClosesTheSession()
    {
        var client = Connect();
        client.Send(new ClientMessage.Chat("hello?"));
        Assert.True(client.Session.IsClosed);
    }

    [Fact]
    public void InputWhileTheLoginIsCheckedWaitsForIt()
    {
        var client = Connect();
        client.Session.Receive(new ClientMessage.Login("id=alice", "token", "agent", "us", 0, 0).ToArray());
        // The database answers on the next RunPending: chat and a malformed message arrive first.
        client.Session.Receive(new ClientMessage.Chat("early").ToArray());
        client.Session.Receive(new byte[] { 0x7a });
        Assert.False(client.Session.IsClosed);
        _scheduler.RunPending();
        // Logged in, then the chat went out, then the malformed message closed the session, in that order.
        var lines = client.DrainLines();
        Assert.Contains("chat \"alice\" \"early\"", lines);
        Assert.True(client.Session.IsClosed);
    }

    [Fact]
    public void PreferencesAreStoredAndEchoed()
    {
        var alice = Connect("alice");
        alice.Drain();
        alice.Send(new ClientMessage.SetPreference("pool_table_color", "Blue"));
        Assert.Contains("pref alice pool_table_color=Blue", _database.Writes);
        Assert.Single(alice.Drain(), message => TestClient.Is(message, ServerMessageId.Preference));
        alice.Send(new ClientMessage.SetPreference("games_common_hidestar", "1"));
        Assert.Contains("moreflags alice 1", _database.Writes);
    }

    /// <summary>A picture that there isn't would upset every screen that heard of it, also when it was let through long ago.</summary>
    [Fact]
    public void OnlyPicturesThereAreCanBeChosen()
    {
        _database.Accounts["bob"].Avatar = GameProtocol.Avatars;
        var alice = Connect("alice");
        Assert.Equal(0, Connect("bob").Session.Avatar);
        alice.Send(new ClientMessage.SetAvatar(GameProtocol.Avatars - 1));
        Assert.Equal(GameProtocol.Avatars - 1, alice.Session.Avatar);
        alice.Send(new ClientMessage.SetAvatar(GameProtocol.Avatars));
        Assert.True(alice.Session.IsClosed);
        Assert.Equal([$"avatar alice {GameProtocol.Avatars - 1}"], _database.Writes.Where(write => write.StartsWith("avatar", StringComparison.Ordinal)));
    }

    [Fact]
    public void InformationRepliesWithStats()
    {
        _database.Accounts["bob"].Wins = 3;
        _database.Accounts["bob"].Losses = 2;
        var alice = Connect("alice");
        Connect("bob");
        alice.Drain();
        alice.Send(new ClientMessage.Information("bob"));
        var reader = TestClient.Reader(alice.Drain().Single(message => TestClient.Is(message, ServerMessageId.Information)));
        Assert.Equal("bob", reader.ReadString());
        Assert.Equal("Rating: 1200\r\n\r\nWins: 3\r\nLosses: 2\r\nAborted Games: 0\r\nTotal: 5\r\n\r\nStreak: 0", reader.ReadString());
    }

    private Room Lounge => _lobby.FindRoom("beginner_lounge")!;

    private static TableSettings Rated => new(GameKind.EightBall, false, true, 0, true);

    /// <summary>Alice and Bob play at table 1, and Carol watches: a game of 8-ball has started, and both tables have confirmed it.</summary>
    private (TestClient Alice, TestClient Bob, TestClient Carol) EightBallTable(bool rated = true)
    {
        var alice = Connect("alice");
        var bob = Connect("bob");
        var carol = Connect("carol");
        alice.Send(new ClientMessage.NewTable(Rated with { Rated = rated }, ""));
        bob.Ask(1, TableCommandKind.Come);
        carol.Ask(1, TableCommandKind.Come);
        alice.Sit(1, 0);
        bob.Sit(1, 1);
        alice.Start(1);

        if (rated)
        {
            bob.Start(1);
        }

        alice.Ask(1, TableCommandKind.Confirm);
        bob.Ask(1, TableCommandKind.Confirm);
        Assert.Equal(RulesPhase.Aiming, Lounge.Tables.StateOf(1).Game.Phase);

        return (alice, bob, carol);
    }

    [Fact]
    public void RatedGameUpdatesRatingsAndRecordsTheGame()
    {
        var (alice, bob, _) = EightBallTable();
        _clock.Advance(TimeSpan.FromMinutes(1));
        bob.Ask(1, TableCommandKind.Resign);
        Assert.False(TableRules.IsRunning(Lounge.Tables.StateOf(1)));

        Assert.Contains("result alice Win +20", _database.Writes);
        Assert.Contains("result bob Loss -20", _database.Writes);
        Assert.Equal((1220, 1180), (_database.Accounts["alice"].Rating, _database.Accounts["bob"].Rating));

        var game = Assert.Single(_database.Games);
        Assert.Equal(1, game.Flags);
        Assert.Equal(new byte[] { 0, 0, 0, 1, 0, 0, 0, 2 }, game.Result);
        Assert.Equal(new DateTime(2026, 10, 25, 12, 0, 0, DateTimeKind.Utc), game.PlayedAt);
        Assert.Contains("table 1 log \"alice has old rating 1200 and now have the new rating 1220 (+20)\"", alice.DrainLines());
    }

    [Fact]
    public void UnratedGameRecordsNothing()
    {
        var (_, bob, _) = EightBallTable(rated: false);
        bob.Ask(1, TableCommandKind.Resign);
        Assert.False(TableRules.IsRunning(Lounge.Tables.StateOf(1)));
        Assert.DoesNotContain(_database.Writes, entry => entry.StartsWith("result", StringComparison.Ordinal));
        Assert.Empty(_database.Games);
    }

    [Fact]
    public void SittingOnANonexistentSeatIsRefused()
    {
        var (_, _, carol) = EightBallTable();
        carol.Drain();
        carol.Sit(1, 2);
        Assert.False(carol.Session.IsClosed);
        Assert.Contains("table 1 refused Sit NoSuchSeat \"\"", carol.DrainLines());
    }

    [Fact]
    public void LeavingTheLastSeatReleasesTheTable()
    {
        var (alice, bob, carol) = EightBallTable(rated: false);

        foreach (var client in new[] { alice, bob, carol })
        {
            client.Ask(1, TableCommandKind.Leave);
        }

        Assert.Equal(0, Lounge.Tables.Count);
        Assert.Null(Lounge.Tables[1]);
        Assert.Empty(alice.Tables);
    }

    [Fact]
    public void DisconnectingFreesSeatsAndTellsTheRoom()
    {
        var (alice, bob, _) = EightBallTable(rated: false);
        bob.Drain();
        alice.Session.Close();
        var lines = bob.DrainLines();
        Assert.StartsWith("table 1 Public host bob there [bob,carol] seats [/alice", lines[0]);
        Assert.Equal("left \"alice\"", lines[^1]);
    }

    [Fact]
    public void ATableThatIsntOfferedIsRefused()
    {
        var alice = Connect("alice");
        alice.Drain();
        alice.Send(new ClientMessage.NewTable(Rated with { Timer = 100 }, ""));
        alice.Send(new ClientMessage.NewTable(Rated with { Training = true }, ""));
        alice.Send(new ClientMessage.NewTable(Rated, new string('x', 256)));
        Assert.Equal(Enumerable.Repeat("There are no tables like that here", 3), alice.Alerts());
        Assert.Equal(0, Lounge.Tables.Count);
        Assert.False(alice.Session.IsClosed);
    }

    [Theory]
    [InlineData(new[] { 1200, 1200 }, new[] { 1, 2 }, new[] { 1220, 1180 })]
    [InlineData(new[] { 1500, 1200 }, new[] { 1, 2 }, new[] { 1514, 1186 })]
    [InlineData(new[] { 1200, 1500 }, new[] { 1, 2 }, new[] { 1225, 1475 })]
    [InlineData(new[] { 1800, 900 }, new[] { 2, 1 }, new[] { 1768, 932 })]
    [InlineData(new[] { 1200, 1200 }, new[] { 0, 0 }, new[] { 1205, 1205 })]
    [InlineData(new[] { 1400, 1000 }, new[] { 3, 3 }, new[] { 1397, 1003 })]
    [InlineData(new[] { -32768, 1200 }, new[] { 1, 2 }, new[] { -32729, 1161 })]
    [InlineData(new[] { 1200, -32768 }, new[] { 1, 2 }, new[] { 1200, -32768 })]
    [InlineData(new[] { 2500, 100 }, new[] { 1, 2 }, new[] { 2503, 97 })]
    [InlineData(new[] { 1600 }, new[] { 1 }, new[] { 1620 })]
    public void RatingsMatchBaseline(int[] old, int[] result, int[] expected) => Assert.Equal(expected, Ratings.Compute(old, result));
}
