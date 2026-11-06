using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using YPool.Client.Core.Accounts;
using YPool.Client.Core.Room;
using YPool.Client.Core.Text;
using YPool.Common.Protocol.Wire;
using ServerMessage = YPool.Server.Rooms.Message;

namespace YPool.Client.Core.Tests;

/// <summary>Room protocol paths the recordings don't cover, message by message.</summary>
public class RoomClientTests
{
    private readonly List<byte[]> _sent = [];
    private readonly RoomClient _room;

    public RoomClientTests()
    {
        _room = new RoomClient("beginner_lounge", GameCredentials.For("me", "tok"), _sent.Add,
            new ClientOptions { ReportedAgent = "agent", ScreenSizeStatus = "1024x768" });
    }

    private void Server(ServerMessage message) => _room.Receive(message.ToArray());

    private static ServerMessage Room(int command) => ServerMessage.Room(command);

    private static JavaDataReader Read(byte[] message) => new(message);

    private RoomClient LoggedIn(params string[] others)
    {
        Server(ServerMessage.Raw().Text("GAMES").Text("t").Text("i"));
        Server(ServerMessage.Raw().Byte(0).Text("me"));
        Server(Room('e').Text("me").Text("me"));

        foreach (var other in others)
        {
            Server(Room('e').Text(other).Text(other));
        }

        Server(Room('m').Text("Welcome to room Beginner Lounge"));
        _sent.Clear();

        return _room;
    }

    [Fact]
    public void LoginSendsCredentialsAfterTheBanner()
    {
        string? loggedIn = null;
        _room.LoggedIn += name => loggedIn = name;
        Server(ServerMessage.Raw().Text("GAMES").Text("t").Text("i"));
        var reader = Read(Assert.Single(_sent));
        Assert.Equal((0, "id=me", "tok", "agent", "us"), ((int)reader.ReadByte(), reader.ReadString(), reader.ReadString(), reader.ReadString(), reader.ReadString()));
        Assert.Equal(RoomState.LoggingIn, _room.State);
        Server(ServerMessage.Raw().Byte(0).Text("me"));
        Assert.Equal(("me", RoomState.InRoom), (loggedIn, _room.State));

        // The first system message triggers the screen-size status, once.
        Server(Room('e').Text("me").Text("me"));
        Server(Room('m').Text("Welcome\nsecond line"));
        Server(Room('m').Text("again"));
        var statuses = _sent.Skip(1).Where(message => message[0] == '~').Select(message => Read(message.AsSpan(1).ToArray()).ReadString()).ToList();
        Assert.Equal(["RESOLUTION 1024x768"], statuses);
    }

    [Fact]
    public void RefusedLoginReportsTheServersAlert()
    {
        string? failed = null;
        _room.LoginFailed += message => failed = message;
        Server(ServerMessage.Raw().Text("GAMES").Text("t").Text("i"));
        Server(Room('a').Text("Invalid login"));
        _room.OnChannelClosed();
        Assert.Equal("Invalid login", failed);
        Assert.Equal(RoomState.Closed, _room.State);
    }

    [Fact]
    public void BadBannerIsAProtocolError() =>
        Assert.Throws<InvalidDataException>(() => Server(ServerMessage.Raw().Text("NOPE").Text("").Text("")));

    [Fact]
    public void PlayersRatingsAvatarsAndFlags()
    {
        LoggedIn("bob");
        var changes = new List<string>();
        _room.PlayerChanged += player => changes.Add(player.Name);
        Server(Room('t').Text("bob").Short(1500));
        Server(Room('o').Byte(7).Text("bob"));
        Server(Room('w').Text("bob").Int(4));
        var bob = _room.Players["bob"];
        Assert.Equal((1500, 7, 4, 1), (bob.Rating, bob.Avatar, bob.PublicFlags, bob.AdminLevel));
        Assert.Equal(["bob", "bob", "bob"], changes);
        // A rating short of -1 means a full int follows (ladder ratings).
        Server(Room('t').Text("bob").Short(-1).Int(70000));
        Assert.Equal(70000, bob.Rating);
        Server(Room('t').Text("bob").Short(Player.ProvisionalRating));
        Assert.True(bob.IsProvisional);

        Player? left = null;
        _room.PlayerLeft += player => left = player;
        Server(Room('x').Text("bob"));
        Assert.Same(bob, left);
        Assert.False(_room.Players.ContainsKey("bob"));
    }

