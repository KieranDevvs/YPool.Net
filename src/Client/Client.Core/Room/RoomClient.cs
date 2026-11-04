using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Core.Room;

/// <summary>
/// One room session: the protocol and state of the Java <c>AbstractYahooGamesApplet</c> /
/// <c>CustomYahooGamesApplet</c> / <c>YahooPool</c>, without the UI. Messages are fed in with
/// <see cref="Receive"/> and outgoing messages leave through the send delegate; everything runs on the caller's
/// thread. The UI subscribes to the events and reads the state.
/// </summary>
public sealed class RoomClient
{
    private readonly Action<byte[]> _send;
    private readonly Message _message = new();
    private bool _buildingMessage;
    private readonly ClientOptions _options;
    private readonly Dictionary<string, Player> _players = new(StringComparer.Ordinal);
    private readonly HashSet<string> _ignoredNames = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _preferences = new(StringComparer.Ordinal);
    private bool _firstSystemMessage = true;

    public RoomClient(string yport, GameCredentials credentials, Action<byte[]> send, ClientOptions? options = null)
    {
        Yport = yport;
        Credentials = credentials;
        _send = send;
        _options = options ?? new ClientOptions();
    }

    public string Yport { get; }

    public GameCredentials Credentials { get; }

    public RoomState State { get; private set; } = RoomState.Opening;

    /// <summary>Our login name, once logged in.</summary>
    public string? MyName { get; private set; }

    public Player? Me => MyName is null ? null : _players.GetValueOrDefault(MyName);

    public IReadOnlyDictionary<string, Player> Players => _players;

    /// <summary>The room's tables by number (1–255); null where there is none.</summary>
    public TableInfo?[] Tables { get; } = new TableInfo?[256];

    public IReadOnlyList<string> Friends { get; private set; } = [];

    public IReadOnlyCollection<string> IgnoredNames => _ignoredNames;

    /// <summary>Server-stored preferences (sound, table colour, cue control…), as the server sent them.</summary>
    public IReadOnlyDictionary<string, string> Preferences => _preferences;

    /// <summary>Our private account flags (Java <c>idFlags</c>).</summary>
    public long Flags { get; private set; }

    public bool InstantMessagesFromFriendsOnly { get; private set; }

    public ClientOptions Options => _options;

    // ---- events ----

    /// <summary>Login accepted.</summary>
    public event Action<string>? LoggedIn;

    /// <summary>The server refused the login; the message says why.</summary>
    public event Action<string>? LoginFailed;

    public event Action<Player>? PlayerEntered;
    public event Action<Player>? PlayerLeft;

    /// <summary>A player's rating, avatar or public flags changed.</summary>
    public event Action<Player>? PlayerChanged;

    /// <summary>Room chat (not raised for ignored players).</summary>
    public event Action<Player, string>? Chat;

    /// <summary>Blue system text, one line per call (Java prefixed it with "*** ").</summary>
    public event Action<string>? SystemMessage;

    /// <summary>A pop-up message from the server.</summary>
    public event Action<string>? Alert;

    public event Action<TableInfo>? TableAdded;
    public event Action<TableInfo>? TableRemoved;

    /// <summary>A table's seats, watchers, privacy or properties changed.</summary>
    public event Action<TableInfo>? TableChanged;

    /// <summary>We joined a table (its <see cref="TableInfo.Client"/> is set).</summary>
    public event Action<PoolTableClient>? JoinedTable;

    /// <summary>We left a table.</summary>
    public event Action<PoolTableClient>? LeftTable;

    /// <summary>A private message (not raised for ignored players, or non-friends with "IMs from friends only").</summary>
    public event Action<string, string>? PrivateMessage;

    /// <summary>Someone invited us to a table.</summary>
    public event Action<TableInfo, Player>? Invited;

    /// <summary>A player declined our invitation (with their reason).</summary>
    public event Action<Player, string>? InvitationDeclined;

    /// <summary>The host booted us from a table: table number and host name.</summary>
    public event Action<int, string>? Booted;

    /// <summary>Reply to <see cref="RequestInformation"/>: player, profile text, idle milliseconds.</summary>
    public event Action<Player, string, int>? Information;

    /// <summary>Our ping reached the player (Java "ping dispatched").</summary>
    public event Action<string>? PingDispatched;

