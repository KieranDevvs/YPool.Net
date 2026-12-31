using System;
using System.Collections.Generic;
using System.IO;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol;
using YPool.Common.Protocol.Messages;
using YPool.Data;

namespace YPool.Server.Rooms;

/// <summary>A lobby room with its players and its tables (<see cref="RoomTables"/>).</summary>
public sealed class Room
{
    /// <summary>The longest description a table can have.</summary>
    private const int DescriptionLength = 255;

    /// <summary>The longest thing a player can say at once: what a text box of the client holds.</summary>
    private const int LineLength = 1024;

    /// <summary>As much of an error report as is written in the log.</summary>
    private const int ReportLength = 4000;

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
        Tables = new RoomTables(this);
    }

    internal Lobby Lobby => _lobby;

    /// <summary>The port index clients address this room by (its position in the room list).</summary>
    public int Index { get; }

    public string Yport { get; }

    public string Label { get; }

    public string WelcomeText { get; }

    public IReadOnlyList<ClientSession> Ids => _ids;

    public RoomTables Tables { get; }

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
            previous.ShowOut(RoomExit.OtherScreen, "A new connection has established with your login on the room");
            Alert(id, "Your previous connection has been closed");
        }

        var defaultWelcome = $"Welcome to room {Label}";
        var welcome = defaultWelcome;
        var extra = WelcomeText.Trim();

        if (extra.Length != 0 && !extra.Equals(defaultWelcome, StringComparison.OrdinalIgnoreCase))
        {
            welcome += $"\r\n{extra}";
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

        // The open tables, as anyone in the room may know them.
        Tables.WriteSnapshot(snapshot, id);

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

        snapshot.Long(id.Flags).Long(_lobby.Epoch);
        id.Send(snapshot);
        Tables.TellMissedResults(id);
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

    // ---- commands ----

    /// <summary>One command from a player in the room.</summary>
    internal void Handle(ClientSession id, ClientMessage message)
    {
        if (message is not ClientMessage.Pong)
        {
            id.LastRequestTime = _lobby.ElapsedMilliseconds;
        }

        switch (message)
        {
            // Most of what arrives: every move of the cue.
            case ClientMessage.Cue cue:
                if (!Flooded(id, id.Limits.Cue, "cue flood"))
                {
                    Tables.ShowCue(id, cue.Table, cue.View);
                }

                break;
            case ClientMessage.Ask ask:
                DoAsk(id, ask);
                break;
            case ClientMessage.TableChat chat:
                DoTableChat(id, chat.Table, chat.Text);
                break;
            case ClientMessage.Focus focus:
                if (!Flooded(id, id.Limits.Focus, "focus flood"))
                {
                    Tables.ShowFocus(id, focus.Table, focus.Focused);
                }

                break;
            case ClientMessage.ResultHeard heard:
                Tables.Heard(id, heard.Number);
                break;
            case ClientMessage.Chat chat:
                DoChat(id, chat.Text);
                break;
            case ClientMessage.ErrorReport report:
                DoErrorReport(id, report.Text);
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
            case ClientMessage.NewTable newTable:
                DoMakeTable(id, newTable.Settings, newTable.Description);
                break;
            case ClientMessage.Watch watch:
                DoWatch(id, watch.Name);
                break;
            case ClientMessage.PlayNow:
                DoPlayNow(id);
                break;
            case ClientMessage.Exit:
                id.Close();
                break;

            case ClientMessage.PrivateChat privateChat:
                DoPrivateChat(id, privateChat.Name, privateChat.Text);
                break;
            case ClientMessage.Ban ban:
                DoBan(id, BanType.Ban, ban.Name, ban.Minutes, ban.Reason);
                break;
            case ClientMessage.DeclineAllInvitations decline:
                id.DeclineAllInvitations = decline.Decline;
                break;
            case ClientMessage.Ignore ignore:
                id.Ignore(ignore.Name);
                break;
            case ClientMessage.Unignore unignore:
                id.IgnoredNames.Remove(unignore.Name);
                break;
            case ClientMessage.Mute mute:
                DoBan(id, BanType.Mute, mute.Name, mute.Minutes, mute.Reason);
                break;
            case ClientMessage.FriendsOnly friendsOnly:
                if (!Flooded(id, id.Limits.Request, "request flood"))
                {
                    id.InstantMessagesFromFriendsOnly = friendsOnly.Enabled;
                    SendInstantMessagesFromFriendsOnly(id, friendsOnly.Enabled);
                }

                break;
            case ClientMessage.SetPreference preference:
                DoChangeIdProperty(id, preference.Key, preference.Value);
                break;
            default:
                throw new InvalidDataException($"Unexpected command in the room: {message.Id}");
        }
    }

    private bool Flooded(ClientSession id, FloodRecord record, string what, bool mute = false)
    {
        record.Log(_lobby.ElapsedMilliseconds);

        if (!record.IsFlood)
        {
            return false;
        }

        _lobby.Ban(id.Name!, mute ? BanType.Mute : BanType.Ban, mute ? 30 : 24 * 60, what, "auto", isOrder: false);

        return true;
    }

    /// <summary>As much of what a client sent as others have to take in.</summary>
    internal static string Cut(string text, int length = LineLength) =>
        text.Length <= length ? text
        : char.IsHighSurrogate(text[length - 1]) ? text[..(length - 1)]
        : text[..length];

    /// <summary>Nothing that the player writes reaches anybody.</summary>
    private static bool IsMuted(ClientSession id) => id.Ban is { Type: BanType.Mute };

    private void DoChat(ClientSession id, string message)
    {
        if (IsMuted(id))
        {
            return;
        }

        if (Flooded(id, id.Limits.Chat, "chat flood", mute: true))
        {
            return;
        }

        var idName = id.Name!;
        using var packet = ServerMessage.Create(ServerMessageId.Chat).Text(idName).Text(Cut(message));
        var bytes = packet.Span;

        foreach (var other in _ids)
        {
            if (!other.IsIgnored(idName))
            {
                other.Send(bytes);
            }
        }
    }

    /// <summary>Something has gone wrong on a player's screen. If it keeps going wrong, the log has enough: that is no reason to ban them.</summary>
    private void DoErrorReport(ClientSession id, string text)
    {
        id.Limits.ErrorReports.Log(_lobby.ElapsedMilliseconds);

        if (!id.Limits.ErrorReports.IsFlood)
        {
            _lobby.LogClientError(id, Cut(text, ReportLength));
        }
    }

    private void DoSetAvatar(ClientSession id, byte avatar)
    {
        if (Flooded(id, id.Limits.SetAvatar, "set avatar flood"))
        {
            return;
        }

        if (avatar >= (id.IsAllStarMember ? GameProtocol.Avatars : 35))
        {
            id.ShowOut(RoomExit.CutOff);
            return;
        }

        id.Profile?.SetAvatar(avatar);
    }

    private void DoPing(ClientSession id, string name)
    {
        if (Flooded(id, id.Limits.Ping, "ping flood"))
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
        id.Limits.Pong.Log(_lobby.ElapsedMilliseconds);

        // Too many aren't passed on, but that is no reason to ban anybody: the client answers every ping by itself, however many others send it.
        if (!id.Limits.Pong.IsFlood && GetId(name) is { } target)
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
        if (Flooded(id, id.Limits.Information, "information flood"))
        {
            return;
        }

        var target = GetId(name);

        if (target is null)
        {
            return;
        }

        var idle = (int)(_lobby.ElapsedMilliseconds - target.LastRequestTime);
        _lobby.RunAfter(_lobby.Database.LoadStatsAsync(name), stats =>
        {
            if (!id.IsClosed)
            {
                Information(id, name, PlayerProfile.FormatStats(stats), idle);
            }
        });
    }

    /// <summary>What a player asks of a table. The rules answer it.</summary>
    private void DoAsk(ClientSession id, ClientMessage.Ask ask)
    {
        var (record, what) = ask.Kind switch
        {
            TableCommandKind.Come or TableCommandKind.Accept => (id.Limits.JoinTable, "join table flood"),
            TableCommandKind.Decline => (id.Limits.DeclineInvite, "decline invite flood"),
            TableCommandKind.Sit => (id.Limits.Sit, "sit flood"),
            TableCommandKind.Start => (id.Limits.Start, "start flood"),
            TableCommandKind.AskToCancel => (id.Limits.CancelRequest, "cancel request flood"),
            TableCommandKind.Agree or TableCommandKind.Refuse => (id.Limits.CancelResponse, "cancel response flood"),
            TableCommandKind.SetPrivacy => (id.Limits.ChangeTablePrivacy, "change table privacy flood"),
            TableCommandKind.Invite or TableCommandKind.Boot => (id.Limits.Invite, "invite flood"),
            _ => (id.Limits.Request, "request flood"),
        };

        if (!Flooded(id, record, what))
        {
            Tables.Do(id, IsMuted(id) ? ask with { Reason = "" } : ask);
        }
    }

    private void DoTableChat(ClientSession id, int table, string message)
    {
        if (!IsMuted(id) && !Flooded(id, id.Limits.TableChat, "table chat flood", mute: true))
        {
            Tables.Say(id, table, Cut(message));
        }
    }

    private void DoMakeTable(ClientSession id, TableSettings settings, string description)
    {
        if (Flooded(id, id.Limits.JoinTable, "join table flood"))
        {
            return;
        }

        if (!TableRules.IsOffered(settings) || description.Length > DescriptionLength)
        {
            Alert(id, "There are no tables like that here");
        }
        else if (Tables.Open(id, settings, IsMuted(id) ? "" : description) == 0)
        {
            TellFull(id);
        }
    }

    private void TellFull(ClientSession id) => Alert(id, "The maximum number of tables has already been reached");

    /// <summary>Join the first table a player is at. (The original's lookup never matched.)</summary>
    private void DoWatch(ClientSession id, string name)
    {
        if (Flooded(id, id.Limits.JoinTable, "join table flood"))
        {
            return;
        }

        if (GetId(name) is null)
        {
            Alert(id, $"{name} is not in the room");
        }
        else if (!Tables.Watch(id, name))
        {
            Alert(id, $"{name} is in the room");
        }
    }

    private void DoPlayNow(ClientSession id)
    {
        if (!Flooded(id, id.Limits.JoinTable, "join table flood") && !Tables.PlayNow(id))
        {
            TellFull(id);
        }
    }

    private void DoPrivateChat(ClientSession id, string name, string message)
    {
        if (IsMuted(id))
        {
            return;
        }

        if (Flooded(id, id.Limits.PrivateChat, "private chat flood", mute: true))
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

        using var privateChat = ServerMessage.Create(ServerMessageId.PrivateChat).Text(idName).Text(Cut(message));
        target.Send(privateChat);
    }

    /// <summary>An admin bans or mutes a player, who needn't be in this room.</summary>
    private void DoBan(ClientSession id, BanType type, string name, int minutes, string reason)
    {
        if (id.IsAdmin)
        {
            _lobby.Ban(name, type, minutes, reason, id.Name!, isOrder: true);
        }
    }

    private void DoChangeIdProperty(ClientSession id, string key, string value)
    {
        if (Flooded(id, id.Limits.ChangeIdProperty, "change id property flood"))
        {
            return;
        }

        id.Profile?.SetProperty(key, value);
        ChangeIdProperty(id, key, value);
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

        Tables.LeaveRoom(id);

        using var exit = ServerMessage.Create(ServerMessageId.PlayerLeft).Text(name);
        Broadcast(exit);
        _lobby.Database.SetRoomOccupancy(Yport, _ids.Count);
    }

    internal void Close()
    {
        foreach (var id in _ids.ToArray())
        {
            id.ShowOut(RoomExit.Closing);
        }
    }
}
