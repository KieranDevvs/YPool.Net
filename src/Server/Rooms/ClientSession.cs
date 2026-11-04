using System;
using System.Collections.Generic;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Rooms;

/// <summary>
/// Port of <c>server.io.YahooConnectionId</c>: one client in one room — login details, the tables they're at,
/// friends/ignore lists, flood records, and the link messages are sent on. Game-loop only.
/// </summary>
public sealed class ClientSession
{
    private readonly Lobby _lobby;
    private readonly Queue<ReadOnlyMemory<byte>> _pendingInput = new();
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

    // Flood records (Java constants: chat 60 in 3 s, bursts 150 in 2 s, id properties 300 in 3 s).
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

    public void Send(ReadOnlyMemory<byte> message)
    {
        if (!_closed)
        {
            Link.Send(message);
        }
    }

    internal void AttachProfile(PlayerProfile profile)
    {
        Profile = profile;
        profile.AddListener(this);
    }

    /// <summary>Input from the client: the login message first, then room commands.</summary>
    internal void Receive(ReadOnlyMemory<byte> payload)
    {
        if (_closed)
        {
            return;
        }

        if (LoginPending)
        {
            _pendingInput.Enqueue(payload);
            return;
        }

        try
        {
            var input = new WireReader(payload);

            if (State == 0)
            {
                _lobby.HandleLogin(this, input);
            }
            else
            {
                Room!.ParseData(this, input);
            }
        }
        catch (Exception exception)
        {
            // Java caught every Throwable from a command and closed the connection id.
            _lobby.LogCommandError(this, exception);
            Close();
        }
    }

    /// <summary>Called when a pending login completes: replays input that arrived meanwhile.</summary>
    internal void ResumeInput()
    {
        LoginPending = false;

        while (!_closed && !LoginPending && _pendingInput.TryDequeue(out var payload))
        {
            Receive(payload);
        }
    }

    /// <summary>
    /// Legacy <c>close()</c>: leave the room (and its tables), close the room channel, release the profile.
    /// Messages to this session stop as soon as closing starts, as in Java.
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
        room.Broadcast(Room.AvatarMessage(avatar, name));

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

    internal void OnPublicFlagsChanged(int flags) => Room?.Broadcast(Room.PublicFlagsMessage(Name!, flags));

    internal void OnRatingChanged(int totalGames, int rating)
    {
        if (totalGames >= 20)
        {
            Room?.Broadcast(Room.RatingMessage(Name!, rating));
        }
    }

    // Java: (time == -1 ? "forever" : " for " + time + " minute(s)"), giving a double space before "for".
    private static string DescribeDuration(int minutes) =>
        minutes == -1 ? "forever" : $" for {minutes} minute{(minutes == 1 ? "" : "s")}";

    public override string ToString() => Name ?? "(not logged in)";
}
