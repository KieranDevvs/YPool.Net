using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using YPool.Client.Core.Accounts;
using YPool.Client.Core.Room;
using YPool.Client.Core.Text;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;
using YPool.Server.Rooms;

namespace YPool.Client.Core.Tests;

/// <summary>Room protocol paths the scenarios don't cover, message by message.</summary>
public class RoomClientTests
{
    private readonly List<byte[]> _sent = [];
    private readonly RoomClient _room;

    public RoomClientTests() => _room = new RoomClient("beginner_lounge", GameCredentials.For("me", "tok"), _sent.Add, new ClientOptions { ReportedAgent = "agent" });

    private void Server(ServerMessage message)
    {
        using (message)
        {
            _room.Receive(message.Span.ToArray());
        }
    }

    private static ServerMessage Room(ServerMessageId id) => ServerMessage.Create(id);

    private ClientMessage LastSent() => ClientMessage.Read(_sent[^1]);

    /// <summary>A room snapshot with the given others (avatar 0, no flags, rating 1200) and no tables.</summary>
    private static ServerMessage Snapshot(params string[] others)
    {
        var snapshot = Room(ServerMessageId.RoomSnapshot).Count(others.Length);

        foreach (var other in others)
        {
            snapshot.Text(other).Byte(0).Bool(false);
        }

        snapshot.Byte(0).Bool(false).Count(0).Text("Welcome to room Beginner Lounge").Int(1200);

        foreach (var other in others)
        {
            snapshot.Int(1200);
        }

        return snapshot.Int(1200).Count(0).Count(0).Count(0).Long(0);
    }

    private RoomClient LoggedIn(params string[] others)
    {
        Server(Room(ServerMessageId.RoomReady));
        Server(Room(ServerMessageId.LoggedIn).Text("me"));
        Server(Snapshot(others));
        _sent.Clear();

        return _room;
    }

    [Fact]
    public void LoginSendsCredentialsOnceTheRoomIsReady()
    {
        string? loggedIn = null;
        _room.LoggedIn += name => loggedIn = name;
        Server(Room(ServerMessageId.RoomReady));
        Assert.Equal(new ClientMessage.Login("id=me", "tok", "agent", "us"), ClientMessage.Read(Assert.Single(_sent)));
        Assert.Equal(RoomState.LoggingIn, _room.State);
        Server(Room(ServerMessageId.LoggedIn).Text("me"));
        Assert.Equal(("me", RoomState.InRoom), (loggedIn, _room.State));

        // Nothing else is sent on entering (the original's statuses went to a server that ignored them).
        var lines = new List<string>();
        _room.SystemMessage += lines.Add;
        Server(Snapshot());
        Assert.Single(_sent);
        Assert.Equal(["Welcome to room Beginner Lounge"], lines);
    }

    [Fact]
    public void RefusedLoginReportsTheServersAlert()
    {
        string? failed = null;
        var alerts = 0;
        _room.LoginFailed += message => failed = message;
        _room.Alert += _ => alerts++;
        Server(Room(ServerMessageId.RoomReady));
        Server(Room(ServerMessageId.Alert).Text("Invalid login"));
        _room.OnChannelClosed();
        Assert.Equal("Invalid login", failed);
        Assert.Equal(RoomState.Closed, _room.State);
        Assert.Equal(0, alerts); // as the original: the login failure, not an alert
    }

    [Fact]
    public void ARoomThatDoesntStartRightIsAProtocolError()
    {
        Assert.Throws<InvalidDataException>(() => Server(Room(ServerMessageId.Alert).Text("too soon")));
        var other = new RoomClient("beginner_lounge", GameCredentials.For("me", "tok"), _ => { });
        using var ready = Room(ServerMessageId.RoomReady);
        other.Receive(ready.Span.ToArray());
        using var chat = Room(ServerMessageId.Chat).Text("x").Text("y");
        Assert.Throws<InvalidDataException>(() => other.Receive(chat.Span.ToArray()));
    }

