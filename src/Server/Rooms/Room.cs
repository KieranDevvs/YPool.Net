using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;
using YPool.Data;

namespace YPool.Server.Rooms;

/// <summary>
/// A lobby room with its players and 255
/// tables (table 0 is a hidden placeholder that absorbs table commands from players who aren't at the table).
/// </summary>
public sealed class Room
{
    public const int TableCount = 256;

    private readonly Lobby _lobby;
    private readonly List<ClientSession> _ids = [];
    private readonly Dictionary<string, ClientSession> _idTable = new(StringComparer.Ordinal);

    internal Room(Lobby lobby, int index, PoolRoom row)
    {
        _lobby = lobby;
        Index = index;
        Yport = row.Name;
        Label = row.Label ?? row.Name;
        WelcomeText = row.WelcomeMessage;
        Tables = new Table[TableCount];

        for (var i = 0; i < Tables.Length; i++)
        {
            Tables[i] = new PoolTable(this, i);
        }

        Tables[0].Open(null, new Dictionary<string, string>());
    }

    internal Lobby Lobby => _lobby;

    /// <summary>The port index clients address this room by (its position in the room list).</summary>
    public int Index { get; }

    public string Yport { get; }

    public string Label { get; }

    public string WelcomeText { get; }

    public IReadOnlyList<ClientSession> Ids => _ids;

    public Table[] Tables { get; }

    public ClientSession? GetId(string? name) => name is not null && _idTable.TryGetValue(name, out var id) ? id : null;

    /// <summary>Sends <paramref name="message"/> to everyone in the room.</summary>
    /// <remarks>
    /// Iterates the live list: sending only queues bytes and never changes who is in the room.
    /// </remarks>
    public void Broadcast(ServerMessage message)
    {
        var bytes = message.Span;

        foreach (var id in _ids)
        {
            id.Send(bytes);
        }
    }

    /// <summary>
    /// A logged-in player enters. They're told about everyone and every table, then get their welcome, the ratings,
    /// their lists, preferences and flags, all in one <see cref="ServerMessageId.RoomSnapshot"/>; everyone else gets
    /// one <see cref="ServerMessageId.PlayerArrived"/>. The client applies them as the separate messages the original
    /// sent, in the same order.
    /// </summary>
    internal void AddId(ClientSession id, IReadOnlyList<KeyValuePair<string, string>> preferences)
    {
        if (id.Profile is null || id.Name is null)
        {
            id.Close();
            return;
        }

        var name = id.Name;

        if (_idTable.TryGetValue(name, out var previous))
        {
            Alert(previous, "A new connection has established with your login on the room");
            previous.Close();
            Alert(id, "Your previous connection has been closed");
        }

        var defaultWelcome = $"Welcome to room {Label}";
        var welcome = defaultWelcome;
        var extra = WelcomeText.Trim();

        if (extra.Length != 0 && !extra.Equals(defaultWelcome, StringComparison.OrdinalIgnoreCase))
        {
            welcome += $"\r\n{extra}";
        }

        // Tables whose watchers or players left without leaving them are tidied first, so the snapshot shows them as
        // everyone else now sees them. (The original tidied each table as it described it to the newcomer.)
        for (var i = 1; i < Tables.Length; i++)
        {
            Tables[i].PruneStaleState();
        }

        using var snapshot = ServerMessage.Create(ServerMessageId.RoomSnapshot);

        // Everyone already here: name, avatar and public flags.
        snapshot.Count(_ids.Count);

        foreach (var other in _ids)
        {
            snapshot.Text(other.Name!).Byte(other.Avatar);
            PublicFlags(snapshot, other);
        }

        _ids.Add(id);
        _idTable[name] = id;
        _lobby.Database.SetRoomOccupancy(Yport, _ids.Count);

        // Themselves.
        snapshot.Byte(id.Avatar);
        PublicFlags(snapshot, id);

        // Everyone else hears of them (and their rating) in one message.
        using (var arrived = ServerMessage.Create(ServerMessageId.PlayerArrived).Text(name).Byte(id.Avatar))
        {
            PublicFlags(arrived, id);
            arrived.Int(RatingOnTheWire(id.Rating));
            var bytes = arrived.Span;

            foreach (var other in _ids)
            {
                if (!ReferenceEquals(other, id))
                {
                    other.Send(bytes);
                }
            }
        }

        // The tables in play: number, properties, watchers, then who sits where.
        var tablesInPlay = 0;

        for (var i = 1; i < Tables.Length; i++)
        {
            tablesInPlay += Tables[i].IsFree ? 0 : 1;
        }

        snapshot.Count(tablesInPlay);

        for (var i = 1; i < Tables.Length; i++)
        {
            var table = Tables[i];

            if (table.IsFree)
            {
                continue;
            }

            snapshot.Byte(table.Number).Properties(table.Properties!);
            snapshot.Count(table.Ids.Count);

            foreach (var member in table.Ids)
            {
                snapshot.Text(member.Name!);
            }

            var sits = table.Sits;
            var seated = 0;

            foreach (var sit in sits)
            {
                seated += sit?.Name is null ? 0 : 1;
            }

            snapshot.Count(seated);

            for (var seat = 0; seat < sits.Length; seat++)
            {
                if (sits[seat]?.Name is { } sitName)
                {
                    snapshot.Byte(seat).Text(sitName);
                }
            }
        }

        // The welcome; their rating; everyone's ratings (theirs last); their lists, preferences and flags.
        snapshot.Text(welcome).Int(RatingOnTheWire(id.Rating));

        foreach (var other in _ids)
        {
            snapshot.Int(RatingOnTheWire(other.Rating));
        }

        snapshot.Names(id.Friends).Names(id.IgnoredNames).Count(preferences.Count);

        foreach (var (key, value) in preferences)
        {
            snapshot.Text(key).Text(value);
        }

        snapshot.Long(id.Flags);
        id.Send(snapshot);
    }

