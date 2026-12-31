using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using YPool.Client.Core.Accounts;
using YPool.Client.Core.Room;
using YPool.Client.Core.Text;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Messages;
using YPool.Server.Rooms;
using RoomState = YPool.Client.Core.Room.RoomState;

namespace YPool.Client.Core.Tests;

/// <summary>Room protocol paths the scenarios don't cover, message by message.</summary>
public class RoomClientTests
{
    private static readonly TableSettings EightBall = new(GameKind.EightBall, false, true, 0, true);

    private readonly List<byte[]> _sent = [];
    private readonly PlayerNumbers _names = new();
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

        return snapshot.Int(1200).Count(0).Count(0).Count(0).Long(0).Long(1);
    }

    /// <summary>A table opens, for the third time under its number.</summary>
    private static ServerMessage Opened(int table, TableSettings settings, string description = "")
    {
        var message = Room(ServerMessageId.TableOpened).Byte(table).Int(3);
        TableWire.WriteSettings(message.Writer, settings);

        return message.Text(description);
    }

    /// <summary>A table as it is, for us.</summary>
    private ServerMessage Shown(int table, TableState state)
    {
        var message = ServerMessage.Create(ServerMessageId.Table, table);
        WriteShown(message, state);

        return message;
    }

    private void WriteShown(ServerMessage message, TableState state)
    {
        var me = _names.Of("me");
        TableWire.WriteTable(message.Writer, Screens.Seen(state, me), me, _names);

        if (state.There.Contains(me))
        {
            message.Byte((int)BallsNews.Now);
            TableWire.WriteBalls(message.Writer, TablePlay.Opened(state.Settings), default, false);
        }
    }

    /// <summary>A table whose host is the first of those who are there.</summary>
    private TableState With(params string[] there) => TableRules.Open(3, EightBall, _names.Of(there.FirstOrDefault("")), 0) with
    {
        There = [.. there.Select(_names.Of)],
    };

    private Seat Sitting(string name) => TableRules.Idle(_names.Of(name));

    private RoomClient LoggedIn(params string[] others)
    {
        Server(Room(ServerMessageId.RoomReady));
        Server(Room(ServerMessageId.LoggedIn).Text("me").Long(1));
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
        Assert.Equal(new ClientMessage.Login("id=me", "tok", "agent", "us", 0, 0), ClientMessage.Read(Assert.Single(_sent)));
        Assert.Equal(RoomState.LoggingIn, _room.State);
        Server(Room(ServerMessageId.LoggedIn).Text("me").Long(1));
        Assert.Equal(("me", RoomState.InRoom), (loggedIn, _room.State));

        // Nothing else is sent on entering (the original's statuses went to a server that ignored them).
        var lines = new List<string>();
        _room.SystemMessage += lines.Add;
        Server(Snapshot());
        Assert.Single(_sent);
        Assert.Equal(["Welcome to room Beginner Lounge"], lines);
    }

    [Fact]
    public void WhoeverIsShownOutIsToldWhyOnce()
    {
        var told = new List<(RoomExit, string)>();
        _room.ShownOut += (why, text) => told.Add((why, text));
        Server(Room(ServerMessageId.RoomReady));
        Server(Room(ServerMessageId.ShownOut).Byte((int)RoomExit.SignInAgain).Text("Invalid login"));
        _room.OnShownOut(RoomExit.Lost, ""); // the channel closes too
        Assert.Equal([(RoomExit.SignInAgain, "Invalid login")], told);
        Assert.Equal(RoomState.Closed, _room.State);
    }

    [Fact]
    public void WhoeverLeavesIsNotToldThatTheyAreOut()
    {
        var told = 0;
        _room.ShownOut += (_, _) => told++;
        Server(Room(ServerMessageId.RoomReady));
        Server(Room(ServerMessageId.LoggedIn).Text("me").Long(1));
        _room.Exit();
        _room.OnShownOut(RoomExit.Lost, "");
        Assert.Equal(0, told);
    }

    [Fact]
    public void AScreenThatComesBackSaysWhichLoginItCarriesOnFrom()
    {
        Server(Room(ServerMessageId.RoomReady));
        Server(Room(ServerMessageId.LoggedIn).Text("me").Long(7));
        Assert.Equal(7, _room.LoginNumber);
        var sent = new List<byte[]>();
        var again = new RoomClient("beginner_lounge", GameCredentials.For("me", "tok") with { CarriesOn = _room.LoginNumber }, sent.Add);
        using var ready = Room(ServerMessageId.RoomReady);
        again.Receive(ready.Span.ToArray());
        Assert.Equal(7, Assert.IsType<ClientMessage.Login>(ClientMessage.Read(Assert.Single(sent))).CarriesOn);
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
        Server(Room(ServerMessageId.LoggedIn).Text("me").Long(1));
        var events = new List<string>();
        _room.PlayerEntered += player => events.Add($"enter {player.Name}");
        _room.PublicFlagsChanged += (player, old) => events.Add($"flags {player.Name} {player.PublicFlags} was {old}");
        _room.AvatarChanged += player => events.Add($"avatar {player.Name} {player.Avatar}");
        _room.TableAdded += table => events.Add($"table {table.Number} {table.Settings.Kind} {table.Description}");
        _room.PlayerJoinedTable += (player, table) => events.Add($"join {player.Name} {table.Number}");
        _room.SeatChanged += (table, seat, name) => events.Add($"seat {table.Number} {seat} {name}");
        _room.SystemMessage += line => events.Add($"system {line}");
        _room.RatingChanged += player => events.Add($"rating {player.Name} {player.Rating}");
        _room.FriendsChanged += (friends, _) => events.Add($"friends {string.Join(",", friends)}");
        _room.IgnoredAdded += name => events.Add($"ignored {name}");
        _room.PreferenceChanged += (key, value) => events.Add($"pref {key}={value}");
        _room.FlagsChanged += flags => events.Add($"account flags {flags}");

        var snapshot = Room(ServerMessageId.RoomSnapshot)
            .Count(2).Text("amy").Byte(3).Bool(true).Int(9).Text("bob").Byte(200).Bool(false)
            .Byte(5).Bool(false)
            .Count(1).Byte(7).Int(3);
        TableWire.WriteSettings(snapshot.Writer, EightBall);
        snapshot.Text("for fun");
        WriteShown(snapshot, With("amy", "bob") with { Seat1 = Sitting("bob") });
        Server(snapshot
            .Text("Welcome\r\nsecond line").Int(1500)
            .Int(1600).Int(-32768).Int(1500)
            .Count(1).Text("amy").Count(1).Text("bob").Count(2).Text("pool_table_color").Text("Navy").Text("games_common_sound").Text("1")
            .Long(4).Long(77));

        Assert.Equal(
        [
            "enter amy", "flags amy 9 was 0", "avatar amy 3",
            "enter bob", "avatar bob -56", // avatars are signed bytes, as the original read them
            "enter me", "avatar me 5",
            "table 7 EightBall for fun", "join amy 7", "join bob 7", "seat 7 1 bob",
            "system Welcome", "system second line",
            "rating me 1500", "rating amy 1600", "rating bob -32768", "rating me 1500",
            "friends amy", "ignored bob", "pref pool_table_color=Navy", "pref games_common_sound=1",
            "account flags 4",
        ], events);
        Assert.Equal(77, _room.Epoch);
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
        Server(Opened(3, EightBall));
        var table = _room.Tables[3]!;
        Assert.Equal((2, EightBall, TablePrivacy.Public), (table.SeatCount, table.Settings, table.Privacy));

        Server(Shown(3, With("bob") with { Seat1 = Sitting("bob") }));
        Assert.Same(_room.Players["bob"], table.Seats[1]);
        Assert.Contains(table, _room.Players["bob"].Tables);

        Server(Shown(3, With("bob")));
        Assert.Null(table.Seats[1]);
        Assert.Contains(table, _room.Players["bob"].Tables);

        var changed = 0;
        _room.TablePrivacyChanged += _ => changed++;
        Server(Shown(3, With("bob") with { Privacy = TablePrivacy.Private }));
        Assert.Equal((TablePrivacy.Private, 1), (table.Privacy, changed));

        // Closing it is told as everybody getting up and leaving.
        var events = new List<string>();
        _room.SeatChanged += (_, seat, name) => events.Add($"seat {seat} {name}");
        _room.PlayerLeftTable += (player, _) => events.Add($"{player.Name} left");
        _room.TableRemoved += removed => events.Add($"{removed.Number} closed");
        Server(Shown(3, With("bob") with { Seat0 = Sitting("bob") }));
        Server(Room(ServerMessageId.TableClosed).Byte(3));
        Assert.Equal(["seat 0 bob", "seat 0 ", "bob left", "3 closed"], events);
        Assert.Null(_room.Tables[3]);
        Assert.Empty(_room.Players["bob"].Tables);
    }

    /// <summary>Someone may be named at a table when they have just left the room, or before the room hears of them.</summary>
    [Fact]
    public void WhoeverIsntInTheRoomIsntShownAtATable()
    {
        LoggedIn("bob");
        Server(Opened(3, EightBall));
        Server(Shown(3, With("bob", "ghost") with { Seat0 = Sitting("ghost") }));
        Assert.Equal(["bob"], _room.Tables[3]!.Watchers.Select(player => player.Name));
        Assert.Null(_room.Tables[3]!.Seats[0]);
        Server(Shown(3, With("bob")));
        Server(Room(ServerMessageId.PlayerLeft).Text("bob"));
        Server(Shown(3, With()));
        Assert.Empty(_room.Tables[3]!.Watchers);
    }

    [Fact]
    public void JoiningATableCreatesItsClientQuietly()
    {
        LoggedIn();
        Server(Opened(1, EightBall));

        PoolTableClient? joined = null;
        _room.JoinedTable += client => joined = client;
        Server(Shown(1, With("me")));
        Assert.NotNull(joined);
        Assert.Same(joined, _room.Tables[1]!.Client);
        Assert.True(joined!.IsHost);
        Assert.Empty(_sent); // (the original sent a numeric self-test the servers ignored)

        PoolTableClient? left = null;
        _room.LeftTable += client => left = client;
        Server(Shown(1, With()));
        Assert.Same(joined, left);
        Assert.True(joined!.IsClosed);
        Assert.Null(_room.Tables[1]!.Client);
    }

    [Fact]
    public void TableMessagesReachTheirTable()
    {
        LoggedIn("bob");
        Server(Opened(4, EightBall));
        Server(Shown(4, With("me", "bob")));
        var table = _room.Tables[4]!.Client!;
        var heard = new List<string>();
        table.Chat += (player, text) => heard.Add($"{player.Name}: {text}");
        table.HostChanged += name => heard.Add($"host {name}");

        Server(Room(ServerMessageId.TableChat).Byte(4).Text("bob").Text("hi"));
        Server(Room(ServerMessageId.TableChat).Byte(9).Text("bob").Text("a table we aren't at"));
        Server(Shown(4, With("bob", "me")));

        Assert.Equal(["bob: hi", "host bob"], heard);
        Assert.False(table.IsHost);
    }

    [Fact]
    public void BootedFromATableWeAreToldAndGone()
    {
        LoggedIn("host");
        Server(Opened(5, EightBall));
        Server(Shown(5, With("host", "me")));
        (int, string)? booted = null;
        _room.Booted += (tableNumber, host) => booted = (tableNumber, host);
        Server(Room(ServerMessageId.Notice).Byte(5).Byte((int)Notice.Booted).Text("host").Text(""));
        Server(Shown(5, With("host")));
        Assert.Equal((5, "host"), booted);
        Assert.Null(_room.Tables[5]!.Client);
        Assert.Empty(_sent);
    }

    [Fact]
    public void ARefusalSaysWhatWasAskedAndWhy()
    {
        LoggedIn("bob");
        Server(Opened(5, EightBall));
        var refused = new List<string>();
        _room.Refused += (table, kind, why, about) => refused.Add($"{table} {kind} {why} {about}");
        Server(Room(ServerMessageId.Refused).Byte(5).Byte((int)TableCommandKind.Come).Byte((int)Refusal.NotInvited).Text(""));
        Server(Room(ServerMessageId.Refused).Byte(6).Byte((int)TableCommandKind.Boot).Byte((int)Refusal.NotReached).Text("bob"));
        Assert.Equal(["5 Come NotInvited ", "6 Boot NotReached bob"], refused);
    }

    /// <summary>The server sends a result until it knows that it was heard; each is shown once.</summary>
    [Fact]
    public void AGamesResultIsShownOnceAndAnsweredEachTime()
    {
        LoggedIn("bob");
        var ended = new List<GameNews>();
        _room.GameEnded += ended.Add;

        for (var time = 0; time < 2; time++)
        {
            Server(Room(ServerMessageId.GameResult).Long(12).Byte(5).Int(3).Int(2).Text("me").Text("bob").Byte(1).Bool(true));
            Assert.Equal(new ClientMessage.ResultHeard(12), LastSent());
        }

        Assert.Equal(new GameNews(5, "me", "bob", 1, true), Assert.Single(ended));
        Assert.Equal("bob", ended[0].WinnerName);
        Assert.Equal(2, _sent.Count);
    }

    [Fact]
    public void InvitationsDeclinesPingsAndInformation()
    {
        LoggedIn("bob");
        Server(Opened(2, EightBall));
        (int, string)? invite = null;
        _room.Invited += (table, player) => invite = (table.Number, player.Name);
        Server(Shown(2, With("bob") with { Invited = [_names.Of("me")] }));
        Server(Room(ServerMessageId.Notice).Byte(2).Byte((int)Notice.Invited).Text("bob").Text(""));
        Assert.Equal((2, "bob"), invite);
        Assert.True(_room.Tables[2]!.Invited);

        string? declined = null;
        _room.InvitationDeclined += (table, name, reason) => declined = $"{table.Number}:{name}:{reason}";
        Server(Room(ServerMessageId.Notice).Byte(2).Byte((int)Notice.Declined).Text("bob").Text("busy"));
        Assert.Equal("2:bob:busy", declined);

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
        Assert.Throws<InvalidDataException>(() => _room.Receive(new byte[] { 48 }));
        Assert.Throws<EndOfStreamException>(() => _room.Receive(new byte[] { (byte)ServerMessageId.Chat }));
        Assert.Throws<FormatException>(() => _room.Receive(new byte[] { (byte)ServerMessageId.FriendsOnly, 7 }));
    }

    [Theory]
    [InlineData(true, false, false, true, null, null)]
    [InlineData(true, false, false, false, 30, " a  game ")]
    [InlineData(true, false, true, true, 45, null)]
    [InlineData(false, true, true, true, null, null)]
    [InlineData(true, true, false, true, 45, "fun game")]
    public void ANewTableIsAskedForAsItWasChosen(bool rated, bool nineBall, bool training, bool forceForfeit, int? timer, string? description)
    {
        LoggedIn();
        _room.CreateTable(new TableOptions
        {
            Rated = rated,
            NineBall = nineBall,
            Training = training,
            AllowForceForfeit = forceForfeit,
            TimerSeconds = timer,
            Description = description,
        });
        var sent = Assert.IsType<ClientMessage.NewTable>(LastSent());
        // Training is never rated or timed.
        Assert.Equal(new TableSettings(nineBall ? GameKind.NineBall : GameKind.EightBall, training, rated && !training, training ? 0 : timer ?? 0, forceForfeit), sent.Settings);
        Assert.Equal(description?.Trim() ?? "", sent.Description);
        Assert.True(TableRules.IsOffered(sent.Settings));
    }

    [Fact]
    public void CommandsAreTheMessagesTheyName()
    {
        LoggedIn("bob");
        Server(Opened(4, EightBall));

        _room.SendChat("hi");
        _room.JoinAndSit(4, 1);
        _room.PlayNow();
        _room.Watch("bob");
        _room.Boot(4, "bob");
        _room.AcceptInvitation(4);
        _room.DeclineInvitation(4, "no");
        _room.SetDeclineAllInvitations(true);
        _room.ChangeAvatar(12);
        _room.Ban("bob", 5, "r");
        _room.Mute("bob", -1, "m");
        _room.ReportError("xé");
        _room.JoinTable(300); // there is no such table
        _room.Sit(5, 0);
        _room.Exit();

        Assert.Equal<ClientMessage>(
        [
            new ClientMessage.Chat("hi"),
            Ask(TableCommandKind.Come), Ask(TableCommandKind.Sit, choice: 1),
            new ClientMessage.PlayNow(),
            new ClientMessage.Watch("bob"),
            Ask(TableCommandKind.Boot, "bob"),
            Ask(TableCommandKind.Accept),
            Ask(TableCommandKind.Decline) with { Reason = "no" },
            new ClientMessage.DeclineAllInvitations(true),
            new ClientMessage.SetAvatar(12),
            new ClientMessage.Ban("bob", 5, "r"),
            new ClientMessage.Mute("bob", -1, "m"),
            new ClientMessage.ErrorReport("xé"),
            new ClientMessage.Exit(),
        ], _sent.Select(bytes => ClientMessage.Read(bytes)));

        Assert.Equal(RoomState.Closed, _room.State);
        _room.SendChat("after closing");
        Assert.Equal(14, _sent.Count);

        static ClientMessage.Ask Ask(TableCommandKind kind, string other = "", int choice = 0) => new(4, kind, 3, 0, 0, other, choice, false);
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