    [Fact]
    public void TheSnapshotIsAppliedAsTheMessagesItReplaces()
    {
        Server(Room(ServerMessageId.RoomReady));
        Server(Room(ServerMessageId.LoggedIn).Text("me"));
        var events = new List<string>();
        _room.PlayerEntered += player => events.Add($"enter {player.Name}");
        _room.PublicFlagsChanged += (player, old) => events.Add($"flags {player.Name} {player.PublicFlags} was {old}");
        _room.AvatarChanged += player => events.Add($"avatar {player.Name} {player.Avatar}");
        _room.TableAdded += table => events.Add($"table {table.Number} {string.Join(",", table.Properties.Keys)}");
        _room.PlayerJoinedTable += (player, table) => events.Add($"join {player.Name} {table.Number}");
        _room.SeatChanged += (table, seat, name) => events.Add($"seat {table.Number} {seat} {name}");
        _room.SystemMessage += line => events.Add($"system {line}");
        _room.RatingChanged += player => events.Add($"rating {player.Name} {player.Rating}");
        _room.FriendsChanged += (friends, _) => events.Add($"friends {string.Join(",", friends)}");
        _room.IgnoredAdded += name => events.Add($"ignored {name}");
        _room.PreferenceChanged += (key, value) => events.Add($"pref {key}={value}");
        _room.FlagsChanged += flags => events.Add($"account flags {flags}");

        Server(Room(ServerMessageId.RoomSnapshot)
            .Count(2).Text("amy").Byte(3).Bool(true).Int(9).Text("bob").Byte(200).Bool(false)
            .Byte(5).Bool(false)
            .Count(1).Byte(7).Count(2).Text("eightBallGame").Text("").Text("rd").Text("").Count(2).Text("amy").Text("bob").Count(1).Byte(1).Text("bob")
            .Text("Welcome\r\nsecond line").Int(1500)
            .Int(1600).Int(-32768).Int(1500)
            .Count(1).Text("amy").Count(1).Text("bob").Count(2).Text("pool_table_color").Text("Navy").Text("games_common_sound").Text("1")
            .Long(4));

        Assert.Equal(
        [
            "enter amy", "flags amy 9 was 0", "avatar amy 3",
            "enter bob", "avatar bob -56", // avatars are signed bytes, as the original read them
            "enter me", "avatar me 5",
            "table 7 rd,eightBallGame", "join amy 7", "join bob 7", "seat 7 1 bob",
            "system Welcome", "system second line",
            "rating me 1500", "rating amy 1600", "rating bob -32768", "rating me 1500",
            "friends amy", "ignored bob", "pref pool_table_color=Navy", "pref games_common_sound=1",
            "account flags 4",
        ], events);
        Assert.True(_room.Players["bob"].IsProvisional);
        Assert.Equal(["amy", "bob"], _room.Tables[7]!.Watchers.Select(player => player.Name));
    }

    [Fact]
    public void AnArrivalIsAnEntranceItsFlagsAvatarAndRating()
    {
        LoggedIn();
        var events = new List<string>();
        _room.PlayerEntered += player => events.Add($"enter {player.Name}");
        _room.PublicFlagsChanged += (player, _) => events.Add($"flags {player.PublicFlags}");
        _room.AvatarChanged += player => events.Add($"avatar {player.Avatar}");
        _room.RatingChanged += player => events.Add($"rating {player.Rating}");

        Server(Room(ServerMessageId.PlayerArrived).Text("zed").Byte(7).Bool(true).Int(3).Int(1650));
        Server(Room(ServerMessageId.PlayerArrived).Text("kim").Byte(1).Bool(false).Int(1200));

        Assert.Equal(["enter zed", "flags 3", "avatar 7", "rating 1650", "enter kim", "avatar 1", "rating 1200"], events);
    }

    [Fact]
    public void PlayersRatingsAvatarsAndFlags()
    {
        LoggedIn("bob");
        var changes = new List<string>();
        _room.PlayerChanged += player => changes.Add(player.Name);
        Server(Room(ServerMessageId.Rating).Text("bob").Int(1500));
        Server(Room(ServerMessageId.Avatar).Byte(7).Text("bob"));
        Server(Room(ServerMessageId.PublicFlags).Text("bob").Int(4));
        var bob = _room.Players["bob"];
        Assert.Equal((1500, 7, 4, 1), (bob.Rating, bob.Avatar, bob.PublicFlags, bob.AdminLevel));
        Assert.Equal(["bob", "bob", "bob"], changes);
        Server(Room(ServerMessageId.Rating).Text("bob").Int(Player.ProvisionalRating));
        Assert.True(bob.IsProvisional);

        Player? left = null;
        _room.PlayerLeft += player => left = player;
        Server(Room(ServerMessageId.PlayerLeft).Text("bob"));
        Assert.Same(bob, left);
        Assert.False(_room.Players.ContainsKey("bob"));
    }

