using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;
using YPool.Data;
using YPool.Server.Rooms;

namespace YPool.Server.Tests;

/// <summary>Server behaviour outside the reference capture: logins, bans, floods, permissions, ratings.</summary>
public class LobbyTests
{
    private readonly FakePersistence _database = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero));
    private readonly ManualScheduler _scheduler = new();
    private readonly Lobby _lobby;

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
        client.Send(new ClientMessage.Login(cookieOverride ?? $"id={name}", token, "agent", "us"));
        Assert.Equal([alert], client.Alerts());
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
        Assert.True(bad.Session.IsClosed);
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
        Assert.Equal(["A new connection has established with your login on the room"], first.Alerts());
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
        var alert = Assert.Single(client.Alerts());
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
        client.Session.Receive(new ClientMessage.Login("id=alice", "token", "agent", "us").ToArray());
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

    private (TestClient Alice, TestClient Bob, TestClient Carol) EightBallTable(bool rated = true)
    {
        var alice = Connect("alice");
        var bob = Connect("bob");
        var carol = Connect("carol");
        alice.Send(new ClientMessage.NewTable(rated ? [KeyValuePair.Create("rd", ""), KeyValuePair.Create("eightBallGame", "")] : [KeyValuePair.Create("eightBallGame", "")]));
        bob.Send(new ClientMessage.JoinTable(1));
        carol.Send(new ClientMessage.JoinTable(1));
        alice.Send(new ClientMessage.Sit(1, 0));
        bob.Send(new ClientMessage.Sit(1, 1));
        alice.Send(new ClientMessage.StartGame(1));
        bob.Send(new ClientMessage.StartGame(1));

        return (alice, bob, carol);
    }

    [Fact]
    public void RatedGameUpdatesRatingsAndRecordsTheGame()
    {
        var (alice, bob, _) = EightBallTable();
        var table = (PoolTable)_lobby.FindRoom("beginner_lounge")!.Tables[1];
        Assert.True(table.Pool!.Running);

        bob.Send(new ClientMessage.Resign(1, 1)); // bob resigns
        Assert.False(table.Pool.Running);

        Assert.Contains("result alice Win 1220", _database.Writes);
        Assert.Contains("result bob Loss 1180", _database.Writes);

        var game = Assert.Single(_database.Games);
        Assert.Equal(1, game.Flags);
        Assert.Equal(new byte[] { 0, 0, 0, 1, 0, 0, 0, 2 }, game.Result);
        _ = alice;
    }

    [Fact]
    public void UnratedGameRecordsNothing()
    {
        var (_, bob, _) = EightBallTable(rated: false);
        bob.Send(new ClientMessage.Resign(1, 1));
        Assert.DoesNotContain(_database.Writes, entry => entry.StartsWith("result", StringComparison.Ordinal));
        Assert.Empty(_database.Games);
    }

    [Fact]
    public void OnlyTheShooterCanMoveTheCueBallInHand()
    {
        var (alice, bob, carol) = EightBallTable();
        var table = (PoolTable)_lobby.FindRoom("beginner_lounge")!.Tables[1];
        var shooter = table.Pool!.Turn;
        var notShooter = shooter == 0 ? bob : alice;

        foreach (var client in new[] { alice, bob, carol })
        {
            client.Drain();
        }

        void Move(TestClient client) => client.Send(new ClientMessage.PlaceBall(1, 0, 100 << 16, 150 << 16));

        Move(carol);
        Move(notShooter);
        Assert.DoesNotContain(carol.Drain(), message => TestClient.IsTable(message, 1, ServerMessageId.BallPlaced));
        Move(shooter == 0 ? alice : bob);
        Assert.Contains(carol.Drain(), message => TestClient.IsTable(message, 1, ServerMessageId.BallPlaced));
    }

    [Fact]
    public void SittingOnANonexistentSeatIsIgnored()
    {
        var (_, _, carol) = EightBallTable();
        carol.Send(new ClientMessage.Sit(1, 2));
        Assert.False(carol.Session.IsClosed);
    }

    [Fact]
    public void LeavingTheLastSeatReleasesTheTable()
    {
        var (alice, bob, carol) = EightBallTable(rated: false);
        var room = _lobby.FindRoom("beginner_lounge")!;

        foreach (var client in new[] { alice, bob, carol })
        {
            client.Send(new ClientMessage.LeaveTable(1));
        }

        Assert.True(room.Tables[1].IsFree);
        Assert.Equal(0, _lobby.TickingCount);
    }

    [Fact]
    public void DisconnectingFreesSeatsAndTellsTheRoom()
    {
        var (alice, bob, _) = EightBallTable(rated: false);
        bob.Drain();
        alice.Session.Close();
        var seen = bob.Drain();
        Assert.Contains(seen, message => TestClient.IsTable(message, 1, ServerMessageId.Stood));
        Assert.Contains(seen, message => TestClient.Is(message, ServerMessageId.PlayerLeft));
        Assert.Contains(seen, message => TestClient.IsTable(message, 1, ServerMessageId.Host));
    }

    [Theory]
    [InlineData("ff,rd,timer,eightBallGame", "rd,ff,timer,eightBallGame")]
    [InlineData("rd,eightBallGame", "rd,eightBallGame")]
    [InlineData("rd,ff,nineBallGame,timer,pl,training", "training,timer,rd,pl,nineBallGame,ff")]
    [InlineData("training", "training")]
    [InlineData("a,b,c,d,e,f,g,h,i,j,k,l,m,n", "n,m,l,k,j,i,h,g,f,e,d,c,b,a")]
    [InlineData("rd,eightBallGame,ff,pl,timer,INIT_TIME_PER_MOVE,x1,x2", "eightBallGame,x2,rd,x1,pl,timer,INIT_TIME_PER_MOVE,ff")]
    public void TablePropertiesKeepWirePropertyOrder(string sent, string javaOrder)
    {
        // Expected orders were recorded from the original's hash table (created with capacity n, then each key put in).
        var keys = sent.Split(',');
        var table = WirePropertyOrder.Create(keys.Select(key => KeyValuePair.Create(key, "v")), keys.Length);
        Assert.Equal(javaOrder, string.Join(",", table.Keys));

        var alice = Connect("alice");
        alice.Drain();
        alice.Send(new ClientMessage.NewTable(keys.Select(key => KeyValuePair.Create(key, "")).ToList()));
        var reader = TestClient.TableReader(alice.Drain().First(message => TestClient.Is(message, ServerMessageId.TableOpened)));
        var count = reader.ReadCount(100);
        var written = new List<string>();

        for (var i = 0; i < count; i++)
        {
            written.Add(reader.ReadString());
            reader.ReadString();
        }

        Assert.Equal(javaOrder, string.Join(",", written));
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
