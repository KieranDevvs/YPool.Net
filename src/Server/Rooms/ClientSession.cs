using System;
using System.Collections.Generic;
using YPool.Common.Protocol.Messages;
using YPool.Data;

namespace YPool.Server.Rooms;

/// <summary>
/// One client in one room — login details, friends/ignore lists, flood records, and the link messages are sent on. Game-loop only.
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
        LastRequestTime = lobby.ElapsedMilliseconds;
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

    /// <summary>The sign-in the player came in with, for as long as they are in the room.</summary>
    internal string? SessionToken { get; set; }

    /// <summary>The number of the player's login to this room: a later one has a higher number.</summary>
    internal long LoginNumber { get; set; }

    /// <summary>The player whose profile is on its way from the database for this login, or null.</summary>
    internal string? Awaited { get; set; }

    /// <summary>That profile has changed since: it has to be fetched again.</summary>
    internal bool IsAwaitedOld { get; set; }

    /// <summary>The number the player's client has drawn for itself, or 0.</summary>
    internal long Screen { get; set; }

    public string? Agent { get; internal set; }

    public string? InternationalCode { get; internal set; }

    public long LastRequestTime { get; set; }

    public List<string> Friends { get; } = [];

    public HashSet<string> IgnoredNames { get; } = [];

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

    public BanSnapshot? Ban => Profile?.GetBan();

    /// <summary>The most names a player can ignore: past that, only their own screen does it for them.</summary>
    public const int MostIgnored = 1000;

    /// <summary>What the player may still ask for, whichever of their sessions asks. Only once they have signed in.</summary>
    internal RequestLimits Limits => Profile!.Limits;

    public bool IsIgnored(string name) => IgnoredNames.Contains(name);

    /// <summary>
    /// Ignores a player, if there is room for them. The client sends its whole list each time it comes in, so this is no flood however
    /// long the list is.
    /// </summary>
    internal void Ignore(string name)
    {
        if (IgnoredNames.Count < MostIgnored && AccountService.IsValidName(name))
        {
            IgnoredNames.Add(name);
        }
    }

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
            ShowOut(RoomExit.CutOff);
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
        ShowOut(RoomExit.CutOff);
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

    /// <summary>Tells the player why they are out of the room, or aren't let in, and closes.</summary>
    /// <param name="why">Why.</param>
    /// <param name="text">What there is to say about it.</param>
    internal void ShowOut(RoomExit why, string text = "")
    {
        using (var message = ServerMessage.Create(ServerMessageId.ShownOut).Byte((byte)why).Text(text))
        {
            Send(message);
        }

        Close();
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
            // However long they were here, they can come back without the password.
            _lobby.KeepSignedIn(this);
            _lobby.ReleaseProfile(this, Profile);
            Profile = null;
        }

        Friends.Clear();
        IgnoredNames.Clear();
        _pendingInput.Clear();
        State = 0;
    }

    // ---- YahooProfileIdListener ----

    internal void OnBanned(BanSnapshot ban)
    {
        if (Room is not null)
        {
            ShowOut(RoomExit.Banned, $"You are banned from the room {DescribeDuration(ban)} ({ban.Reason})");
        }
    }

    internal void OnMuted(BanSnapshot mute) =>
        Room?.BlueMessage(this, $"Your chat are blocked {DescribeDuration(mute)} ({mute.Reason})");

    internal void OnAvatarChanged(byte avatar)
    {
        using var message = Room.AvatarMessage(avatar, Name!);
        Room?.Broadcast(message);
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
    private static string DescribeDuration(BanSnapshot ban) =>
        ban.IsForGood ? "forever" : $" for {ban.Minutes} minute{(ban.Minutes == 1 ? "" : "s")}";

    public override string ToString() => Name ?? "(not logged in)";
}