    [Fact]
    public void ChatIgnoresIgnoredPlayers()
    {
        LoggedIn("bob", "eve");
        var heard = new List<string>();
        _room.Chat += (player, text) => heard.Add($"{player.Name}:{text}");

        Server(Room(ServerMessageId.Ignored).Count(1).Text("eve"));
        Server(Room(ServerMessageId.Chat).Text("bob").Text("hi"));
        Server(Room(ServerMessageId.Chat).Text("eve").Text("spam"));
        Assert.Equal(["bob:hi"], heard);

        Assert.False(_room.Ignore("me"));
        Assert.True(_room.Ignore("bob"));
        Assert.Equal(new ClientMessage.Ignore("bob"), LastSent());

        Server(Room(ServerMessageId.Chat).Text("bob").Text("ignored now"));
        Assert.Single(heard);
    }

    [Fact]
    public void PrivateMessagesRespectFriendsOnly()
    {
        LoggedIn("bob", "amy");
        var got = new List<string>();
        _room.PrivateMessage += (name, text) => got.Add(name);

        Server(Room(ServerMessageId.Friends).Count(1).Text("amy"));
        Server(Room(ServerMessageId.PrivateChat).Text("bob").Text("psst"));

        _room.SetInstantMessagesFromFriendsOnly(true);
        Server(Room(ServerMessageId.PrivateChat).Text("bob").Text("psst"));
        Server(Room(ServerMessageId.PrivateChat).Text("amy").Text("hello"));
        Assert.Equal(["bob", "amy"], got);
        Assert.Equal(new ClientMessage.FriendsOnly(true), LastSent());
    }

    [Fact]
    public void TablesSeatsAndWatchers()
    {
        LoggedIn("bob");
        var props = WirePropertyOrder.Create([KeyValuePair.Create("rd", ""), KeyValuePair.Create("eightBallGame", "")], 2);
        Server(ServerMessage.Create(ServerMessageId.TableOpened, 3).Properties(props));
        var table = _room.Tables[3]!;
        Assert.Equal((2, true, false, -1L), (table.SeatCount, table.IsRated, table.IsTraining, table.StartTimeMilliseconds));

        Server(Room(ServerMessageId.PlayerJoinedTable).Text("bob").Byte(3));
        Server(ServerMessage.Create(ServerMessageId.Seat, 3).Byte(1).Text("bob"));
        Assert.Same(_room.Players["bob"], table.Seats[1]);
        Assert.Contains(table, _room.Players["bob"].Tables);

        Server(ServerMessage.Create(ServerMessageId.Seat, 3).Byte(1).Text(""));
        Assert.Null(table.Seats[1]);

        // A seat out of range is ignored.
        Server(ServerMessage.Create(ServerMessageId.Seat, 3).Byte(9).Text("bob"));
        Assert.All(table.Seats, Assert.Null);

        Server(ServerMessage.Create(ServerMessageId.TablePrivacy, 3).Byte(2));
        Assert.Equal(2, table.Privacy);

        TableInfo? removed = null;
        _room.TableRemoved += removedTable => removed = removedTable;
        Server(ServerMessage.Create(ServerMessageId.TableClosed, 3));
        Assert.Same(table, removed);
        Assert.Null(_room.Tables[3]);
    }

    [Fact]
    public void JoiningATableCreatesItsClientQuietly()
    {
        LoggedIn();
        Server(ServerMessage.Create(ServerMessageId.TableOpened, 1).Properties(new Dictionary<string, string> { ["eightBallGame"] = "" }));

        PoolTableClient? joined = null;
        _room.JoinedTable += client => joined = client;
        Server(Room(ServerMessageId.PlayerJoinedTable).Text("me").Byte(1));
        Assert.NotNull(joined);
        Assert.Same(joined, _room.Tables[1]!.Client);
        Assert.Empty(_sent); // (the original sent a numeric self-test the servers ignored)

        PoolTableClient? left = null;
        _room.LeftTable += client => left = client;
        Server(Room(ServerMessageId.PlayerLeftTable).Text("me").Byte(1));
        Assert.Same(joined, left);
        Assert.True(joined!.IsClosed);
        Assert.Null(_room.Tables[1]!.Client);
    }

