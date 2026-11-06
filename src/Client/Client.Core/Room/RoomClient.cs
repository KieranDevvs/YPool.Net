using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using YPool.Client.Core.Text;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Core.Room;

/// <summary>
/// One room session: the room protocol and state, without the UI. Messages are fed in with
/// <see cref="Receive"/> and outgoing messages leave through the send delegate; everything runs on the caller's
/// thread. The UI subscribes to the events and reads the state.
/// </summary>
public sealed class RoomClient
{
    private readonly Action<byte[]> _send;
    private readonly WireWriter _outgoing = new(64);
    private readonly ClientOptions _options;
    private readonly Dictionary<string, Player> _players = new(StringComparer.Ordinal);
    private readonly HashSet<string> _ignoredNames = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _preferences = new(StringComparer.Ordinal);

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

    /// <summary>Our private account flags.</summary>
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

    /// <summary>Blue system text, one line per call (the original prefixed it with "*** ").</summary>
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

    /// <summary>Our ping reached the player (the original showed "ping dispatched").</summary>
    public event Action<string>? PingDispatched;

    /// <summary>The player answered our ping.</summary>
    public event Action<Player>? PingAnswered;

    public event Action<string, string>? PreferenceChanged;


    /// <summary>Our account flags changed (<c>'f'</c>).</summary>
    public event Action<long>? FlagsChanged;

    // Fine-grained room events, one per room message handler, for the UI (raised after
    // the state above is updated, alongside the coarser PlayerChanged / TableChanged).

    /// <summary>Anyone (including us, after <see cref="JoinedTable"/>) joined a table.</summary>
    public event Action<Player, TableInfo>? PlayerJoinedTable;

    /// <summary>Anyone (including us, after <see cref="LeftTable"/>) left a table.</summary>
    public event Action<Player, TableInfo>? PlayerLeftTable;

    /// <summary>A seat changed; the name is "" for an empty seat (or someone not in the room).</summary>
    public event Action<TableInfo, int, string>? SeatChanged;

    public event Action<Player>? AvatarChanged;

    public event Action<Player>? RatingChanged;

    /// <summary>The player, and the flags before the change.</summary>
    public event Action<Player, int>? PublicFlagsChanged;

    public event Action<TableInfo>? TablePrivacyChanged;


    /// <summary>The new friends list, and the previous one.</summary>
    public event Action<IReadOnlyList<string>, IReadOnlyList<string>>? FriendsChanged;

    /// <summary>The server's ignore list, one name at a time.</summary>
    public event Action<string>? IgnoredAdded;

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
        var id = (ServerMessageId)input.ReadUnsignedByte();