    /// <summary>Whether the player's public flags are shown (All-Star members), and if so the flags.</summary>
    private static void PublicFlags(ServerMessage message, ClientSession id)
    {
        message.Bool(id.IsAllStarMember);

        if (id.IsAllStarMember)
        {
            message.Int(id.MoreFlags);
        }
    }

    // ---- messages to one player ----

    public void Alert(ClientSession id, string message)
    {
        using var alert = ServerMessage.Create(ServerMessageId.Alert).Text(message);
        id.Send(alert);
    }

    public void BlueMessage(ClientSession id, string message)
    {
        using var blue = ServerMessage.Create(ServerMessageId.SystemMessage).Text(message);
        id.Send(blue);
    }

    public void Boot(ClientSession id, int number, string name)
    {
        using var boot = ServerMessage.Create(ServerMessageId.Booted, number).Text(name);
        id.Send(boot);
    }

    public static ServerMessage RatingMessage(string name, int rating) => ServerMessage.Create(ServerMessageId.Rating).Text(name).Int(RatingOnTheWire(rating));

    /// <summary>A rating as clients are told it: 16 bits, as the original sent it (ratings never need more).</summary>
    private static int RatingOnTheWire(int rating) => (short)rating;

    public static ServerMessage AvatarMessage(byte avatar, string name) => ServerMessage.Create(ServerMessageId.Avatar).Byte(avatar).Text(name);

    public static ServerMessage PublicFlagsMessage(string name, int flags) => ServerMessage.Create(ServerMessageId.PublicFlags).Text(name).Int(flags);

    public void ChangeFlags(ClientSession id, long value)
    {
        using var flags = ServerMessage.Create(ServerMessageId.Flags).Long(value);
        id.Send(flags);
    }

    public void ChangeIdProperty(ClientSession id, string key, string value)
    {
        using var preference = ServerMessage.Create(ServerMessageId.Preference).Text(key).Text(value);
        id.Send(preference);
    }

    public void DeclineInvite(ClientSession id, string name, string reason)
    {
        using var declined = ServerMessage.Create(ServerMessageId.InvitationDeclined).Text(name).Text(reason);
        id.Send(declined);
    }

    // Room-wide notices are built once and sent to everyone (the same bytes for each player).

    public static ServerMessage DoneTableMessage(int table) => ServerMessage.Create(ServerMessageId.TableClosed, table);

    public static ServerMessage JoinTableMessage(string name, int table) => ServerMessage.Create(ServerMessageId.PlayerJoinedTable).Text(name).Byte(table);

    public static ServerMessage LeaveTableMessage(string name, int table) => ServerMessage.Create(ServerMessageId.PlayerLeftTable).Text(name).Byte(table);

    public static ServerMessage MakeTableMessage(int number, IReadOnlyDictionary<string, string> properties) =>
        ServerMessage.Create(ServerMessageId.TableOpened, number).Properties(properties);