    /// <summary>The player answered our ping.</summary>
    public event Action<Player>? PingAnswered;

    public event Action<string, string>? PreferenceChanged;

    /// <summary>The server asked the client to show its options dialog (<c>'r'</c>).</summary>
    public event Action? ShowOptionsRequested;

    /// <summary>The server asked whether to join table N while its game runs (<c>'u'</c>): table, message.</summary>
    public event Action<int, string>? GameRunningPrompt;

    /// <summary>Our account flags changed (<c>'f'</c>).</summary>
    public event Action<long>? FlagsChanged;

    // Fine-grained room events, one per Java AbstractYahooGamesApplet.doXxx handler, for the UI (raised after
    // the state above is updated, alongside the coarser PlayerChanged / TableChanged).

    /// <summary>Java <c>doJoinTable</c>: anyone (including us, after <see cref="JoinedTable"/>) joined a table.</summary>
    public event Action<Player, TableInfo>? PlayerJoinedTable;

    /// <summary>Java <c>doLeaveTable</c>: anyone (including us, after <see cref="LeftTable"/>) left a table.</summary>
    public event Action<Player, TableInfo>? PlayerLeftTable;

    /// <summary>Java <c>doIdSit</c>: a seat changed; the name is "" for an empty seat (or someone not in the room).</summary>
    public event Action<TableInfo, int, string>? SeatChanged;

    /// <summary>Java <c>doChangeAvatar</c>.</summary>
    public event Action<Player>? AvatarChanged;

    /// <summary>Java <c>doChangeRating</c>.</summary>
    public event Action<Player>? RatingChanged;

    /// <summary>Java <c>doChangePublicFlags</c>: the player, and the flags before the change.</summary>
    public event Action<Player, int>? PublicFlagsChanged;

    /// <summary>Java <c>doChangeTablePrivacy</c>.</summary>
    public event Action<TableInfo>? TablePrivacyChanged;

    /// <summary>Java <c>doChangeTableProperties</c>.</summary>
    public event Action<TableInfo>? TablePropertiesChanged;

    /// <summary>Java <c>updateFriends</c>: the new friends list, and the previous one.</summary>
    public event Action<IReadOnlyList<string>, IReadOnlyList<string>>? FriendsChanged;

    /// <summary>Java <c>doIgnore</c> (the server's ignore list, one name at a time).</summary>
    public event Action<string>? IgnoredAdded;

    /// <summary>Java <c>doImFromFriendsOnly</c>.</summary>
    public event Action<bool>? InstantMessagesFromFriendsOnlyChanged;

    // ---- incoming ----

    /// <summary>Handles one message from the server on this room's channel.</summary>
    public void Receive(ReadOnlyMemory<byte> payload)
    {
        if (State == RoomState.Closed)
        {
            return;
        }

        var input = new WireReader(payload);

        switch (State)
        {
            case RoomState.Opening:
                // Java processMessages state 0: "GAMES", room version, table version; then the login.
                if (input.ReadString() != "GAMES")
                {
                    throw new InvalidDataException("Error in startup protocol");
                }

                input.ReadString();
                input.ReadString();
                Send(message => message.Byte(0).Text(Credentials.Cookie).Text(Credentials.SessionToken).Text(_options.ReportedAgent)
                    .Text(_options.InternationalCode));
                State = RoomState.LoggingIn;
                break;
            case RoomState.LoggingIn:
                if (input.ReadByte() != 0)
                {
                    State = RoomState.Closed;
                    LoginFailed?.Invoke(input.ReadString());

                    return;
                }

                MyName = input.ReadString();
                State = RoomState.InRoom;
                LoggedIn?.Invoke(MyName);
                break;
            default:
                ParseData(input.ReadByte(), input);
                break;
        }
    }

    /// <summary>
    /// Before login the server only sends alerts when it refuses someone (bad cookie, ban, wrong version)
    /// and then closes the channel; <see cref="OnChannelClosed"/> reports that as a login failure.
    /// </summary>
    private string? _lastAlert;

    internal void OnChannelClosed()
    {
        var wasLoggingIn = State is RoomState.LoggingIn or RoomState.Opening;
        State = RoomState.Closed;

        foreach (var tableInfo in Tables)
        {
            if (tableInfo?.Client is { } client)
            {
                client.Close();
            }
        }

        if (wasLoggingIn)
        {
            LoginFailed?.Invoke(_lastAlert ?? "Connection closed");
        }
    }