        switch (State)
        {
            case RoomState.Opening:
                // The room is open: log in.
                if (id != ServerMessageId.RoomReady)
                {
                    throw new InvalidDataException("Error in startup protocol");
                }

                Send(new ClientMessage.Login(Credentials.Cookie, Credentials.SessionToken, _options.ReportedAgent, _options.InternationalCode));
                State = RoomState.LoggingIn;
                break;
            case RoomState.LoggingIn:
                // A server that refuses the login says why in an alert, then closes the channel.
                if (id == ServerMessageId.Alert)
                {
                    State = RoomState.Closed;
                    LoginFailed?.Invoke(input.ReadString());

                    return;
                }

                if (id != ServerMessageId.LoggedIn)
                {
                    throw new InvalidDataException($"Expected the login's answer, got {id}");
                }

                MyName = input.ReadString();
                State = RoomState.InRoom;
                LoggedIn?.Invoke(MyName);
                break;
            default:
                Handle(id, input);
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

    private Player? GetPlayer(string name) => _players.GetValueOrDefault(name);

    private void Handle(ServerMessageId id, WireReader input)
    {
        switch (id)
        {
            case ServerMessageId.Alert:
                OnAlert(input.ReadString());
                break;
            case ServerMessageId.Chat:
                OnChat(input.ReadString(), input.ReadString());
                break;
            case ServerMessageId.TableClosed:
                OnTableClosed(input.ReadUnsignedByte());
                break;
            case ServerMessageId.Flags:
                Flags = input.ReadLong();
                FlagsChanged?.Invoke(Flags);
                break;
            case ServerMessageId.Pinged:
                // Someone pinged us: answer.
                Send(new ClientMessage.Pong(input.ReadString()));
                break;
            case ServerMessageId.PingAnswered:
                if (GetPlayer(input.ReadString()) is { } ponger)
                {
                    PingAnswered?.Invoke(ponger);
                }

                break;
            case ServerMessageId.PlayerJoinedTable:
                var joiner = GetPlayer(input.ReadString());
                DoJoinTable(joiner, input.ReadUnsignedByte());
                break;
            case ServerMessageId.PingDispatched:
                PingDispatched?.Invoke(input.ReadString());
                break;
            case ServerMessageId.PlayerLeftTable:
                var leaver = GetPlayer(input.ReadString());
                DoLeaveTable(leaver, input.ReadUnsignedByte());
                break;
            case ServerMessageId.SystemMessage:
                DoSystemMessage(input.ReadString());
                break;
            case ServerMessageId.TableOpened:
                var opened = input.ReadUnsignedByte();
                OnTableOpened(opened, ReadProperties(input));
                break;
            case ServerMessageId.Avatar:
                var avatar = (int)input.ReadByte();
                OnAvatar(avatar, input.ReadString());
                break;
            case ServerMessageId.TablePrivacy:
                var privateTableNumber = input.ReadUnsignedByte();
                int privacy = input.ReadByte();

                if (Tables[privateTableNumber] is { } privateTable)
                {
                    privateTable.Privacy = privacy;
                    privateTable.Client?.OnPrivacyChanged(privacy);
                    TableChanged?.Invoke(privateTable);
                    TablePrivacyChanged?.Invoke(privateTable);
                }

                break;
            case ServerMessageId.Booted:
                var bootedFrom = input.ReadUnsignedByte();
                var host = input.ReadString();
                LeaveTable(bootedFrom);
                Booted?.Invoke(bootedFrom, host);
                break;
            case ServerMessageId.Seat:
                var seatTableNumber = input.ReadUnsignedByte();
                int seat = input.ReadByte();
                OnSeat(seatTableNumber, seat, input.ReadString());
                break;
            case ServerMessageId.PlayerLeft:
                if (GetPlayer(input.ReadString()) is { } leaving)
                {
                    _players.Remove(leaving.Name);
                    PlayerLeft?.Invoke(leaving);
                }

                break;
            case ServerMessageId.InvitationDeclined:
                var decliner = GetPlayer(input.ReadString());
                var reason = input.ReadString();

                if (decliner is { HasSentInvitation: true })
                {
                    decliner.HasSentInvitation = false;
                    InvitationDeclined?.Invoke(decliner, reason);
                }

                break;
            case ServerMessageId.PublicFlags:
                var flagged = input.ReadString();
                OnPublicFlags(flagged, input.ReadInt());
                break;
            case ServerMessageId.Information:
                var informed = GetPlayer(input.ReadString());
                var profile = input.ReadString();
                var idle = input.ReadInt();

                if (informed is not null)
                {
                    Information?.Invoke(informed, profile, idle);
                }

                break;
            case ServerMessageId.Friends:
                OnFriends(ReadNames(input));
                break;
            case ServerMessageId.PrivateChat:
                var from = input.ReadString();
                var message = input.ReadString();

                if (!IsIgnored(from) && (!InstantMessagesFromFriendsOnly || Friends.Contains(from)))
                {
                    PrivateMessage?.Invoke(from, message);
                }

                break;
            case ServerMessageId.Ignored:
                OnIgnored(ReadNames(input));
                break;
            case ServerMessageId.FriendsOnly:
                InstantMessagesFromFriendsOnly = input.ReadBoolean();
                InstantMessagesFromFriendsOnlyChanged?.Invoke(InstantMessagesFromFriendsOnly);
                break;
            case ServerMessageId.Preference:
                var key = input.ReadString();
                OnPreference(key, input.ReadString());
                break;
            case ServerMessageId.Invited:
                var inviteTableNumber = input.ReadUnsignedByte();

                if (GetPlayer(input.ReadString()) is { } inviter && !IsIgnored(inviter.Name) && Tables[inviteTableNumber] is { } inviteTable)
                {
                    inviteTable.Invited = true;
                    inviteTable.Client?.OnInvited();
                    Invited?.Invoke(inviteTable, inviter);
                }

                break;
            case ServerMessageId.Rating:
                var rated = input.ReadString();
                OnRating(rated, input.ReadInt());
                break;
            case ServerMessageId.RoomSnapshot:
                ApplySnapshot(input);
                break;
            case ServerMessageId.PlayerArrived:
                var arrived = input.ReadString();
                int arrivedAvatar = input.ReadByte();
                var arrivedFlags = ReadPublicFlags(input);
                var arrivedRating = input.ReadInt();
                OnArrived(arrived, arrivedAvatar, arrivedFlags);
                OnRating(arrived, arrivedRating);
                break;
            case >= ServerMessageId.TableLog:
                // A table message: the table's number, then its fields.
                Tables[input.ReadUnsignedByte()]?.Client?.Handle(id, input);
                break;
            default:
                throw new InvalidDataException($"Illegal command: {id}");
        }
    }

    /// <summary>
    /// Everything about the room, on entering it. Applied in the order the original server sent the same things as
    /// separate messages, raising the same events.
    /// </summary>
    private void ApplySnapshot(WireReader input)
    {
        var others = new string[input.ReadCount(input.Remaining)];

        for (var i = 0; i < others.Length; i++)
        {
            others[i] = input.ReadString();
            int avatar = input.ReadByte();
            OnArrived(others[i], avatar, ReadPublicFlags(input));
        }

        int myAvatar = input.ReadByte();
        OnArrived(MyName!, myAvatar, ReadPublicFlags(input));

        var tables = input.ReadCount(input.Remaining);

        for (var i = 0; i < tables; i++)
        {
            var number = input.ReadUnsignedByte();
            OnTableOpened(number, ReadProperties(input));
            var watchers = input.ReadCount(input.Remaining);

            for (var j = 0; j < watchers; j++)
            {
                DoJoinTable(GetPlayer(input.ReadString()), number);
            }

            var seated = input.ReadCount(input.Remaining);

            for (var j = 0; j < seated; j++)
            {
                int seat = input.ReadByte();
                OnSeat(number, seat, input.ReadString());
            }
        }

        DoSystemMessage(input.ReadString());
        var myRating = input.ReadInt();
        OnRating(MyName!, myRating);

        foreach (var other in others)
        {
            OnRating(other, input.ReadInt());
        }

        OnRating(MyName!, input.ReadInt());
        OnFriends(ReadNames(input));
        OnIgnored(ReadNames(input));
        var preferences = input.ReadCount(input.Remaining);

        for (var i = 0; i < preferences; i++)
        {
            var key = input.ReadString();
            OnPreference(key, input.ReadString());
        }

        Flags = input.ReadLong();
        FlagsChanged?.Invoke(Flags);
    }

    /// <summary>The public flags, if the server shows them (null if not).</summary>
    private static int? ReadPublicFlags(WireReader input) => input.ReadBoolean() ? input.ReadInt() : null;

    private static List<string> ReadNames(WireReader input)
    {
        var count = input.ReadCount(input.Remaining);
        var names = new List<string>(count);

        for (var i = 0; i < count; i++)
        {
            names.Add(input.ReadString());
        }

        return names;
    }

    // Filled in the order received (the original read them into a hash table of initial capacity 7).
    private static Dictionary<string, string> ReadProperties(WireReader input)
    {
        var count = input.ReadCount(input.Remaining);
        var entries = new List<KeyValuePair<string, string>>(count);

        for (var i = 0; i < count; i++)
        {
            var key = input.ReadString();
            entries.Add(KeyValuePair.Create(key, input.ReadString()));
        }

        return WirePropertyOrder.Create(entries, 7);
    }

    /// <summary>Someone in the room, as the original announced them: they entered, their public flags if shown, their avatar.</summary>
    private void OnArrived(string name, int avatar, int? publicFlags)
    {
        DoIdEnter(name, name);

        if (publicFlags is { } flags)
        {
            OnPublicFlags(name, flags);
        }

        OnAvatar(avatar, name);
    }

    private void OnAlert(string alert)
    {
        _lastAlert = alert;
        Alert?.Invoke(alert);
    }

    private void OnChat(string name, string text)
    {
        if (GetPlayer(name) is { } player && !IsIgnored(player.Name))
        {
            Chat?.Invoke(player, text);
        }
    }

    private void OnTableClosed(int table)
    {
        if (Tables[table] is { } closed)
        {
            Tables[table] = null;
            TableRemoved?.Invoke(closed);
        }
    }

    private void OnTableOpened(int table, Dictionary<string, string> properties)
    {
        var info = new TableInfo(table, properties, -1);
        Tables[table] = info;
        TableAdded?.Invoke(info);
    }

    private void OnAvatar(int avatar, string name)
    {
        if (GetPlayer(name) is { } changed)
        {
            changed.Avatar = avatar;
            PlayerChanged?.Invoke(changed);
            AvatarChanged?.Invoke(changed);

            foreach (var tableInfo in changed.Tables)
            {
                tableInfo.Client?.OnPlayerChanged(changed);
            }
        }
    }

    /// <summary>Someone sat down or stood up ("" = empty seat).</summary>
    private void OnSeat(int table, int seat, string sitter)
    {
        if (Tables[table] is { } seatTable && seat >= 0 && seat < seatTable.SeatCount)
        {
            seatTable.Seats[seat] = _players.GetValueOrDefault(sitter);
            TableChanged?.Invoke(seatTable);
            SeatChanged?.Invoke(seatTable, seat, sitter);
        }
    }

    private void OnPublicFlags(string name, int flags)
    {
        if (GetPlayer(name) is { } player)
        {
            var oldFlags = player.PublicFlags;
            player.PublicFlags = flags;
            PlayerChanged?.Invoke(player);
            PublicFlagsChanged?.Invoke(player, oldFlags);
        }
    }

    private void OnFriends(List<string> friends)
    {
        var oldFriends = Friends;
        Friends = friends;
        FriendsChanged?.Invoke(friends, oldFriends);
    }

    private void OnIgnored(List<string> names)
    {
        foreach (var ignored in names)
        {
            _ignoredNames.Add(ignored);
            IgnoredAdded?.Invoke(ignored);
        }
    }

    private void OnPreference(string key, string value)
    {
        _preferences[key] = value;
        PreferenceChanged?.Invoke(key, value);
    }

    private void OnRating(string name, int rating)
    {
        if (GetPlayer(name) is { } player)
        {
            player.Rating = rating;
            PlayerChanged?.Invoke(player);
            RatingChanged?.Invoke(player);
        }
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
    internal string Text(TextId id, string fallback) => _options.Strings?.TryGet(id) ?? fallback;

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

    // ---- commands ----

    /// <summary>Sends <paramref name="message"/> (nothing once the room is closed).</summary>
    internal void Send(ClientMessage message)
    {
        if (State is RoomState.Closed)
        {
            return;
        }

        _outgoing.Clear();
        message.Write(_outgoing);
        _send(_outgoing.ToArray());
    }

    private bool InRoom => State == RoomState.InRoom;

    public void SendChat(string text)
    {
        if (InRoom)
        {
            Send(new ClientMessage.Chat(text));
        }
    }

    public void SendPrivateMessage(string name, string text)
    {
        if (InRoom)
        {
            Send(new ClientMessage.PrivateChat(name, text));
        }
    }

    public void RequestInformation(string name)
    {
        if (InRoom)
        {
            Send(new ClientMessage.Information(name));
        }
    }

    public void Ping(string name)
    {
        if (InRoom)
        {
            Send(new ClientMessage.Ping(name));
        }
    }

    // Table numbers and seats are a byte on the wire: as the original wrote them, only the low 8 bits go.

    public void JoinTable(int number)
    {
        if (InRoom)
        {
            Send(new ClientMessage.JoinTable((byte)number));
        }
    }

    public void LeaveTable(int number)
    {
        if (InRoom)
        {
            Send(new ClientMessage.LeaveTable((byte)number));
        }
    }

    /// <summary>
    /// Joins a table and takes a seat (the table list's "sit" button: the original sent both at once).
    /// </summary>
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
            Send(new ClientMessage.Sit((byte)number, (sbyte)seat));
        }
    }