    public static ServerMessage SeatMessage(int number, int sitIndex, string name) =>
        ServerMessage.Create(ServerMessageId.Seat, number).Byte(sitIndex).Text(name);

    public void SendInstantMessagesFromFriendsOnly(ClientSession id, bool flag)
    {
        using var friendsOnly = ServerMessage.Create(ServerMessageId.FriendsOnly).Bool(flag);
        id.Send(friendsOnly);
    }

    public void Information(ClientSession id, string name, string profile, int idle)
    {
        using var information = ServerMessage.Create(ServerMessageId.Information).Text(name).Text(profile).Int(idle);
        id.Send(information);
    }

    public void Invite(ClientSession id, string name, int table)
    {
        using var invite = ServerMessage.Create(ServerMessageId.Invited, table).Text(name);
        id.Send(invite);
    }

    // ---- commands ----

    /// <summary>One command from a player in the room.</summary>
    internal void Handle(ClientSession id, ClientMessage message)
    {
        if (message is not ClientMessage.Pong)
        {
            id.LastRequestTime = _lobby.NowMilliseconds;
        }

        // Table commands first: they are most of what arrives (every aim update).
        if (message is ClientMessage.TableCommand command)
        {
            var table = Tables[command.Table];

            // Commands for a table the player isn't at go to the placeholder, which ignores most of them.
            if (!table.IsFree)
            {
                (table.Ids.Contains(id) ? table : Tables[0]).Handle(id, command);
            }

            return;
        }

        switch (message)
        {
            case ClientMessage.Chat chat:
                DoChat(id, chat.Text);
                break;
            case ClientMessage.ErrorReport report:
                _lobby.LogClientError(id, report.Text);
                break;
            case ClientMessage.SetAvatar avatar:
                DoSetAvatar(id, avatar.Avatar);
                break;
            case ClientMessage.Ping ping:
                DoPing(id, ping.Name);
                break;
            case ClientMessage.Pong pong:
                DoPong(id, pong.Name);
                break;
            case ClientMessage.Information information:
                DoInformation(id, information.Name);
                break;
            case ClientMessage.JoinTable join:
                DoJoinTable(id, join.Table);
                break;
            case ClientMessage.LeaveTable leave:
                DoLeaveTable(id, leave.Table);
                break;
            case ClientMessage.NewTable newTable:
                DoMakeTable(id, TableProperties(newTable.Properties));
                break;
            case ClientMessage.Watch watch:
                DoWatch(id, watch.Name);
                break;
            case ClientMessage.PlayNow:
                DoPlayNow(id);
                break;
            case ClientMessage.DeclineInvitation decline:
                DoDeclineInvite(id, decline.Name, decline.Reason);
                break;
            case ClientMessage.Exit:
                id.Close();
                break;

            case ClientMessage.PrivateChat privateChat:
                DoPrivateChat(id, privateChat.Name, privateChat.Text);
                break;
            case ClientMessage.Ban ban:
                DoBan(id, ban.Name, ban.Minutes, ban.Reason);
                break;
            case ClientMessage.DeclineAllInvitations decline:
                id.DeclineAllInvitations = decline.Decline;
                break;
            case ClientMessage.Ignore ignore:
                id.IgnoredNames.Add(ignore.Name);
                break;
            case ClientMessage.Unignore unignore:
                id.IgnoredNames.Remove(unignore.Name);
                break;
            case ClientMessage.Mute mute:
                DoMute(id, mute.Name, mute.Minutes, mute.Reason);
                break;
            case ClientMessage.FriendsOnly friendsOnly:
                id.InstantMessagesFromFriendsOnly = friendsOnly.Enabled;
                SendInstantMessagesFromFriendsOnly(id, friendsOnly.Enabled);
                break;
            case ClientMessage.SetPreference preference:
                DoChangeIdProperty(id, preference.Key, preference.Value);
                break;
            default:
                throw new InvalidDataException($"Unexpected command in the room: {message.Id}");
        }
    }

    /// <summary>
    /// A new table's properties, in the order the original server kept them: the enumeration order of a
    /// <c>Hashtable</c> they were read into (its capacity their count), which is the order tables list them in.
    /// </summary>
    internal static Dictionary<string, string> TableProperties(IReadOnlyCollection<KeyValuePair<string, string>> properties) =>
        WirePropertyOrder.Create(properties, properties.Count);

