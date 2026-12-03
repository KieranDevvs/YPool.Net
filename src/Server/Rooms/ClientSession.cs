using System;
using System.Collections.Generic;
using YPool.Common.Protocol.Messages;

namespace YPool.Server.Rooms;

/// <summary>
/// One client in one room — login details, the tables they're at,
/// friends/ignore lists, flood records, and the link messages are sent on. Game-loop only.
/// </summary>
public sealed class ClientSession
{
    private readonly Lobby _lobby;
    private readonly Queue<(ClientMessage? Message, Exception? Error)> _pendingInput = new();
    private bool _closed;

    internal ClientSession(Lobby lobby, Room room, IClientLink link)
    {
        _lobby = lobby;
        Room = room;
        Link = link;
        Ip = link.RemoteAddress;
        LastRequestTime = lobby.NowMilliseconds;
    }

    public IClientLink Link { get; }

    /// <summary>The room; null once the session has closed.</summary>
    public Room? Room { get; private set; }

    public PlayerProfile? Profile { get; private set; }

    public string? Name => Profile?.Name;

    /// <summary>0 = waiting for the login message, 1 = in the room.</summary>
    public int State { get; internal set; }

    /// <summary>A login is being checked against the database; input is held until it finishes.</summary>
    internal bool LoginPending { get; set; }

    public bool IsClosed => _closed;

    public string Ip { get; }

    public string? Cookie { get; internal set; }

    public string? Agent { get; internal set; }

    public string? InternationalCode { get; internal set; }

    public long LastRequestTime { get; set; }

    public List<Table> Tables { get; } = [];

    public List<string> Friends { get; } = [];

    public List<string> IgnoredNames { get; } = [];

    public bool InstantMessagesFromFriendsOnly { get; set; }

    public bool DeclineAllInvitations { get; set; }

    /// <summary>Session-only flags, combined with the account's (<see cref="Flags"/>).</summary>
    public long LocalFlags { get; set; }

    public long Flags => Profile is null ? LocalFlags : LocalFlags | Profile.Flags;

    public bool IsAdmin => (Flags & 4) != 0;

    public byte Avatar => Profile?.Avatar ?? 0;

    public int MoreFlags => Profile?.MoreFlags ?? 0;

    public bool IsAllStarMember => Profile?.IsAllStarMember ?? false;

    /// <summary>The rating shown to others: provisional until 20 games.</summary>
    public int Rating => Profile is { Total: >= 20 } profile ? profile.Rating : Ratings.Provisional;

    /// <summary>The real rating, even while provisional (used to compute new ratings).</summary>
    public int RealRating => Profile?.Rating ?? Ratings.Provisional;

    public BanEntry? Ban => Profile?.GetBan();

    // Flood records (the original's limits: chat 60 in 3 s, bursts 150 in 2 s, id properties 300 in 3 s).
    public FloodRecord ChatFlood { get; } = FloodRecord.Chat();
    public FloodRecord PrivateChatFlood { get; } = FloodRecord.Chat();
    public FloodRecord PingFlood { get; } = FloodRecord.Burst();
    public FloodRecord PongFlood { get; } = FloodRecord.Burst();
    public FloodRecord JoinTableFlood { get; } = FloodRecord.Chat();
    public FloodRecord SitFlood { get; } = FloodRecord.Burst();
    public FloodRecord ChangeTablePrivacyFlood { get; } = FloodRecord.Burst();
    public FloodRecord DeclineInviteFlood { get; } = FloodRecord.Burst();
    public FloodRecord InviteFlood { get; } = FloodRecord.Burst();
    public FloodRecord SetAvatarFlood { get; } = FloodRecord.Burst();
    public FloodRecord ChangeIdPropertyFlood { get; } = FloodRecord.IdProperty();
    public FloodRecord CancelRequestFlood { get; } = FloodRecord.Burst();
    public FloodRecord CancelResponseFlood { get; } = FloodRecord.Burst();
    public FloodRecord TableChatFlood { get; } = FloodRecord.Chat();
    public FloodRecord FocusFlood { get; } = FloodRecord.Burst();
    public FloodRecord StartFlood { get; } = FloodRecord.Burst();

    public bool IsIgnored(string name) => IgnoredNames.Contains(name);

    public bool IsFriend(string name) => Friends.Contains(name);

    public void Send(ReadOnlySpan<byte> message)
    {
        if (!_closed)
        {
            Link.Send(message);
        }
    }

    public void Send(ServerMessage message) => Send(message.Span);