    [Fact]
    public void ChatIgnoresIgnoredPlayers()
    {
        LoggedIn("bob", "eve");
        var heard = new List<string>();
        _room.Chat += (player, text) => heard.Add($"{player.Name}:{text}");

        Server(Room('4').Short(1).Text("eve"));
        Server(Room('c').Text("bob").Text("hi"));
        Server(Room('c').Text("eve").Text("spam"));
        Assert.Equal(["bob:hi"], heard);

        Assert.False(_room.Ignore("me"));
        Assert.True(_room.Ignore("bob"));
        Assert.Equal("$", ((char)_sent[^1][0]).ToString());

        Server(Room('c').Text("bob").Text("ignored now"));
        Assert.Single(heard);
    }

    [Fact]
    public void PrivateMessagesRespectFriendsOnly()
    {
        LoggedIn("bob", "amy");
        var got = new List<string>();
        _room.PrivateMessage += (name, text) => got.Add(name);

        Server(Room('1').Short(1).Text("amy"));
        Server(Room('3').Text("bob").Text("psst"));

        _room.SetInstantMessagesFromFriendsOnly(true);
        Server(Room('3').Text("bob").Text("psst"));
        Server(Room('3').Text("amy").Text("hello"));
        Assert.Equal(["bob", "amy"], got);
        Assert.Equal(new byte[] { (byte)'^', 1 }, _sent[^1]);
    }

    [Fact]
    public void TablesSeatsAndWatchers()
    {
        LoggedIn("bob");
        var props = WirePropertyOrder.Create([KeyValuePair.Create("rd", ""), KeyValuePair.Create("eightBallGame", "")], 2);
        Server(Room('n').Byte(3).Hashtable(props).Bool(false));
        var table = _room.Tables[3]!;
        Assert.Equal((2, true, false, -1L), (table.SeatCount, table.IsRated, table.IsTraining, table.StartTimeMilliseconds));

        Server(Room('j').Text("bob").Byte(3));
        Server(Room('s').Byte(3).Byte(1).Text("bob"));
        Assert.Same(_room.Players["bob"], table.Seats[1]);
        Assert.Contains(table, _room.Players["bob"].Tables);

        Server(Room('s').Byte(3).Byte(1).Text(""));
        Assert.Null(table.Seats[1]);

        Server(Room('p').Byte(3).Byte(2));
        Assert.Equal(2, table.Privacy);

        Server(Room('0').Byte(3).Hashtable(new Dictionary<string, string> { ["training"] = "" }));
        Assert.True(table.IsTraining);

        TableInfo? removed = null;
        _room.TableRemoved += removedTable => removed = removedTable;
        Server(Room('d').Byte(3));
        Assert.Same(table, removed);
        Assert.Null(_room.Tables[3]);
    }

    [Fact]
    public void JoiningATableCreatesItsClientAndSendsTheSelfTest()
    {
        LoggedIn();
        Server(Room('n').Byte(1).Hashtable(new Dictionary<string, string> { ["eightBallGame"] = "" }).Bool(false));

        PoolTableClient? joined = null;
        _room.JoinedTable += client => joined = client;
        Server(Room('j').Text("me").Byte(1));
        Assert.NotNull(joined);
        Assert.Same(joined, _room.Tables[1]!.Client);

        var selfTest = Assert.Single(_sent);
        Assert.Equal(new byte[] { (byte)'+', 1, 0x9f }, selfTest[..3]);
        Assert.Contains(".NET", Read(selfTest[3..]).ReadString());

        PoolTableClient? left = null;
        _room.LeftTable += client => left = client;
        Server(Room('l').Text("me").Byte(1));
        Assert.Same(joined, left);
        Assert.True(joined!.IsClosed);
        Assert.Null(_room.Tables[1]!.Client);
    }