    [Fact]
    public void TableMessagesReachTheirTable()
    {
        LoggedIn("bob");
        Server(ServerMessage.Create(ServerMessageId.TableOpened, 4).Properties(new Dictionary<string, string> { ["eightBallGame"] = "" }));
        Server(Room(ServerMessageId.PlayerJoinedTable).Text("me").Byte(4));
        var table = _room.Tables[4]!.Client!;
        string? host = null;
        table.HostChanged += name => host = name;

        Server(ServerMessage.Create(ServerMessageId.Host, 4).Text("bob"));
        Server(ServerMessage.Create(ServerMessageId.Host, 9).Text("nobody")); // a table we aren't at: ignored

        Assert.Equal("bob", host);
        Assert.False(table.IsHost);
    }

    [Fact]
    public void BootedFromATableLeavesIt()
    {
        LoggedIn("host");
        Server(ServerMessage.Create(ServerMessageId.TableOpened, 5).Properties(new Dictionary<string, string>()));
        (int, string)? booted = null;
        _room.Booted += (tableNumber, host) => booted = (tableNumber, host);
        Server(ServerMessage.Create(ServerMessageId.Booted, 5).Text("host"));
        Assert.Equal((5, "host"), booted);
        Assert.Equal(new ClientMessage.LeaveTable(5), LastSent());
    }

    [Fact]
    public void InvitationsDeclinesPingsAndInformation()
    {
        LoggedIn("bob");
        Server(ServerMessage.Create(ServerMessageId.TableOpened, 2).Properties(new Dictionary<string, string>()));
        (int, string)? invite = null;
        _room.Invited += (table, player) => invite = (table.Number, player.Name);
        Server(ServerMessage.Create(ServerMessageId.Invited, 2).Text("bob"));
        Assert.Equal((2, "bob"), invite);
        Assert.True(_room.Tables[2]!.Invited);

        string? declined = null;
        _room.InvitationDeclined += (player, reason) => declined = $"{player.Name}:{reason}";
        Server(Room(ServerMessageId.InvitationDeclined).Text("bob").Text("busy")); // we never invited bob: ignored
        Assert.Null(declined);
        _room.Invite(2, "bob");
        Server(Room(ServerMessageId.InvitationDeclined).Text("bob").Text("busy"));
        Assert.Equal("bob:busy", declined);

        _sent.Clear();
        Server(Room(ServerMessageId.Pinged).Text("bob")); // pinged: answer automatically
        Assert.Equal(new ClientMessage.Pong("bob"), ClientMessage.Read(Assert.Single(_sent)));
        string? answered = null;
        _room.PingAnswered += player => answered = player.Name;
        Server(Room(ServerMessageId.PingAnswered).Text("bob"));
        Assert.Equal("bob", answered);

        (string, string, int)? info = null;
        _room.Information += (player, text, idle) => info = (player.Name, text, idle);
        Server(Room(ServerMessageId.Information).Text("bob").Text("Rating: 1200").Int(5000));
        Assert.Equal(("bob", "Rating: 1200", 5000), info);
    }

    [Fact]
    public void PreferencesAndFlags()
    {
        LoggedIn();
        Server(Room(ServerMessageId.Preference).Text("games_common_sound").Text("1"));
        Assert.True(_room.SoundEnabled);
        Server(Room(ServerMessageId.Flags).Long(4));
        Assert.Equal(4, _room.Flags);
        _room.SetPreference("pool_table_color", "Navy");
        Assert.Equal(new ClientMessage.SetPreference("pool_table_color", "Navy"), LastSent());
    }

    [Fact]
    public void UnknownOrMalformedMessagesAreProtocolErrors()
    {
        LoggedIn();
        Assert.Throws<InvalidDataException>(() => _room.Receive(new byte[] { 0 }));
        Assert.Throws<InvalidDataException>(() => _room.Receive(new byte[] { 39 }));
        Assert.Throws<EndOfStreamException>(() => _room.Receive(new byte[] { (byte)ServerMessageId.Chat }));
        Assert.Throws<FormatException>(() => _room.Receive(new byte[] { (byte)ServerMessageId.FriendsOnly, 7 }));
    }