    public void CreateTable(TableOptions options) => CreateTable(options.ToProperties());

    public void CreateTable(IReadOnlyDictionary<string, string> properties)
    {
        if (InRoom)
        {
            Send(new ClientMessage.NewTable(properties.ToList()));
        }
    }

    public void PlayNow()
    {
        if (InRoom)
        {
            Send(new ClientMessage.PlayNow());
        }
    }

    public void Watch(string name)
    {
        if (InRoom)
        {
            Send(new ClientMessage.Watch(name));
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

        Send(new ClientMessage.Invite((byte)table, name));
    }

    public void Boot(int table, string name)
    {
        if (InRoom)
        {
            Send(new ClientMessage.Boot((byte)table, name));
        }
    }

    public void DeclineInvitation(string name, string reason)
    {
        if (InRoom)
        {
            Send(new ClientMessage.DeclineInvitation(name, reason));
        }
    }

    public void SetDeclineAllInvitations(bool decline)
    {
        if (InRoom)
        {
            Send(new ClientMessage.DeclineAllInvitations(decline));
        }
    }

    public void SetInstantMessagesFromFriendsOnly(bool friendsOnly)
    {
        InstantMessagesFromFriendsOnly = friendsOnly;

        if (InRoom)
        {
            Send(new ClientMessage.FriendsOnly(friendsOnly));
        }
    }

    /// <summary>Refuses to ignore yourself.</summary>
    public bool Ignore(string name)
    {
        if (name == MyName)
        {
            return false;
        }

        _ignoredNames.Add(name);

        if (InRoom)
        {
            Send(new ClientMessage.Ignore(name));
        }

        return true;
    }

    public void Unignore(string name)
    {
        _ignoredNames.Remove(name);

        if (InRoom)
        {
            Send(new ClientMessage.Unignore(name));
        }
    }

    public void ChangeAvatar(int avatar)
    {
        if (InRoom)
        {
            Send(new ClientMessage.SetAvatar((byte)avatar));
        }
    }

    /// <summary>Stores a preference on the server (it echoes it back).</summary>
    public void SetPreference(string key, string value)
    {
        _preferences[key] = value;

        if (InRoom)
        {
            Send(new ClientMessage.SetPreference(key, value));
        }
    }

    public void SetPreference(string key, bool value) => SetPreference(key, value ? "1" : "0");

    public bool SoundEnabled => _preferences.GetValueOrDefault("games_common_sound") == "1";

    /// <summary>Admins only: ban a player for <paramref name="minutes"/> (-1 = forever).</summary>
    public void Ban(string name, int minutes, string reason)
    {
        if (InRoom)
        {
            Send(new ClientMessage.Ban(name, minutes, reason));
        }
    }

    /// <summary>Admins only: block a player's chat.</summary>
    public void Mute(string name, int minutes, string reason)
    {
        if (InRoom)
        {
            Send(new ClientMessage.Mute(name, minutes, reason));
        }
    }

    /// <summary>Reports an error to the server, for its log (as the original client did).</summary>
    public void ReportError(string text)
    {
        if (InRoom)
        {
            Send(new ClientMessage.ErrorReport(text));
        }
    }

    /// <summary>Leaves the room.</summary>
    public void Exit()
    {
        if (InRoom)
        {
            Send(new ClientMessage.Exit());
        }

        State = RoomState.Closed;
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Yport} ({State}, {_players.Count} players)");
}
