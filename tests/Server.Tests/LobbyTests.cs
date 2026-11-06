using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;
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
    public void OpeningARoomSendsTheGamesBanner()
    {
        var client = Connect();
        var reader = new JavaDataReader(client.Drain().Single());
        Assert.Equal(("GAMES", "t", "i"), (reader.ReadString(), reader.ReadString(), reader.ReadString()));
    }

    [Theory]
    [InlineData("alice", "token", "nocookie", "Invalid cookie")]
    [InlineData("nobody", "token", null, "Login invalid or not exist")]
    [InlineData("alice", "wrong", null, "Invalid login")]
    public void BadLoginsAreRefused(string name, string token, string? cookieOverride, string alert)
    {
        var client = Connect();
        client.Drain();
        client.Send(writer =>
        {
            writer.WriteByte(0);
            writer.WriteString(cookieOverride ?? $"id={name}");
            writer.WriteString(token);
            writer.WriteString("agent");
            writer.WriteString("us");
        });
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
        Assert.Equal([0, 0, 5, (byte)'a', (byte)'l', (byte)'i', (byte)'c', (byte)'e'], messages[0]);
        string commands = new(messages.Skip(1).Select(x => x[0] == 20 ? '*' : (char)x[0]).ToArray());
        // enter, public flags, avatar, welcome, rating x2, friends, ignoreds, 11 preferences, flags
        Assert.Equal($"ewomtt14{new string('*', 11)}f", commands);
        Assert.Contains("occupancy beginner_lounge 1", _database.Writes);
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
        carol.Command('$', writer => writer.WriteString("alice"));

        foreach (var client in new[] { alice, bob, carol })
        {
            client.Drain();
        }

        alice.Command('C', writer => writer.WriteString("hi"));
        Assert.Single(alice.Drain(), message => TestClient.IsRoomMessage(message, 'c'));
        Assert.Single(bob.Drain(), message => TestClient.IsRoomMessage(message, 'c'));
        Assert.Empty(carol.Drain());
    }

    [Fact]
    public void ChatFloodMutesTheSender()
    {
        var alice = Connect("alice");
        var bob = Connect("bob");

        for (var i = 0; i < 61; i++)
        {
            alice.Command('C', writer => writer.WriteString("spam"));
        }

        Assert.Contains(_database.Writes, entry => entry.StartsWith("ban alice Mute 5 chat flood", StringComparison.Ordinal));
        Assert.Contains(alice.Drain(), message => TestClient.IsRoomMessage(message, 'm'));
        bob.Drain();
        alice.Command('C', writer => writer.WriteString("muted"));
        Assert.Empty(bob.Drain());
    }

    [Fact]
    public void OnlyAdminsCanBan()
    {
        _database.Accounts["carol"].Flags = 4;
        var alice = Connect("alice");
        var bob = Connect("bob");
        var carol = Connect("carol");
        alice.Command('_', writer =>
        {
            writer.WriteString("bob");
            writer.WriteInt(60);
            writer.WriteString("no reason");
        });
        Assert.False(bob.Session.IsClosed);
        carol.Command('_', writer =>
        {
            writer.WriteString("bob");
            writer.WriteInt(60);
            writer.WriteString("rude");
        });
        Assert.True(bob.Session.IsClosed);
        Assert.Contains("ban bob Ban 5 rude by carol", _database.Writes); // clamped to 5 minutes, as in the original
        carol.Command('_', writer =>
        {
            writer.WriteString("dave");
            writer.WriteInt(-1);
            writer.WriteString("offline");
        });
        Assert.Contains("ban dave Ban -1 offline by carol", _database.Writes);
    }

    [Fact]
    public void UnknownCommandsCloseTheSession()
    {
        var alice = Connect("alice");
        alice.Command('z');
        Assert.True(alice.Session.IsClosed);
    }

    [Fact]
    public void PreferencesAreStoredAndEchoed()
    {
        var alice = Connect("alice");
        alice.Drain();
        alice.Send(writer =>
        {
            writer.WriteByte(20);
            writer.WriteString("pool_table_color");
            writer.WriteString("Blue");
        });
        Assert.Contains("pref alice pool_table_color=Blue", _database.Writes);
        Assert.Single(alice.Drain(), message => message[0] == 20);
        alice.Send(writer =>
        {
            writer.WriteByte(20);
            writer.WriteString("games_common_hidestar");
            writer.WriteString("1");
        });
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
        alice.Command('I', writer => writer.WriteString("bob"));
        var reader = new JavaDataReader(alice.Drain().Single(message => message[0] == 'y').AsMemory(1));
        Assert.Equal("bob", reader.ReadString());
        Assert.Equal("Rating: 1200\r\n\r\nWins: 3\r\nLosses: 2\r\nAborted Games: 0\r\nTotal: 5\r\n\r\nStreak: 0", reader.ReadString());
    }

    private (TestClient Alice, TestClient Bob, TestClient Carol) EightBallTable(bool rated = true)
    {
        var alice = Connect("alice");
        var bob = Connect("bob");
        var carol = Connect("carol");
        alice.Command('N', writer =>
        {
            var props = rated ? new Dictionary<string, string> { ["rd"] = "", ["eightBallGame"] = "" }
                : new Dictionary<string, string> { ["eightBallGame"] = "" };
            writer.WriteShort(props.Count);

            foreach (var (key, value) in props)
            {
                writer.WriteString(key);
                writer.WriteString(value);
            }
        });
        bob.Command('J', writer => writer.WriteByte(1));
        carol.Command('J', writer => writer.WriteByte(1));
        alice.TableCommand(1, 'T', writer => writer.WriteByte(0));
        bob.TableCommand(1, 'T', writer => writer.WriteByte(1));
        alice.TableCommand(1, 'B');
        bob.TableCommand(1, 'B');

        return (alice, bob, carol);
    }

    [Fact]
    public void RatedGameUpdatesRatingsAndRecordsTheGame()
    {
        var (alice, bob, _) = EightBallTable();
        var table = (PoolTable)_lobby.FindRoom("beginner_lounge")!.Tables[1];
        Assert.True(table.Pool!.Running);

        bob.TableCommand(1, '{', writer => writer.WriteByte(1)); // bob resigns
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
        bob.TableCommand(1, '{', writer => writer.WriteByte(1));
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

        void Move(TestClient client) => client.TableCommand(1, unchecked((sbyte)0x9A), writer =>
        {
            writer.WriteInt(0);
            writer.WriteInt(100 << 16);
            writer.WriteInt(150 << 16);
        });

        Move(carol);
        Move(notShooter);
        Assert.DoesNotContain(carol.Drain(), message => TestClient.IsTableMessage(message, 1, 0x9A));
        Move(shooter == 0 ? alice : bob);
        Assert.Contains(carol.Drain(), message => TestClient.IsTableMessage(message, 1, 0x9A));
    }

    [Fact]
    public void SittingOnANonexistentSeatIsIgnored()
    {
        var (_, _, carol) = EightBallTable();
        carol.TableCommand(1, 'T', writer => writer.WriteByte(2));
        Assert.False(carol.Session.IsClosed);
    }

    [Fact]
    public void LeavingTheLastSeatReleasesTheTable()
    {
        var (alice, bob, carol) = EightBallTable(rated: false);
        var room = _lobby.FindRoom("beginner_lounge")!;

        foreach (var client in new[] { alice, bob, carol })
        {
            client.Command('L', writer => writer.WriteByte(1));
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
        Assert.Contains(seen, message => TestClient.IsTableMessage(message, 1, 'd'));  // stand
        Assert.Contains(seen, message => TestClient.IsRoomMessage(message, 'x'));      // exit
        Assert.Contains(seen, message => TestClient.IsTableMessage(message, 1, '5'));  // new host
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
        alice.Command('N', writer =>
        {
            writer.WriteShort(keys.Length);

            foreach (var key in keys)
            {
                writer.WriteString(key);
                writer.WriteString("");
            }
        });
        var reader = new JavaDataReader(alice.Drain().First(message => message[0] == 'n').AsMemory(2));
        int count = reader.ReadShort();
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
