using System;
using System.Collections.Generic;
using YPool.Common.Protocol;
using YPool.Data;
using YPool.Server.Persistence;

namespace YPool.Server.Rooms;

/// <summary>
/// A player's shared state,
/// loaded once and shared by all their room sessions (the listeners).
/// </summary>
public sealed class PlayerProfile
{
    public const int MaxBanMinutes = 5;
    public const int MaxMuteMinutes = 5;

    private readonly IPoolPersistence _database;
    private readonly TimeProvider _clock;
    private readonly List<ClientSession> _listeners = [];
    private BanSnapshot? _ban;

    internal PlayerProfile(PlayerSnapshot snapshot, RequestLimits limits, IPoolPersistence database, TimeProvider clock)
    {
        Limits = limits;
        _database = database;
        _clock = clock;
        Name = snapshot.Name;
        // One that was let through once would upset every screen.
        Avatar = snapshot.Avatar < GameProtocol.Avatars ? snapshot.Avatar : (byte)0;
        Flags = snapshot.Flags;
        MoreFlags = snapshot.MoreFlags;
        Ip = snapshot.Ip;
        Rating = snapshot.Rating;
        Total = snapshot.TotalGames;
        _ban = snapshot.Ban;
    }

    public string Name { get; }

    public byte Avatar { get; private set; }

    /// <summary>Account permission flags (bit 2 = admin).</summary>
    public long Flags { get; private set; }

    /// <summary>Public flags (bit 0 = hiding the star).</summary>
    public int MoreFlags { get; private set; }

    public string Ip { get; private set; }

    public int Rating { get; private set; }

    /// <summary>Wins + losses + aborted games.</summary>
    public int Total { get; private set; }

    public IReadOnlyList<ClientSession> Listeners => _listeners;

    internal RequestLimits Limits { get; }

    /// <summary>True for everyone, as in the original (the premium "All-Star" membership was never enforced).</summary>
    public bool IsAllStarMember => true;

    public bool HidingStar => (MoreFlags & 1) != 0;

    public void AddListener(ClientSession session)
    {
        if (!_listeners.Contains(session))
        {
            _listeners.Add(session);
        }
    }

    public void RemoveListener(ClientSession session) => _listeners.Remove(session);

    /// <summary>The ban or mute in force, if any. One that is over is deleted.</summary>
    public BanSnapshot? GetBan()
    {
        var now = _clock.GetUtcNow().UtcDateTime;

        if (_ban?.HasEnded(now) == true)
        {
            _database.DeleteEndedBans(Name, Ip, now);
            _ban = null;
        }

        return _ban;
    }

    /// <summary>For how many minutes a ban or a mute really is that was asked for so many: at most five, or for good (-1).</summary>
    public static int Clamp(BanType type, int minutes)
    {
        var most = type == BanType.Ban ? MaxBanMinutes : MaxMuteMinutes;

        return minutes < 0 ? (int)BanSnapshot.ForGood : minutes == 0 ? most : Math.Min(minutes, most);
    }

    /// <summary>They are banned or muted, and hear of it on every screen. See <see cref="Lobby.Ban"/>.</summary>
    internal void TakeBan(BanSnapshot ban, string admin, bool isOrder)
    {
        if (GetBan() is not { } current || current.GivesWayTo(ban, isOrder))
        {
            _ban = ban;
        }

        _database.Ban(Name, ban, admin, Ip, isOrder);

        foreach (var listener in _listeners.ToArray())
        {
            if (ban.Type == BanType.Ban)
            {
                listener.OnBanned(ban);
            }
            else
            {
                listener.OnMuted(ban);
            }
        }
    }

    public void NotifyFlags(long value)
    {
        if (Flags == value)
        {
            return;
        }

        Flags = value;
        _database.SetFlags(Name, value);

        foreach (var listener in _listeners.ToArray())
        {
            listener.OnFlagsChanged(value);
        }
    }

    public void NotifyPublicFlags(int value)
    {
        if (MoreFlags == value)
        {
            return;
        }

        MoreFlags = value;
        _database.SetMoreFlags(Name, value);

        foreach (var listener in _listeners.ToArray())
        {
            listener.OnPublicFlagsChanged(value);
        }
    }

    public void SetAvatar(byte value)
    {
        if (Avatar == value)
        {
            return;
        }

        Avatar = value;
        _database.SetAvatar(Name, value);

        foreach (var listener in _listeners.ToArray())
        {
            listener.OnAvatarChanged(value);
        }
    }

    public void SetProperty(string key, string value)
    {
        _database.SetPreference(Name, key, value);

        if (key == "games_common_hidestar" && value == "1" && !HidingStar)
        {
            NotifyPublicFlags(MoreFlags | 1);
        }
    }

    public void SetRating(int value)
    {
        if (Rating == value)
        {
            return;
        }

        Rating = value;
        _database.SetRating(Name, value);

        foreach (var listener in _listeners.ToArray())
        {
            listener.OnRatingChanged(Total, value);
        }
    }

    /// <summary>A rated game of theirs is over, and has been recorded.</summary>
    /// <param name="change">What it did to their rating.</param>
    public void OnResult(int change)
    {
        Rating += change;
        Total++;

        foreach (var listener in _listeners.ToArray())
        {
            listener.OnRatingChanged(Total, Rating);
        }
    }

    /// <summary>The text shown by "player information".</summary>
    public static string FormatStats(PoolStats? stats)
    {
        if (stats is null)
        {
            return "";
        }

        var total = stats.Wins + stats.Losses + stats.Aborteds;

        return FormattableString.Invariant(
            $"Rating: {stats.Rating}\r\n\r\nWins: {stats.Wins}\r\nLosses: {stats.Losses}\r\nAborted Games: {stats.Aborteds}\r\nTotal: {total}\r\n\r\nStreak: {stats.Streak}");
    }
}
