using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using YPool.Common.Protocol.Wire;
using YPool.Data;

namespace YPool.Server.Rooms;

/// <summary>
/// Port of <c>server.yutils.YahooRoom</c> / <c>server.po.YahooPoolRoom</c>: a lobby room with its players and 255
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
    public void Broadcast(ReadOnlyMemory<byte> message)
    {
        foreach (var id in _ids)
        {
            id.Send(message);
        }
    }

    /// <summary>
    /// Legacy <c>addId</c>: a logged-in player enters. They're told about everyone (and every table), everyone is
    /// told about them, then they get their welcome, ratings, lists, preferences and flags.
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

        foreach (var other in _ids)
        {
            var otherName = other.Name!;
            EnterId(id, otherName, otherName);

            if (other.IsAllStarMember)
            {
                id.Send(PublicFlagsMessage(otherName, other.MoreFlags));
            }

            id.Send(AvatarMessage(other.Avatar, otherName));
        }

        _ids.Add(id);
        _idTable[name] = id;
        _lobby.Database.SetRoomOccupancy(Yport, _ids.Count);

        var avatar = id.Avatar;

        var enter = EnterMessage(name, name);
        var publicFlags = id.IsAllStarMember ? PublicFlagsMessage(name, id.MoreFlags) : null;
        var avatarChange = AvatarMessage(avatar, name);

        foreach (var other in _ids)
        {
            other.Send(enter);

            if (publicFlags is not null)
            {
                other.Send(publicFlags);
            }

            other.Send(avatarChange);
        }

        for (var i = 1; i < Tables.Length; i++)
        {
            var table = Tables[i];
            table.PruneStaleState();

            if (table.IsFree)
            {
                continue;
            }

            var number = table.Number;
            MakeTable(id, number, table.Properties!, false);

            foreach (var member in table.Ids)
            {
                JoinTable(id, member.Name!, number);
            }

            var sits = table.Sits;

            for (var j = 0; j < sits.Length; j++)
            {
                if (sits[j]?.Name is { } sitName)
                {
                    Sit(id, number, j, sitName);
                }
            }
        }

        BlueMessage(id, welcome);

        var myRating = RatingMessage(name, id.Rating);

        foreach (var other in _ids)
        {
            other.Send(myRating);
        }

        foreach (var other in _ids)
        {
            id.Send(RatingMessage(other.Name!, other.Rating));
        }

        id.Send(Message.Room('1').Vector(id.Friends).ToArray());
        id.Send(Message.Room('4').Vector(id.IgnoredNames).ToArray());

        foreach (var (key, value) in preferences)
        {
            ChangeIdProperty(id, key, value);
        }

        ChangeFlags(id, id.Flags);
    }

    // ---- messages to one player ----

    public void Alert(ClientSession id, string message) => id.Send(Message.Room('a').Text(message).ToArray());

    public void BlueMessage(ClientSession id, string message) => id.Send(Message.Room('m').Text(message).ToArray());

    public void Boot(ClientSession id, int number, string name) => id.Send(Message.Room('q').Byte(number).Text(name).ToArray());

    public static byte[] RatingMessage(string name, int rating) => Message.Room('t').Text(name).Short(rating).ToArray();

    public static byte[] AvatarMessage(byte avatar, string name) => Message.Room('o').Byte(avatar).Text(name).ToArray();

    public static byte[] PublicFlagsMessage(string name, int flags) => Message.Room('w').Text(name).Int(flags).ToArray();

    public void ChangeFlags(ClientSession id, long value) => id.Send(Message.Room('f').Long(value).ToArray());

    public void ChangeIdProperty(ClientSession id, string key, string value) =>
        id.Send(Message.Room(20).Text(key).Text(value).ToArray());

    public void DeclineInvite(ClientSession id, string name, string reason) =>
        id.Send(Message.Room('v').Text(name).Text(reason).ToArray());

    // Room-wide notices are built once and sent to everyone (the same bytes for each player).

    public static byte[] DoneTableMessage(int table) => Message.Room('d').Byte(table).ToArray();

    public static byte[] EnterMessage(string name, string caption) => Message.Room('e').Text(name).Text(caption).ToArray();

    public static byte[] JoinTableMessage(string name, int table) => Message.Room('j').Text(name).Byte(table).ToArray();

    public static byte[] LeaveTableMessage(string name, int table) => Message.Room('l').Text(name).Byte(table).ToArray();

    public static byte[] MakeTableMessage(int number, IReadOnlyDictionary<string, string> properties, bool flag) =>
        Message.Room('n').Byte(number).Hashtable(properties).Bool(flag).ToArray();

    public static byte[] SeatMessage(int number, int sitIndex, string name) =>
        Message.Room('s').Byte(number).Byte(sitIndex).Text(name).ToArray();

    public void DoneTable(ClientSession id, int table) => id.Send(DoneTableMessage(table));

    public void EnterId(ClientSession id, string name, string caption) => id.Send(EnterMessage(name, caption));

    public void SendInstantMessagesFromFriendsOnly(ClientSession id, bool flag) => id.Send(Message.Room('6').Bool(flag).ToArray());

    public void Information(ClientSession id, string name, string profile, int idle) =>
        id.Send(Message.Room('y').Text(name).Text(profile).Int(idle).ToArray());

    public void Invite(ClientSession id, string name, int table) => id.Send(Message.Room('i').Byte(table).Text(name).ToArray());

    public void JoinTable(ClientSession id, string name, int table) => id.Send(JoinTableMessage(name, table));

    public void MakeTable(ClientSession id, int number, IReadOnlyDictionary<string, string> properties, bool flag) =>
        id.Send(MakeTableMessage(number, properties, flag));

    public void Sit(ClientSession id, int number, int sitIndex, string name) => id.Send(SeatMessage(number, sitIndex, name));

    // ---- commands ----

    /// <summary>Legacy <c>parseData</c>: one command from a player in the room.</summary>
    internal void ParseData(ClientSession id, WireReader input)
    {
        int command = input.ReadByte();

        if (command != 'H')
        {
            id.LastRequestTime = _lobby.NowMilliseconds;
        }

        string name;
        int table;

        switch (command)
        {
            case '!': // keep-alive
                break;
            case 'C': // chat
                DoChat(id, input.ReadString());
                break;
            case 'E': // client error report, NUL-terminated
                var error = new System.Text.StringBuilder();

                while (input.Remaining > 0)
                {
                    var character = input.ReadUnsignedByte();

                    if (character == 0)
                    {
                        break;
                    }

                    error.Append((char)character);
                }

                _lobby.LogClientError(id, error.ToString());
                break;
            case 'F': // change avatar
                DoSetAvatar(id, (byte)input.ReadByte());
                break;
            case 'G': // ping
                DoPing(id, input.ReadString());
                break;
            case 'H': // ping response
                DoPong(id, input.ReadString());
                break;
            case 'I': // information
                DoInformation(id, input.ReadString());
                break;
            case 'J': // join table
                DoJoinTable(id, input.ReadUnsignedByte());
                break;
            case 'L': // leave table
                DoLeaveTable(id, input.ReadUnsignedByte());
                break;
            case 'N': // new table
                DoMakeTable(id, ReadHashtable(input));
                break;
            case 'P': // watch
                DoWatch(id, input.ReadString());
                break;
            case 'Q': // play now
                DoPlayNow(id);
                break;
            case 'V': // decline invite
                name = input.ReadString();
                DoDeclineInvite(id, name, input.ReadString());
                break;
            case 'X': // exit
                id.Close();
                break;
            case '+': // table command
                table = input.ReadUnsignedByte();

                if (Tables[table].IsFree)
                {
                    break;
                }

                int tableCommand = input.ReadByte();

                if (Tables[table].Ids.Contains(id))
                {
                    Tables[table].ParseData(id, tableCommand, input);
                }
                else
                {
                    Tables[0].ParseData(id, tableCommand, input);
                }

                break;
            case '#': // private chat
                name = input.ReadString();
                DoPrivateChat(id, name, input.ReadString());
                break;
            case '~': // client status (ignored)
                input.ReadString();
                break;
            case '_': // ban
                name = input.ReadString();
                var banTime = input.ReadInt();
                DoBan(id, name, banTime, input.ReadString());
                break;
            case '&': // decline all invitations
                id.DeclineAllInvitations = input.ReadBoolean();
                break;
            case '$': // ignore
                id.IgnoredNames.Add(input.ReadString());
                break;
            case '%': // stop ignoring
                id.IgnoredNames.Remove(input.ReadString());
                break;
            case '(': // mute
                name = input.ReadString();
                var muteTime = input.ReadInt();
                DoMute(id, name, muteTime, input.ReadString());
                break;
            case '^': // IMs from friends only
                var friendsOnly = input.ReadBoolean();
                id.InstantMessagesFromFriendsOnly = friendsOnly;
                SendInstantMessagesFromFriendsOnly(id, friendsOnly);
                break;
            case 20: // change id property
                var key = input.ReadString();
                DoChangeIdProperty(id, key, input.ReadString());
                break;
            default:
                throw new InvalidDataException($"Illegal command: {command} ({(char)(command & 0xff)})");
        }
    }

    /// <summary>Java <c>YahooUtils.readHashtable</c>, keeping the Java <c>Hashtable</c>'s order for writing back.</summary>
    internal static Dictionary<string, string> ReadHashtable(WireReader input)
    {
        int length = input.ReadShort();
        var entries = new List<KeyValuePair<string, string>>(Math.Max(length, 0));

        for (var i = 0; i < length; i++)
        {
            var key = input.ReadString();
            entries.Add(KeyValuePair.Create(key, input.ReadString()));
        }

        return WirePropertyOrder.Create(entries, Math.Max(length, 0));
    }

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
        var packet = Message.Room('c').Text(idName).Text(message).ToArray();

        foreach (var other in _ids)
        {
            if (!other.IsIgnored(idName))
            {
                other.Send(packet);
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

        id.Send(Message.Room('k').Text(name).ToArray());
        target.Send(Message.Room('g').Text(id.Name!).ToArray());
    }

    private void DoPong(ClientSession id, string name)
    {
        if (Flooded(id, id.PongFlood, "pong flood"))
        {
            return;
        }

        GetId(name)?.Send(Message.Room('h').Text(id.Name!).ToArray());
    }

    /// <summary>
    /// Legacy <c>doInformation</c>. The stats come from the database, so the reply is sent when they arrive.
    /// Java reported the requester's idle time (always ~0); the port reports the target's.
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

    /// <summary>Legacy <c>doWatch</c>: join the first table a player is at. (Java's lookup never matched.)</summary>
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

        target.Send(Message.Room('3').Text(idName).Text(message).ToArray());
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

    /// <summary>Legacy <c>doInvite</c> (called by a table's host).</summary>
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

    internal void DoChangeTablePrivacy(int number, int privacy) =>
        Broadcast(Message.Room('p').Byte(number).Byte(privacy).ToArray());

    /// <summary>Legacy <c>doExitId</c>: a player leaves the room (closing, or replaced by a new login).</summary>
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

        var exit = Message.Room('x').Text(name).ToArray();

        foreach (var other in _ids)
        {
            other.Send(exit);
        }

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