    [Fact]
    public void BootedFromATableLeavesIt()
    {
        LoggedIn("host");
        Server(Room('n').Byte(5).Hashtable(new Dictionary<string, string>()).Bool(false));
        (int, string)? booted = null;
        _room.Booted += (tableNumber, host) => booted = (tableNumber, host);
        Server(Room('q').Byte(5).Text("host"));
        Assert.Equal((5, "host"), booted);
        Assert.Equal(new byte[] { (byte)'L', 5 }, _sent[^1]);
    }

    [Fact]
    public void InvitationsDeclinesPingsAndInformation()
    {
        LoggedIn("bob");
        Server(Room('n').Byte(2).Hashtable(new Dictionary<string, string>()).Bool(false));
        (int, string)? invite = null;
        _room.Invited += (table, player) => invite = (table.Number, player.Name);
        Server(Room('i').Byte(2).Text("bob"));
        Assert.Equal((2, "bob"), invite);
        Assert.True(_room.Tables[2]!.Invited);

        string? declined = null;
        _room.InvitationDeclined += (player, reason) => declined = $"{player.Name}:{reason}";
        Server(Room('v').Text("bob").Text("busy")); // we never invited bob: ignored
        Assert.Null(declined);
        _room.Invite(2, "bob");
        Server(Room('v').Text("bob").Text("busy"));
        Assert.Equal("bob:busy", declined);

        _sent.Clear();
        Server(Room('g').Text("bob")); // pinged: answer automatically
        Assert.Equal(new byte[] { (byte)'H', 0, 3, (byte)'b', (byte)'o', (byte)'b' }, Assert.Single(_sent));
        string? answered = null;
        _room.PingAnswered += player => answered = player.Name;
        Server(Room('h').Text("bob"));
        Assert.Equal("bob", answered);

        (string, string, int)? info = null;
        _room.Information += (player, text, idle) => info = (player.Name, text, idle);
        Server(Room('y').Text("bob").Text("Rating: 1200").Int(5000));
        Assert.Equal(("bob", "Rating: 1200", 5000), info);

        _sent.Clear();
        Server(Room('!'));
        Assert.Equal(new byte[] { (byte)'!' }, Assert.Single(_sent));
    }

    [Fact]
    public void PreferencesAndFlags()
    {
        LoggedIn();
        Server(Room(20).Text("games_common_sound").Text("1"));
        Assert.True(_room.SoundEnabled);
        Server(Room('f').Long(4));
        Assert.Equal(4, _room.Flags);
        _room.SetPreference("pool_table_color", "Navy");
        var reader = Read(_sent[^1]);
        Assert.Equal((20, "pool_table_color", "Navy"), ((int)reader.ReadByte(), reader.ReadString(), reader.ReadString()));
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
        var reader = Read(_sent[^1]);
        Assert.Equal((int)'N', reader.ReadUnsignedByte());
        int count = reader.ReadShort();
        var keys = new List<string>();

        for (var i = 0; i < count; i++)
        {
            keys.Add(reader.ReadString());
            reader.ReadString();
        }

        Assert.Equal(javaOrder, string.Join(",", keys));
    }

    [Fact]
    public void CommandsEncodeAsTheOriginalClientDid()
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
        _room.ReportError("x");
        _room.Exit();

        var hex = _sent.Select(Convert.ToHexStringLower).ToArray();
        Assert.Equal(
        [
            "4300026869",
            "4a04", "2b045401",
            "51",
            "500003626f62",
            "2b0451000362" + "6f62",
            "560003626f6200026e6f",
            "2601",
            "460c",
            "5f0003626f62000000050001" + "72",
            "457800",
            "58",
        ], hex);

        Assert.Equal(RoomState.Closed, _room.State);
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
