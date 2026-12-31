using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using YPool.Client.Core.Text;
using YPool.Common.Pool.Kernel;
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
    /// <summary>
    /// The rules' clock starts this much ahead of the caller's, in milliseconds, so that nothing the server tells of ("two minutes ago")
    /// began before 0.
    /// </summary>
    private const long ClockStart = 3_600_000;

    private readonly Action<byte[]> _send;
    private readonly PlayerNumbers _numbers = new();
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

    /// <summary>The number of our login, for coming back after the line has broken (<see cref="GameCredentials.CarriesOn"/>).</summary>
    public long LoginNumber { get; private set; }

    public Player? Me => MyName is null ? null : _players.GetValueOrDefault(MyName);

    /// <summary>The number the rules know us by (<see cref="TableInfo.State"/>). Each screen numbers the players for itself.</summary>
    public int MyNumber => _numbers.Of(MyName ?? "");

    /// <summary>The name behind a number in <see cref="TableInfo.State"/>, or nothing.</summary>
    public string NameOf(int player) => _numbers.NameOf(player);

    /// <summary>The player behind a number, or null if they aren't in the room.</summary>
    public Player? PlayerOf(int player) => GetPlayer(NameOf(player));

    /// <summary>Which run of the server this is.</summary>
    public long Epoch { get; private set; }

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

    /// <summary>
    /// We are out of the room, or couldn't come in: why, and what the server says about it. Told once, and not when we leave ourselves.
    /// </summary>
    public event Action<RoomExit, string>? ShownOut;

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
    public event Action<TableInfo, string, string>? InvitationDeclined;

    /// <summary>The host booted us from a table: table number and host name.</summary>
    public event Action<int, string>? Booted;

    /// <summary>The server refused what we asked of a table: its number, what, why, and whom it was about.</summary>
    public event Action<int, TableCommandKind, Refusal, string>? Refused;

    /// <summary>A game that concerns us has ended. Each is told once, even if it ended while we were away.</summary>
    public event Action<GameNews>? GameEnded;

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

        if (id == ServerMessageId.ShownOut)
        {
            var why = (RoomExit)input.ReadUnsignedByte();
            OnShownOut(why, input.ReadString());

            return;
        }

        switch (State)
        {
            case RoomState.Opening:
                // The room is open: log in.
                if (id != ServerMessageId.RoomReady)
                {
                    throw new InvalidDataException("Error in startup protocol");
                }

                Send(new ClientMessage.Login(
                    Credentials.Cookie, Credentials.SessionToken, _options.ReportedAgent, _options.InternationalCode, Credentials.CarriesOn, Credentials.Screen));
                State = RoomState.LoggingIn;
                break;
            case RoomState.LoggingIn:
                if (id != ServerMessageId.LoggedIn)
                {
                    throw new InvalidDataException($"Expected the login's answer, got {id}");
                }

                MyName = input.ReadString();
                LoginNumber = input.ReadLong();
                State = RoomState.InRoom;
                LoggedIn?.Invoke(MyName);
                break;
            default:
                Handle(id, input);
                break;
        }
    }

    /// <summary>We are out of the room, and at none of its tables. Nothing more comes from it.</summary>
    internal void OnShownOut(RoomExit why, string text)
    {
        if (State == RoomState.Closed)
        {
            return;
        }

        State = RoomState.Closed;

        foreach (var tableInfo in Tables)
        {
            tableInfo?.Client?.Close();
        }

        ShownOut?.Invoke(why, text);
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
            case ServerMessageId.PingDispatched:
                PingDispatched?.Invoke(input.ReadString());
                break;
            case ServerMessageId.SystemMessage:
                DoSystemMessage(input.ReadString());
                break;
            case ServerMessageId.TableOpened:
                OnTableOpened(input);
                break;
            case ServerMessageId.Avatar:
                var avatar = (int)input.ReadByte();
                OnAvatar(avatar, input.ReadString());
                break;
            case ServerMessageId.PlayerLeft:
                if (GetPlayer(input.ReadString()) is { } leaving)
                {
                    _players.Remove(leaving.Name);
                    PlayerLeft?.Invoke(leaving);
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
            case ServerMessageId.Table:
                if (Tables[input.ReadUnsignedByte()] is { } changedTable)
                {
                    OnTable(changedTable, input, isInside: true);
                }

                break;
            case ServerMessageId.Refused:
                var refusedAt = input.ReadUnsignedByte();
                var refused = (TableCommandKind)input.ReadByte();
                var why = (Refusal)input.ReadByte();
                var about = input.ReadString();
                Tables[refusedAt]?.Client?.OnRefused(refused, why, about);
                Refused?.Invoke(refusedAt, refused, why, about);
                break;
            case ServerMessageId.Notice:
                var noticeTable = input.ReadUnsignedByte();
                var notice = (Notice)input.ReadByte();
                var noticeFrom = input.ReadString();
                OnNotice(noticeTable, notice, noticeFrom, input.ReadString());
                break;
            case ServerMessageId.GameResult:
                OnGameResult(input);
                break;
            case >= ServerMessageId.TableLog and <= ServerMessageId.Cue:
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
            OnTable(OnTableOpened(input), input, isInside: false);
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
        Epoch = input.ReadLong();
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
        Alert?.Invoke(alert);
    }

    private void OnChat(string name, string text)
    {
        if (GetPlayer(name) is { } player && !IsIgnored(player.Name))
        {
            Chat?.Invoke(player, text);
        }
    }

    private void OnTableClosed(int number)
    {
        if (Tables[number] is not { } table)
        {
            return;
        }

        Show(table, table.State with
        {
            There = [],
            Seat0 = TableRules.Idle(TableRules.Nobody),
            Seat1 = TableRules.Idle(TableRules.Nobody),
        }, null);
        Tables[number] = null;
        TableRemoved?.Invoke(table);
    }

    private TableInfo OnTableOpened(WireReader input)
    {
        var number = input.ReadUnsignedByte();
        var opening = input.ReadInt();
        var settings = TableWire.ReadSettings(input);
        var info = new TableInfo(number, opening, settings, input.ReadString());

        // The server says when one closes. If that got lost, the one before it is gone all the same.
        OnTableClosed(number);
        Tables[number] = info;
        TableAdded?.Invoke(info);

        return info;
    }

    /// <summary>A table as it is now, and for someone who is there what became of the balls.</summary>
    private void OnTable(TableInfo table, WireReader input, bool isInside)
    {
        var state = TableWire.ReadTable(input, table.Settings, MyNumber, _numbers, RulesNow);
        Show(table, state, isInside && state.There.Contains(MyNumber) ? ReadNews(table, state, input) : null);
    }

    private static TableNews ReadNews(TableInfo table, TableState state, WireReader input)
    {
        var news = (BallsNews)input.ReadByte();

        switch (news)
        {
            case BallsNews.Struck:
                int ball = input.ReadByte();
                var tip = TableWire.ReadVec(input);
                var offset = TableWire.ReadVec(input);

                return new TableNews(state, news, ball, new Aim(tip, offset, input.ReadByte(), default), default, default, false);
            case BallsNews.Stopped or BallsNews.Now:
                var isRolling = TableWire.ReadBalls(input, table.Settings.Kind, out var balls, out var rail);

                return new TableNews(state, news, -1, default, balls, rail, isRolling);
            default:
                return new TableNews(state, BallsNews.None, -1, default, default, default, false);
        }
    }

    /// <summary>The room's picture of a table changes to <paramref name="state"/>, one step after another as they were asked for.</summary>
    private void Show(TableInfo table, TableState state, TableNews? news)
    {
        var before = table.State;
        table.State = state;

        for (var seat = 0; seat < table.SeatCount; seat++)
        {
            if (table.Seats[seat] is { } sat && TableRules.SeatAt(state, seat).Sitter != _numbers.Of(sat.Name))
            {
                Seat(table, seat, null);
            }
        }

        foreach (var player in before.There.Except(state.There))
        {
            Leave(table, NameOf(player));
        }

        foreach (var player in state.There.Except(before.There))
        {
            if (PlayerOf(player) is { } came)
            {
                Join(table, came);
            }
        }

        for (var seat = 0; seat < table.SeatCount; seat++)
        {
            if (table.Seats[seat] is null && PlayerOf(TableRules.SeatAt(state, seat).Sitter) is { } sitter)
            {
                Seat(table, seat, sitter);
            }
        }

        if (state.Privacy != before.Privacy)
        {
            TablePrivacyChanged?.Invoke(table);
        }

        if (news is not null)
        {
            table.Client?.Receive(news);
        }

        // Once we know all of it there, if we are.
        TableChanged?.Invoke(table);
    }

    private void Seat(TableInfo table, int seat, Player? player)
    {
        table.Seats[seat] = player;
        TableChanged?.Invoke(table);
        SeatChanged?.Invoke(table, seat, player?.Name ?? "");
    }

    private void Join(TableInfo table, Player player)
    {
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

            JoinedTable?.Invoke(client);
        }
        else
        {
            table.Client?.OnPlayerJoined(player);
        }

        TableChanged?.Invoke(table);
        PlayerJoinedTable?.Invoke(player, table);
    }

    private void Leave(TableInfo table, string name)
    {
        // They may have left the room meanwhile.
        if (table.Watchers.Find(watcher => watcher.Name == name) is not { } player)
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

    private void OnNotice(int number, Notice notice, string name, string text)
    {
        if (Tables[number] is not { } table)
        {
            return;
        }

        switch (notice)
        {
            case Notice.Invited:
                if (GetPlayer(name) is { } inviter && !IsIgnored(name))
                {
                    Invited?.Invoke(table, inviter);
                }

                break;
            case Notice.Declined:
                InvitationDeclined?.Invoke(table, name, text);
                break;
            case Notice.Booted:
                Booted?.Invoke(number, name);
                break;
            case Notice.WontCancel:
                table.Client?.OnCancelRefused(name);
                break;
        }
    }

    /// <summary>A game has ended: the server hears that we know, and we are told if we hadn't been yet.</summary>
    private void OnGameResult(WireReader input)
    {
        var number = input.ReadLong();
        var table = input.ReadUnsignedByte();
        input.ReadInt();
        input.ReadInt();
        var player0 = input.ReadString();
        var player1 = input.ReadString();
        int winner = input.ReadByte();
        var news = new GameNews(table, player0, player1, winner, input.ReadBoolean());
        Send(new ClientMessage.ResultHeard(number));

        if (_options.Results.Add(MyName!, Yport, Epoch, number))
        {
            GameEnded?.Invoke(news);
        }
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
                tableInfo.Client?.OnAvatar(changed);
            }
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

    public bool IsIgnored(string name) => _ignoredNames.Contains(name);

    /// <summary>A string from the legacy dictionary, or <paramref name="fallback"/> without one.</summary>
    internal string Text(TextId id, string fallback) => _options.Strings?.TryGet(id) ?? fallback;

    // ---- time ----

    /// <summary>The caller's clock in milliseconds (set by <see cref="Tick"/>).</summary>
    public long NowMilliseconds { get; private set; }

    /// <summary>The same time as the rules count it, for this screen's <see cref="TableInfo.State"/>s.</summary>
    internal long RulesNow => NowMilliseconds + ClockStart;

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

    /// <summary>Asks the server for something, for the table as it is open now.</summary>
    /// <returns>Whether it was sent: not if there is no such table.</returns>
    private bool Ask(int number, TableCommandKind kind, int choice = 0, string other = "", string reason = "")
    {
        if (!InRoom || number < 0 || number >= Tables.Length || Tables[number] is not { } table)
        {
            return false;
        }

        Send(new ClientMessage.Ask(number, kind, table.State.Opening, table.State.GameNumber, table.State.Turn, other, choice, false) { Reason = reason });

        return true;
    }

    /// <summary>Who has invited us to a table, as long as the invitation counts.</summary>
    public IReadOnlyList<string> InvitersTo(TableInfo table) =>
        [.. table.State.Invitations.GetValueOrDefault(MyNumber, ImmutableHashSet<int>.Empty).Select(NameOf).Order(StringComparer.Ordinal)];

    /// <summary>Whether we could come to a table now, as far as this screen can tell (not if we are there).</summary>
    public bool MayCome(TableInfo table) => IsOpen(table) && Offers(table, table.State, TableCommandKind.Come, 0);

    /// <summary>Whether we could take a seat now, coming to the table first if need be.</summary>
    public bool MayComeAndSit(TableInfo table, int seat)
    {
        if (table.Client is { } client)
        {
            return client.MayAsk(TableCommandKind.Sit, seat);
        }

        return MayCome(table) && Offers(table, table.State with { There = [.. table.State.There, MyNumber] }, TableCommandKind.Sit, seat);
    }

    private bool Offers(TableInfo table, TableState state, TableCommandKind kind, int choice) =>
        Screens.Offers(state, new TableCommand(kind, MyNumber, table.State.Opening, 0, 0, TableRules.Nobody, choice, false), true, 0);

    private bool IsOpen(TableInfo table) => InRoom && Tables[table.Number] == table;

    /// <summary>Every table number is taken.</summary>
    public bool IsFull => Array.IndexOf(Tables, null, 1) < 0;

    public void JoinTable(int number) => Ask(number, TableCommandKind.Come);

    public void LeaveTable(int number) => Ask(number, TableCommandKind.Leave);

    /// <summary>Comes to a table, unless we're there, and takes a seat (the table list's "sit" button: the original sent both at once).</summary>
    public void JoinAndSit(int number, int seat)
    {
        if (number >= 0 && number < Tables.Length && Tables[number] is { Client: null })
        {
            JoinTable(number);
        }

        Sit(number, seat);
    }

    /// <summary>Takes a seat at a table, even before the server has confirmed we joined it.</summary>
    public void Sit(int number, int seat) => Ask(number, TableCommandKind.Sit, seat);

    public void CreateTable(TableOptions options)
    {
        if (InRoom)
        {
            Send(new ClientMessage.NewTable(options.ToSettings(), options.Description?.Trim() ?? ""));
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

    public void Invite(int table, string name) => Ask(table, TableCommandKind.Invite, other: name);

    public void Boot(int table, string name) => Ask(table, TableCommandKind.Boot, other: name);

    /// <summary>Says yes to an invitation, which brings us to the table.</summary>
    public void AcceptInvitation(int table) => Ask(table, TableCommandKind.Accept);

    public void DeclineInvitation(int table, string reason) => Ask(table, TableCommandKind.Decline, reason: reason);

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