    internal void AttachProfile(PlayerProfile profile)
    {
        Profile = profile;
        profile.AddListener(this);
    }

    /// <summary>A message from the client, as bytes: decoded here (a connection decodes them as they arrive instead).</summary>
    internal void Receive(ReadOnlyMemory<byte> payload)
    {
        ClientMessage message;

        try
        {
            message = ClientMessage.Read(payload);
        }
        catch (Exception exception) when (exception is FormatException or System.IO.EndOfStreamException)
        {
            Reject(exception);

            return;
        }

        Receive(message);
    }

    /// <summary>Input from the client: the login message first, then room commands.</summary>
    internal void Receive(ClientMessage message)
    {
        if (_closed)
        {
            return;
        }

        if (LoginPending)
        {
            _pendingInput.Enqueue((message, null));

            return;
        }

        try
        {
            if (State == 0)
            {
                _lobby.HandleLogin(this, message);
            }
            else
            {
                Room!.Handle(this, message);
            }
        }
        catch (Exception exception)
        {
            // The original caught every error from a command and closed the connection.
            _lobby.LogCommandError(this, exception);
            Close();
        }
    }

    /// <summary>The client sent something that isn't a message: as for a command that fails, its room channel closes.</summary>
    internal void Reject(Exception error)
    {
        if (_closed)
        {
            return;
        }

        if (LoginPending)
        {
            // In order: after what arrived before it.
            _pendingInput.Enqueue((null, error));

            return;
        }

        _lobby.LogCommandError(this, error);
        Close();
    }

    /// <summary>Called when a pending login completes: replays input that arrived meanwhile.</summary>
    internal void ResumeInput()
    {
        LoginPending = false;

        while (!_closed && !LoginPending && _pendingInput.TryDequeue(out var input))
        {
            if (input.Message is { } message)
            {
                Receive(message);
            }
            else
            {
                Reject(input.Error!);
            }
        }
    }

    /// <summary>
    /// Leave the room (and its tables), close the room channel, release the profile.
    /// Messages to this session stop as soon as closing starts, as in the original.
    /// </summary>
    public void Close()
    {
        if (_closed)
        {
            return;
        }

        _closed = true;
        var room = Room;
        Room = null;
        room?.DoExitId(this);
        Link.Close();

        if (Profile is not null)
        {
            _lobby.ReleaseProfile(this, Profile);
            Profile = null;
        }

        Tables.Clear();
        Friends.Clear();
        IgnoredNames.Clear();
        _pendingInput.Clear();
        State = 0;
    }

    public void NotifyBan(DateTime date, int minutes, string reason, string admin) => Profile?.NotifyBan(date, minutes, reason, admin);

    public void NotifyMute(DateTime date, int minutes, string reason, string admin) => Profile?.NotifyMute(date, minutes, reason, admin);

    // ---- YahooProfileIdListener ----

    internal void OnBanned(int minutes, string reason)
    {
        Room?.Alert(this, $"You are banned from the room {DescribeDuration(minutes)} ({reason})");
        Close();
    }

    internal void OnMuted(int minutes, string reason) =>
        Room?.BlueMessage(this, $"Your chat are blocked {DescribeDuration(minutes)} ({reason})");

    internal void OnAvatarChanged(byte avatar)
    {
        var room = Room;

        if (room is null)
        {
            return;
        }

        var name = Name!;

        using (var message = Room.AvatarMessage(avatar, name))
        {
            room.Broadcast(message);
        }


        foreach (var table in Tables.ToArray())
        {
            var seat = table.SeatOf(this);

            if (seat >= 0)
            {
                table.DoChangeAvatar(seat, avatar);
            }
        }
    }

    internal void OnFlagsChanged(long flags) => Room?.ChangeFlags(this, flags);

    internal void OnPublicFlagsChanged(int flags)
    {
        using var message = Room.PublicFlagsMessage(Name!, flags);
        Room?.Broadcast(message);
    }

    internal void OnRatingChanged(int totalGames, int rating)
    {
        if (totalGames >= 20)
        {
            using var message = Room.RatingMessage(Name!, rating);
            Room?.Broadcast(message);
        }
    }

    // As in the original: "forever" or " for n minute(s)", giving a double space before "for".
    private static string DescribeDuration(int minutes) =>
        minutes == -1 ? "forever" : $" for {minutes} minute{(minutes == 1 ? "" : "s")}";

    public override string ToString() => Name ?? "(not logged in)";
}