    private Player? GetPlayer(WireReader input) => _players.GetValueOrDefault(input.ReadString());

    private void ParseData(int command, WireReader input)
    {
        Player? player;
        int table;

        switch (command)
        {
            case '!': // keep-alive: answer it
                Send(outgoing => outgoing.Byte('!'));
                break;
            case 'a':
                var alert = input.ReadString();
                _lastAlert = alert;
                Alert?.Invoke(alert);
                break;
            case 'c':
                player = GetPlayer(input);
                var text = input.ReadString();

                if (player is not null && !IsIgnored(player.Name))
                {
                    Chat?.Invoke(player, text);
                }

                break;
            case 'd': // table closed
                table = input.ReadUnsignedByte();

                if (Tables[table] is { } closed)
                {
                    Tables[table] = null;
                    TableRemoved?.Invoke(closed);
                }

                break;
            case 'e':
                DoIdEnter(input.ReadString(), input.ReadString());
                break;
            case 'f':
                Flags = input.ReadLong();
                FlagsChanged?.Invoke(Flags);
                break;
            case 'g': // someone pinged us: answer
                Send(outgoing => outgoing.Byte('H').Text(input.ReadString()));
                break;
            case 'h':
                if (GetPlayer(input) is { } ponger)
                {
                    PingAnswered?.Invoke(ponger);
                }

                break;
            case 'j':
                player = GetPlayer(input);
                table = input.ReadUnsignedByte();
                DoJoinTable(player, table);
                break;
            case 'k':
                PingDispatched?.Invoke(input.ReadString());
                break;
            case 'l':
                player = GetPlayer(input);
                table = input.ReadUnsignedByte();
                DoLeaveTable(player, table);
                break;
            case 'm':
                DoSystemMessage(input.ReadString());
                break;
            case 'n':
                table = input.ReadUnsignedByte();
                var properties = ReadProperties(input);
                long time = -1;

                if (input.ReadBoolean())
                {
                    time = NowMilliseconds + input.ReadInt();
                }

                var info = new TableInfo(table, properties, time);
                Tables[table] = info;
                TableAdded?.Invoke(info);
                break;
            case 'o':
                int avatar = input.ReadByte();

                if (GetPlayer(input) is { } changed)
                {
                    changed.Avatar = avatar;
                    PlayerChanged?.Invoke(changed);
                    AvatarChanged?.Invoke(changed);

                    foreach (var tableInfo in changed.Tables)
                    {
                        tableInfo.Client?.OnPlayerChanged(changed);
                    }
                }

                break;
            case 'p':
                table = input.ReadUnsignedByte();
                int privacy = input.ReadByte();

                if (Tables[table] is { } privateTable)
                {
                    privateTable.Privacy = privacy;
                    privateTable.Client?.OnPrivacyChanged(privacy);
                    TableChanged?.Invoke(privateTable);
                    TablePrivacyChanged?.Invoke(privateTable);
                }

                break;
            case 'q':
                table = input.ReadUnsignedByte();
                var host = input.ReadString();
                LeaveTable(table);
                Booted?.Invoke(table, host);
                break;
            case 'r':
                ShowOptionsRequested?.Invoke();
                break;
            case 's': // someone sat down or stood up ("" = empty seat)
                table = input.ReadUnsignedByte();
                int seat = input.ReadByte();
                var sitter = input.ReadString();

                if (Tables[table] is { } seatTable && seat >= 0 && seat < seatTable.SeatCount)
                {
                    seatTable.Seats[seat] = _players.GetValueOrDefault(sitter);
                    TableChanged?.Invoke(seatTable);
                    SeatChanged?.Invoke(seatTable, seat, sitter);
                }

                break;
            case 'x':
                if (GetPlayer(input) is { } leaving)
                {
                    _players.Remove(leaving.Name);
                    PlayerLeft?.Invoke(leaving);
                }

                break;
            case 'v':
                player = GetPlayer(input);
                var reason = input.ReadString();

                if (player is { HasSentInvitation: true })
                {
                    player.HasSentInvitation = false;
                    InvitationDeclined?.Invoke(player, reason);
                }

                break;
            case 'w':
                player = GetPlayer(input);
                var flags = input.ReadInt();

                if (player is not null)
                {
                    var oldFlags = player.PublicFlags;
                    player.PublicFlags = flags;
                    PlayerChanged?.Invoke(player);
                    PublicFlagsChanged?.Invoke(player, oldFlags);
                }

                break;
            case 'y':
                player = GetPlayer(input);
                var profile = input.ReadString();
                var idle = input.ReadInt();

                if (player is not null)
                {
                    Information?.Invoke(player, profile, idle);
                }

                break;
            case '=':
                table = input.ReadUnsignedByte();
                int tableCommand = input.ReadByte();
                Tables[table]?.Client?.ParseData(tableCommand, input);
                break;
            case '1':
                int count = input.ReadShort();
                var friends = new List<string>(Math.Max(count, 0));

                for (var i = 0; i < count; i++)
                {
                    friends.Add(input.ReadString());
                }

                var oldFriends = Friends;
                Friends = friends;
                FriendsChanged?.Invoke(friends, oldFriends);
                break;
            case '3':
                var from = input.ReadString();
                var message = input.ReadString();

                if (!IsIgnored(from) && (!InstantMessagesFromFriendsOnly || Friends.Contains(from)))
                {
                    PrivateMessage?.Invoke(from, message);
                }

                break;
            case '4':
                int ignoredCount = input.ReadShort();

                for (var i = 0; i < ignoredCount; i++)
                {
                    var ignored = input.ReadString();
                    _ignoredNames.Add(ignored);
                    IgnoredAdded?.Invoke(ignored);
                }

                break;
            case '6':
                InstantMessagesFromFriendsOnly = input.ReadByte() != 0;
                InstantMessagesFromFriendsOnlyChanged?.Invoke(InstantMessagesFromFriendsOnly);
                break;
            case '0': // table properties changed
                table = input.ReadUnsignedByte();
                var newProperties = ReadProperties(input);

                if (Tables[table] is { } propertyTable)
                {
                    propertyTable.Properties = newProperties;
                    TableChanged?.Invoke(propertyTable);
                    TablePropertiesChanged?.Invoke(propertyTable);
                }

                break;
            case 20:
                var key = input.ReadString();
                var value = input.ReadString();
                _preferences[key] = value;
                PreferenceChanged?.Invoke(key, value);
                break;
            case 'i':
                table = input.ReadUnsignedByte();
                player = GetPlayer(input);

                if (player is not null && !IsIgnored(player.Name) && Tables[table] is { } inviteTable)
                {
                    inviteTable.Invited = true;
                    inviteTable.Client?.OnInvited();
                    Invited?.Invoke(inviteTable, player);
                }

                break;
            case 't':
                player = GetPlayer(input);
                int rating = input.ReadShort();

                if (rating == -1)
                {
                    rating = input.ReadInt();
                }

                if (player is not null)
                {
                    player.Rating = rating;
                    PlayerChanged?.Invoke(player);
                    RatingChanged?.Invoke(player);
                }

                break;
            case 'u':
                table = input.ReadUnsignedByte();
                GameRunningPrompt?.Invoke(table, input.ReadString());
                break;
            default:
                throw new InvalidDataException($"Illegal command: {command}");
        }
    }