    [Theory]
    [InlineData(true, false, false, true, null, null, "rd,eightBallGame")]
    [InlineData(true, false, false, false, 30, null, "ff,rd,timer,eightBallGame")]
    [InlineData(true, false, true, true, null, null, "training")]
    [InlineData(false, true, true, true, null, null, "nineBallGame,training")]
    [InlineData(true, true, false, true, 45, "fun game", "nineBallGame,rd,dc,timer")]
    [InlineData(false, false, false, true, null, null, "eightBallGame")]
    public void NewTablePropertiesGoOutInWirePropertyOrder(bool rated, bool nineBall, bool training, bool forceForfeit,
        int? timer, string? description, string javaOrder)
    {
        // Expected orders: recorded from the original client's hash table (initial capacity 7), filled as its table
        // dialog did.
        var options = new TableOptions
        {
            Rated = rated,
            NineBall = nineBall,
            Training = training,
            AllowForceForfeit = forceForfeit,
            TimerSeconds = timer,
            Description = description,
        };
        Assert.Equal(javaOrder, string.Join(",", options.ToProperties().Keys));
        LoggedIn();
        _room.CreateTable(options);
        var sent = Assert.IsType<ClientMessage.NewTable>(LastSent());
        Assert.Equal(javaOrder, string.Join(",", sent.Properties.Select(pair => pair.Key)));
    }

    [Fact]
    public void CommandsAreTheMessagesTheyName()
    {
        LoggedIn();

        _room.SendChat("hi");
        _room.JoinAndSit(4, 1);
        _room.PlayNow();
        _room.Watch("bob");
        _room.Boot(4, "bob");
        _room.DeclineInvitation("bob", "no");
        _room.SetDeclineAllInvitations(true);
        _room.ChangeAvatar(12);
        _room.Ban("bob", 5, "r");
        _room.Mute("bob", -1, "m");
        _room.ReportError("xé");
        _room.JoinTable(300); // only the low byte, as the original wrote it
        _room.Sit(4, -1);
        _room.Exit();

        Assert.Equal<ClientMessage>(
        [
            new ClientMessage.Chat("hi"),
            new ClientMessage.JoinTable(4), new ClientMessage.Sit(4, 1),
            new ClientMessage.PlayNow(),
            new ClientMessage.Watch("bob"),
            new ClientMessage.Boot(4, "bob"),
            new ClientMessage.DeclineInvitation("bob", "no"),
            new ClientMessage.DeclineAllInvitations(true),
            new ClientMessage.SetAvatar(12),
            new ClientMessage.Ban("bob", 5, "r"),
            new ClientMessage.Mute("bob", -1, "m"),
            new ClientMessage.ErrorReport("xé"),
            new ClientMessage.JoinTable(44),
            new ClientMessage.Sit(4, -1),
            new ClientMessage.Exit(),
        ], _sent.Select(bytes => ClientMessage.Read(bytes)));

        Assert.Equal(RoomState.Closed, _room.State);
        _room.SendChat("after closing");
        Assert.Equal(15, _sent.Count);
    }

    [Fact]
    public void StringsLoadForEveryLanguage()
    {
        Assert.Equal(50, ClientStrings.AvailableLanguages.Count);
        var us = ClientStrings.Load("us");
        Assert.Equal("Attempting to connect to the games server", us[TextId.AttemptingToConnect].TrimEnd());
        Assert.Equal("X", us[(TextId)0x1fff]);

        foreach (var lang in ClientStrings.AvailableLanguages)
        {
            Assert.True(ClientStrings.Load(lang).Count > 100, lang);
        }

        Assert.Equal(us.Count, ClientStrings.Load("nowhere").Count); // falls back to us
    }

    [Theory]
    [InlineData("OK\r\ncookie=id=amy\r\nycookie=ABC\r\n", true, "id=amy", "ABC", null)]
    [InlineData("OK\ncookie=id=amy\nycookie=ABC\nmessage=Account created\n", true, "id=amy", "ABC", "Account created")]
    [InlineData("ERROR\r\nmessage=Incorrect password\r\n", false, null, null, "Incorrect password")]
    [InlineData("ERROR\r\n", false, null, null, "Invalid login")]
    [InlineData("", false, null, null, "Request returned no data")]
    public void AccountRepliesParse(string body, bool ok, string? cookie, string? token, string? message)
    {
        var response = AccountClient.Parse(body);
        Assert.Equal((ok, cookie, token, message), (response.Success, response.Credentials?.Cookie, response.Credentials?.SessionToken, response.Message));
    }
}