    private bool Flooded(ClientSession id, FloodRecord record, string what, bool mute = false)
    {
        var time = record.Log(_lobby.NowMilliseconds);

        if (!record.IsFlood)
        {
            return false;
        }

        var at = DateTimeOffset.FromUnixTimeMilliseconds(time).UtcDateTime;

        if (mute)
        {
            id.NotifyMute(at, 30, what, "auto");
        }
        else
        {
            id.NotifyBan(at, 24 * 60, what, "auto");
        }

        return true;
    }

    internal bool CheckFlood(ClientSession id, FloodRecord record, string what, bool mute = false) => Flooded(id, record, what, mute);

    private void DoChat(ClientSession id, string message)
    {
        if (id.Ban is { Type: BanType.Mute })
        {
            return;
        }

        if (Flooded(id, id.ChatFlood, "chat flood", mute: true))
        {
            return;
        }

        var idName = id.Name!;
        using var packet = ServerMessage.Create(ServerMessageId.Chat).Text(idName).Text(message);
        var bytes = packet.Span;

        foreach (var other in _ids)
        {
            if (!other.IsIgnored(idName))
            {
                other.Send(bytes);
            }
        }
    }

    private void DoSetAvatar(ClientSession id, byte avatar)
    {
        if (Flooded(id, id.SetAvatarFlood, "set avatar flood"))
        {
            return;
        }

        if (!id.IsAllStarMember && avatar > 34)
        {
            id.Close();
            return;
        }

        id.Profile?.SetAvatar(avatar);
    }

    private void DoPing(ClientSession id, string name)
    {
        if (Flooded(id, id.PingFlood, "ping flood"))
        {
            return;
        }

        var target = GetId(name);

        if (target is null)
        {
            return;
        }

        using (var dispatched = ServerMessage.Create(ServerMessageId.PingDispatched).Text(name))
        {
            id.Send(dispatched);
        }

        using var pinged = ServerMessage.Create(ServerMessageId.Pinged).Text(id.Name!);
        target.Send(pinged);
    }

    private void DoPong(ClientSession id, string name)
    {
        if (Flooded(id, id.PongFlood, "pong flood"))
        {
            return;
        }

        if (GetId(name) is { } target)
        {
            using var answered = ServerMessage.Create(ServerMessageId.PingAnswered).Text(id.Name!);
            target.Send(answered);
        }
    }

    /// <summary>
    /// A player's information. The stats come from the database, so the reply is sent when they arrive.
    /// The original reported the requester's idle time (always ~0); the port reports the target's.
    /// </summary>
    private void DoInformation(ClientSession id, string name)
    {
        var target = GetId(name);

        if (target is null)
        {
            return;
        }

        var idle = (int)(_lobby.NowMilliseconds - target.LastRequestTime);
        _lobby.RunAfter(_lobby.Database.LoadStatsAsync(name), stats =>
        {
            if (!id.IsClosed)
            {
                Information(id, name, PlayerProfile.FormatStats(stats), idle);
            }
        });
    }

    internal bool DoJoinTable(ClientSession id, int table)
    {
        if (table < 1 || table > 255)
        {
            return false;
        }

        return Tables[table].JoinId(id);
    }

    internal bool DoLeaveTable(ClientSession id, int table)
    {
        if (table < 1 || table > 255)
        {
            return false;
        }

        return Tables[table].LeaveId(id);
    }

    internal bool DoMakeTable(ClientSession id, Dictionary<string, string> properties)
    {
        for (var i = 1; i < Tables.Length; i++)
        {
            Tables[i].PruneStaleState();

            if (Tables[i].Open(id, properties))
            {
                return true;
            }
        }

        Alert(id, "The maximum number of tables has already been reached");

        return false;
    }

    /// <summary>Join the first table a player is at. (The original's lookup never matched.)</summary>
    private void DoWatch(ClientSession id, string name)
    {
        var target = GetId(name);

        if (target is null)
        {
            Alert(id, $"{name} is not in the room");
            return;
        }

        if (target.Tables.Count == 0)
        {
            Alert(id, $"{name} is in the room");
            return;
        }

        DoJoinTable(id, target.Tables[0].Number);
    }