    // Java readPropertyes: new Hashtable(7), filled in the order received.
    private static Dictionary<string, string> ReadProperties(WireReader input)
    {
        int count = input.ReadShort();
        var entries = new List<KeyValuePair<string, string>>(Math.Max(count, 0));

        for (var i = 0; i < count; i++)
        {
            var key = input.ReadString();
            entries.Add(KeyValuePair.Create(key, input.ReadString()));
        }

        return WirePropertyOrder.Create(entries, 7);
    }

    private void DoIdEnter(string name, string caption)
    {
        var player = new Player(name, caption);
        _players[name] = player;
        PlayerEntered?.Invoke(player);
    }

    private void DoSystemMessage(string message)
    {
        foreach (var line in message.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            SystemMessage?.Invoke(line.TrimEnd('\r'));
        }

        if (_firstSystemMessage)
        {
            // Java sent its screen size (and test results) after the welcome message.
            _firstSystemMessage = false;

            if (_options.ScreenSizeStatus is { } screen)
            {
                SendStatus($"RESOLUTION {screen}");
            }
        }
    }

    private void DoJoinTable(Player? player, int number)
    {
        if (player is null || Tables[number] is not { } table)
        {
            return;
        }

        player.Tables.Add(table);
        table.Watchers.Add(player);

        if (player.Name == MyName)
        {
            var client = new PoolTableClient(this, table);
            table.Client = client;

            foreach (var watcher in table.Watchers)
            {
                client.OnPlayerJoined(watcher);
            }

            client.OnPrivacyChanged(table.Privacy);

            if (table.Invited)
            {
                client.OnInvited();
            }

            JoinedTable?.Invoke(client);
            client.OnCreated();
        }
        else
        {
            table.Client?.OnPlayerJoined(player);
        }

        TableChanged?.Invoke(table);
        PlayerJoinedTable?.Invoke(player, table);
    }

