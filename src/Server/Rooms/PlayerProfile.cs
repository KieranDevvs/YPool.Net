using System;
using System.Collections.Generic;
using YPool.Data;
using YPool.Server.Persistence;

namespace YPool.Server.Rooms;

/// <summary>
/// Port of <c>server.yutils.YahooProfileId</c> / <c>server.po.YahooPoolProfileId</c>: a player's shared state,
/// loaded once and shared by all their room sessions (the listeners).
/// </summary>
public sealed class PlayerProfile
{
    public const int MaxBanMinutes = 5;
    public const int MaxMuteMinutes = 5;

    private readonly IPoolPersistence _database;
    private readonly TimeProvider _clock;
    private readonly List<ClientSession> _listeners = [];
    private BanType _banType;
    private DateTime _banDate;
    private long _banMinutes;
    private string _banReason = "";

    public PlayerProfile(PlayerSnapshot snapshot, IPoolPersistence database, TimeProvider clock)
    {
        _database = database;
        _clock = clock;
        Name = snapshot.Name;
        Avatar = snapshot.Avatar;
        Flags = snapshot.Flags;
        MoreFlags = snapshot.MoreFlags;
        Ip = snapshot.Ip;
        Rating = snapshot.Rating;
        Total = snapshot.TotalGames;

        if (snapshot.Ban is { } ban)
        {
            _banType = ban.Type;
            _banDate = ban.Date;
            _banMinutes = ban.Minutes;
            _banReason = ban.Reason;
        }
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

    /// <summary>Java returned true for everyone (the premium "All-Star" membership was never enforced).</summary>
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

    /// <summary>
    /// Legacy <c>getIgnoredEntry</c>: the ban or mute in force, if any. An expired one is deleted (by IP and by
    /// name, as Java's two lookups did).
    /// </summary>
    public BanEntry? GetBan()
    {
        if (_banType == BanType.None)
        {
            return null;
        }

        if (_banMinutes != -1 && _clock.GetUtcNow().UtcDateTime >= _banDate.AddMinutes(_banMinutes))
        {
            _database.DeleteBan(Name, Ip);
            _banType = BanType.None;

            return null;
        }

        return new BanEntry(Name, _banType, _banDate, _banMinutes, _banReason);
    }

    public static int ClampBanMinutes(int minutes) => minutes < 0 ? minutes : minutes == 0 ? MaxBanMinutes : Math.Min(minutes, MaxBanMinutes);

    public static int ClampMuteMinutes(int minutes) => minutes < 0 ? minutes : minutes == 0 ? MaxMuteMinutes : Math.Min(minutes, MaxMuteMinutes);

    public void NotifyBan(DateTime date, int minutes, string reason, string admin)
    {
        minutes = ClampBanMinutes(minutes);
        _database.Ban(Name, BanType.Ban, date, minutes, reason, admin, Ip);
        _banType = BanType.Ban;
        _banDate = date;
        _banMinutes = minutes;
        _banReason = reason;

        foreach (var listener in _listeners.ToArray())
        {
            listener.OnBanned(minutes, reason);
        }
    }

    public void NotifyMute(DateTime date, int minutes, string reason, string admin)
    {
        minutes = ClampMuteMinutes(minutes);
        _database.Ban(Name, BanType.Mute, date, minutes, reason, admin, Ip);
        _banType = BanType.Mute;
        _banDate = date;
        _banMinutes = minutes;
        _banReason = reason;

        foreach (var listener in _listeners.ToArray())
        {
            listener.OnMuted(minutes, reason);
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

    public void RecordResult(GameOutcome outcome, int newRating)
    {
        _database.RecordResult(Name, outcome, newRating);
        Rating = newRating;
        Total++;

        foreach (var listener in _listeners.ToArray())
        {
            listener.OnRatingChanged(Total, newRating);
        }
    }

    /// <summary>Legacy <c>YahooPoolProfileId.getProfile</c>: the text shown by "player information".</summary>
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