    private void DoPlayNow(ClientSession id)
    {
        for (var i = 1; i < Tables.Length; i++)
        {
            if (DoJoinTable(id, i))
            {
                return;
            }

            if (id.IsClosed)
            {
                return; // e.g. banned for join flooding
            }
        }

        DoMakeTable(id, new Dictionary<string, string> { ["rd"] = "" });
    }

    private void DoDeclineInvite(ClientSession id, string name, string reason)
    {
        if (Flooded(id, id.DeclineInviteFlood, "decline invite flood"))
        {
            return;
        }

        if (GetId(name) is { } target)
        {
            DeclineInvite(target, id.Name!, reason);
        }
    }

    private void DoPrivateChat(ClientSession id, string name, string message)
    {
        if (id.Ban is { Type: BanType.Mute })
        {
            return;
        }

        if (Flooded(id, id.PrivateChatFlood, "private chat flood", mute: true))
        {
            return;
        }

        var idName = id.Name!;
        var target = GetId(name);

        if (target is null)
        {
            return;
        }

        if (target.InstantMessagesFromFriendsOnly && !target.IsFriend(idName))
        {
            return;
        }

        if (target.IsIgnored(idName))
        {
            return;
        }

        using var privateChat = ServerMessage.Create(ServerMessageId.PrivateChat).Text(idName).Text(message);
        target.Send(privateChat);
    }

    private void DoBan(ClientSession id, string name, int minutes, string reason)
    {
        if (!id.IsAdmin)
        {
            return;
        }

        var now = _lobby.UtcNow;

        if (GetId(name) is { } target)
        {
            target.NotifyBan(now, minutes, reason, id.Name!);
        }
        else
        {
            _lobby.Database.Ban(name, BanType.Ban, now, PlayerProfile.ClampBanMinutes(minutes), reason, id.Name!, null);
        }
    }

    private void DoMute(ClientSession id, string name, int minutes, string reason)
    {
        if (!id.IsAdmin)
        {
            return;
        }

        var now = _lobby.UtcNow;

        if (GetId(name) is { } target)
        {
            target.NotifyMute(now, minutes, reason, id.Name!);
        }
        else
        {
            _lobby.Database.Ban(name, BanType.Mute, now, PlayerProfile.ClampMuteMinutes(minutes), reason, id.Name!, null);
        }
    }

    private void DoChangeIdProperty(ClientSession id, string key, string value)
    {
        if (Flooded(id, id.ChangeIdPropertyFlood, "change id property flood"))
        {
            return;
        }

        id.Profile?.SetProperty(key, value);
        ChangeIdProperty(id, key, value);
    }

    /// <summary>An invitation to a table (sent by its host).</summary>
    internal bool DoInvite(ClientSession id, string name, int table)
    {
        if (table < 1 || table > 255)
        {
            return false;
        }

        if (Flooded(id, id.InviteFlood, "invite flood"))
        {
            return false;
        }

        var idName = id.Name!;
        var target = GetId(name);

        if (target is null)
        {
            Alert(id, $"{name} was not found on the server");
            return false;
        }

        if (target.DeclineAllInvitations)
        {
            Alert(id, $"{name} is not accepting invitations");
            return false;
        }

        if (target.IsIgnored(idName))
        {
            return false;
        }

        Invite(target, idName, table);

        return true;
    }

    internal void DoBoot(ClientSession id, int number, string name)
    {
        if (GetId(name) is { } target)
        {
            Boot(target, number, id.Name!);
        }
    }

    internal void DoChangeTablePrivacy(int number, int privacy)
    {
        using var message = ServerMessage.Create(ServerMessageId.TablePrivacy, number).Byte(privacy);
        Broadcast(message);
    }

    /// <summary>A player leaves the room (closing, or replaced by a new login).</summary>
    internal void DoExitId(ClientSession id)
    {
        if (!_ids.Remove(id))
        {
            return;
        }

        var name = id.Name!;

        if (_idTable.TryGetValue(name, out var current) && ReferenceEquals(current, id))
        {
            _idTable.Remove(name);
        }

        foreach (var table in id.Tables.ToArray())
        {
            DoLeaveTable(id, table.Number);
        }

        using var exit = ServerMessage.Create(ServerMessageId.PlayerLeft).Text(name);
        Broadcast(exit);
        _lobby.Database.SetRoomOccupancy(Yport, _ids.Count);
    }

    internal void Close()
    {
        foreach (var id in _ids.ToArray())
        {
            id.Close();
        }

        foreach (var table in Tables)
        {
            table.Close();
        }
    }
}