    private void DoLeaveTable(Player? player, int number)
    {
        if (player is null || Tables[number] is not { } table)
        {
            return;
        }

        player.Tables.Remove(table);
        table.Watchers.Remove(player);
        table.Client?.OnPlayerLeft(player);

        if (player.Name == MyName && table.Client is { } client)
        {
            table.Client = null;
            client.Close();
            LeftTable?.Invoke(client);
        }

        TableChanged?.Invoke(table);
        PlayerLeftTable?.Invoke(player, table);
    }

    public bool IsIgnored(string name) => _ignoredNames.Contains(name);

    /// <summary>A string from the legacy dictionary, or <paramref name="fallback"/> without one.</summary>
    internal string Text(int id, string fallback) => _options.Strings?.TryGet(id) ?? fallback;

    // ---- time ----

    /// <summary>The caller's clock in milliseconds (set by <see cref="Tick"/>).</summary>
    public long NowMilliseconds { get; private set; }

    /// <summary>Runs timers for the joined tables (physics, shot clock, cue updates). Call every ~15 ms.</summary>
    public void Tick(long nowMilliseconds)
    {
        NowMilliseconds = nowMilliseconds;

        foreach (var tableInfo in Tables)
        {
            tableInfo?.Client?.Tick(nowMilliseconds);
        }
    }

    internal void SetTime(long nowMilliseconds) => NowMilliseconds = nowMilliseconds;

    // ---- commands (Java send(...) helpers) ----

    internal void Send(Action<Message> build)
    {
        if (State is RoomState.Closed)
        {
            return;
        }

        // One message is reused for every send; a send started while another is being built (not done today)
        // gets its own.
        var reuse = !_buildingMessage;
        var message = reuse ? _message.Reset() : new Message();
        byte[] payload;
        _buildingMessage = true;

        try
        {
            build(message);
            payload = message.ToArray();
        }
        finally
        {
            _buildingMessage = !reuse;
        }

        _send(payload);
    }

    /// <summary>A command to table <paramref name="table"/>: <c>'+'</c>, the table number, then <paramref name="body"/>.</summary>
    internal void Send(int table, Action<Message> body) => Send(message =>
    {
        message.Byte('+').Byte(table);
        body(message);
    });

    private bool InRoom => State == RoomState.InRoom;

    public void SendChat(string text)
    {
        if (InRoom)
        {
            Send(message => message.Byte('C').Text(text));
        }
    }

    public void SendPrivateMessage(string name, string text)
    {
        if (InRoom)
        {
            Send(message => message.Byte('#').Text(name).Text(text));
        }
    }

    public void RequestInformation(string name)
    {
        if (InRoom)
        {
            Send(message => message.Byte('I').Text(name));
        }
    }

    public void Ping(string name)
    {
        if (InRoom)
        {
            Send(message => message.Byte('G').Text(name));
        }
    }

    public void JoinTable(int number)
    {
        if (InRoom)
        {
            Send(message => message.Byte('J').Byte(number));
        }
    }

    public void LeaveTable(int number)
    {
        if (InRoom)
        {
            Send(message => message.Byte('L').Byte(number));
        }
    }

    /// <summary>Joins a table and takes a seat (the table list's "sit" button: Java sent both at once).</summary>
    public void JoinAndSit(int number, int seat)
    {
        JoinTable(number);
        Sit(number, seat);
    }

    /// <summary>Takes a seat at a table, even before the server has confirmed we joined it.</summary>
    public void Sit(int number, int seat)
    {
        if (InRoom)
        {
            Send(message => message.Byte('+').Byte(number).Byte('T').Byte(seat));
        }
    }

    public void CreateTable(TableOptions options) => CreateTable(options.ToProperties());

    public void CreateTable(IReadOnlyDictionary<string, string> properties)
    {
        if (InRoom)
        {
            Send(message => message.Byte('N').Hashtable(properties));
        }
    }

    public void PlayNow()
    {
        if (InRoom)
        {
            Send(message => message.Byte('Q'));
        }
    }

    public void Watch(string name)
    {
        if (InRoom)
        {
            Send(message => message.Byte('P').Text(name));
        }
    }

    public void Invite(int table, string name)
    {
        if (!InRoom)
        {
            return;
        }

        if (_players.TryGetValue(name, out var player))
        {
            player.HasSentInvitation = true;
        }

        Send(message => message.Byte('+').Byte(table).Byte('^').Text(name));
    }

    public void Boot(int table, string name)
    {
        if (InRoom)
        {
            Send(message => message.Byte('+').Byte(table).Byte('Q').Text(name));
        }
    }

    public void DeclineInvitation(string name, string reason)
    {
        if (InRoom)
        {
            Send(message => message.Byte('V').Text(name).Text(reason));
        }
    }

    public void SetDeclineAllInvitations(bool decline)
    {
        if (InRoom)
        {
            Send(message => message.Byte('&').Bool(decline));
        }
    }

    public void SetInstantMessagesFromFriendsOnly(bool friendsOnly)
    {
        InstantMessagesFromFriendsOnly = friendsOnly;

        if (InRoom)
        {
            Send(message => message.Byte('^').Bool(friendsOnly));
        }
    }

    /// <summary>Java <c>ignoreName</c>: refuses to ignore yourself.</summary>
    public bool Ignore(string name)
    {
        if (name == MyName)
        {
            return false;
        }

        _ignoredNames.Add(name);

        if (InRoom)
        {
            Send(message => message.Byte('$').Text(name));
        }

        return true;
    }

    public void Unignore(string name)
    {
        _ignoredNames.Remove(name);

        if (InRoom)
        {
            Send(message => message.Byte('%').Text(name));
        }
    }

    public void ChangeAvatar(int avatar)
    {
        if (InRoom)
        {
            Send(message => message.Byte('F').Byte(avatar));
        }
    }

    /// <summary>Stores a preference on the server (it echoes it back).</summary>
    public void SetPreference(string key, string value)
    {
        _preferences[key] = value;

        if (InRoom)
        {
            Send(message => message.Byte(20).Text(key).Text(value));
        }
    }

    public void SetPreference(string key, bool value) => SetPreference(key, value ? "1" : "0");

    public bool SoundEnabled => _preferences.GetValueOrDefault("games_common_sound") == "1";

    /// <summary>Admins only: ban a player for <paramref name="minutes"/> (-1 = forever).</summary>
    public void Ban(string name, int minutes, string reason)
    {
        if (InRoom)
        {
            Send(message => message.Byte('_').Text(name).Int(minutes).Text(reason));
        }
    }

    /// <summary>Admins only: block a player's chat.</summary>
    public void Mute(string name, int minutes, string reason)
    {
        if (InRoom)
        {
            Send(message => message.Byte('(').Text(name).Int(minutes).Text(reason));
        }
    }

    /// <summary>A client status report (<c>'~'</c>), ignored by the server.</summary>
    public void SendStatus(string status)
    {
        if (InRoom)
        {
            Send(message => message.Byte('~').Text(status));
        }
    }

    /// <summary>Reports an error to the server (<c>'E'</c>, NUL-terminated text), as the Java client did.</summary>
    public void ReportError(string text)
    {
        if (InRoom)
        {
            Send(message => message.Byte('E').With(writer =>
            {
                foreach (var character in text)
                {
                    writer.WriteByte(character);
                }

                writer.WriteByte(0);
            }));
        }
    }

    /// <summary>Leaves the room (<c>'X'</c>).</summary>
    public void Exit()
    {
        if (InRoom)
        {
            Send(message => message.Byte('X'));
        }

        State = RoomState.Closed;
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Yport} ({State}, {_players.Count} players)");
}
