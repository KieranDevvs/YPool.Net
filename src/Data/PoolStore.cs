using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace YPool.Data;

/// <summary>
/// The pool game server's persistence (the legacy <c>MySQLTable</c> calls made by <c>server.*</c>). Every method
/// uses its own short-lived context; the server runs them one at a time, in order, off its game loop.
/// </summary>
public sealed class PoolStore(IDbContextFactory<YPoolDbContext> factory)
{
    /// <summary>All rooms, ordered by name then country (ordinal), which fixes each room's port index.</summary>
    public async Task<IReadOnlyList<PoolRoom>> LoadRoomsAsync(CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        var rooms = await database.PoolRooms.AsNoTracking().ToListAsync(cancellationToken);
        rooms.Sort((left, right) =>
        {
            var comparison = string.CompareOrdinal(left.Name, right.Name);
            return comparison != 0 ? comparison : string.CompareOrdinal(left.Country, right.Country);
        });

        return rooms;
    }

    public async Task<bool> AccountExistsAsync(string name, CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        return await database.Accounts.AnyAsync(account => account.Name == name, cancellationToken);
    }

    /// <summary>
    /// Loads a player, creating their pool profile on first visit and recording <paramref name="ip"/> on it.
    /// Returns null if the account doesn't exist.
    /// </summary>
    public async Task<PlayerSnapshot?> LoadPlayerAsync(string name, string ip, CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        var account = await database.Accounts.Include(candidate => candidate.PoolProfile).FirstOrDefaultAsync(candidate => candidate.Name == name, cancellationToken);

        if (account is null)
        {
            return null;
        }

        var profile = account.PoolProfile;

        if (profile is null)
        {
            profile = new PoolProfile { Name = name, Rating = PoolProfile.InitialRating, Ip = ip };
            database.PoolProfiles.Add(profile);
        }
        else
        {
            profile.Ip = ip;
        }

        await database.SaveChangesAsync(cancellationToken);

        var ban = await database.PoolBans.AsNoTracking().FirstOrDefaultAsync(existing => existing.Name == name, cancellationToken);

        return new PlayerSnapshot(
            account.Name,
            (byte)account.Avatar,
            account.Flags,
            account.MoreFlags,
            account.Ip,
            profile.Rating,
            profile.Wins + profile.Losses + profile.Aborteds,
            ban is null || ban.BanType == BanType.None ? null : new BanSnapshot(ban.BanType, ban.BanDate, ban.BanMinutes, ban.Reason));
    }

    /// <summary>The preferences sent to a client entering a room (keys of <see cref="AccountPreferences"/>).</summary>
    public async Task<IReadOnlyList<KeyValuePair<string, string>>> LoadPreferencesAsync(string name, IEnumerable<string> keys,
        CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        var account = await database.Accounts.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Name == name, cancellationToken);

        if (account is null)
        {
            return [];
        }

        return keys.Where(AccountPreferences.IsKnown).Select(key => KeyValuePair.Create(key, AccountPreferences.Get(account, key))).ToList();
    }

    public async Task<bool> SetPreferenceAsync(string name, string key, string value, CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        var account = await database.Accounts.FirstOrDefaultAsync(candidate => candidate.Name == name, cancellationToken);

        if (account is null || !AccountPreferences.TrySet(account, key, value))
        {
            return false;
        }

        await database.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<PoolStats?> LoadStatsAsync(string name, CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        return await database.PoolProfiles.AsNoTracking().Where(profile => profile.Name == name)
            .Select(profile => new PoolStats(profile.Rating, profile.Wins, profile.Losses, profile.Draws, profile.Aborteds, profile.Streak))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task SetRoomOccupancyAsync(string room, int count, CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        await database.PoolRooms.Where(poolRoom => poolRoom.Name == room).ExecuteUpdateAsync(setters => setters.SetProperty(poolRoom => poolRoom.OccupantCount, count), cancellationToken);
    }

    public async Task SetAvatarAsync(string name, byte avatar, CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        await database.Accounts.Where(account => account.Name == name).ExecuteUpdateAsync(setters => setters.SetProperty(account => account.Avatar, (short)avatar), cancellationToken);
    }

    public async Task SetFlagsAsync(string name, long flags, CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        await database.Accounts.Where(account => account.Name == name).ExecuteUpdateAsync(setters => setters.SetProperty(account => account.Flags, flags), cancellationToken);
    }

    public async Task SetMoreFlagsAsync(string name, int moreFlags, CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        await database.Accounts.Where(account => account.Name == name).ExecuteUpdateAsync(setters => setters.SetProperty(account => account.MoreFlags, moreFlags), cancellationToken);
    }

    public async Task SetRatingAsync(string name, int rating, CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        await database.PoolProfiles.Where(profile => profile.Name == name).ExecuteUpdateAsync(setters => setters.SetProperty(profile => profile.Rating, rating), cancellationToken);
    }

    /// <summary>Legacy <c>incrementWins</c>/<c>incrementLosses</c>/<c>incrementDraws</c>.</summary>
    public async Task RecordResultAsync(string name, GameOutcome outcome, int newRating, CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        var profiles = database.PoolProfiles.Where(profile => profile.Name == name);

        switch (outcome)
        {
            case GameOutcome.Win:
                await profiles.ExecuteUpdateAsync(setters => setters
                    .SetProperty(profile => profile.Rating, newRating)
                    .SetProperty(profile => profile.Wins, profile => profile.Wins + 1)
                    .SetProperty(profile => profile.Streak, profile => profile.Streak <= 0 ? 1 : profile.Streak + 1), cancellationToken);
                break;
            case GameOutcome.Loss:
                await profiles.ExecuteUpdateAsync(setters => setters
                    .SetProperty(profile => profile.Rating, newRating)
                    .SetProperty(profile => profile.Losses, profile => profile.Losses + 1)
                    .SetProperty(profile => profile.Streak, profile => profile.Streak >= 0 ? -1 : profile.Streak - 1), cancellationToken);
                break;
            default:
                await profiles.ExecuteUpdateAsync(setters => setters
                    .SetProperty(profile => profile.Rating, newRating)
                    .SetProperty(profile => profile.Draws, profile => profile.Draws + 1)
                    .SetProperty(profile => profile.Streak, 0), cancellationToken);
                break;
        }
    }

    /// <summary>
    /// Records a ban or mute for <paramref name="name"/> and applies it to every other record with the same IP
    /// (legacy <c>notifyBan</c>/<c>notifyMute</c>/<c>YahooRoom.ban</c>). When <paramref name="ip"/> is null it is
    /// looked up from the existing ban, the pool profile, then the account.
    /// </summary>
    public async Task BanAsync(string name, BanType type, DateTime date, long minutes, string reason, string admin, string? ip,
        CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        var ban = await database.PoolBans.FirstOrDefaultAsync(existing => existing.Name == name, cancellationToken);
        ip ??= ban?.Ip
            ?? await database.PoolProfiles.Where(profile => profile.Name == name).Select(profile => profile.Ip).FirstOrDefaultAsync(cancellationToken)
            ?? await database.Accounts.Where(account => account.Name == name).Select(account => account.Ip).FirstOrDefaultAsync(cancellationToken)
            ?? "0.0.0.0";

        if (ban is null)
        {
            ban = new PoolBan { Name = name };
            database.PoolBans.Add(ban);
        }

        ban.BanDate = date;
        ban.BanType = type;
        ban.BanMinutes = minutes;
        ban.Reason = reason;
        ban.Admin = admin;
        ban.Ip = ip;

        await database.SaveChangesAsync(cancellationToken);

        await database.PoolBans.Where(otherBan => otherBan.Ip == ip && otherBan.Name != name).ExecuteUpdateAsync(setters => setters
            .SetProperty(otherBan => otherBan.BanDate, date)
            .SetProperty(otherBan => otherBan.BanType, type)
            .SetProperty(otherBan => otherBan.BanMinutes, minutes)
            .SetProperty(otherBan => otherBan.Reason, reason)
            .SetProperty(otherBan => otherBan.Admin, admin), cancellationToken);
    }

    /// <summary>Removes an expired ban (legacy <c>assyncDelete("name", ...)</c> / <c>("ip", ...)</c>).</summary>
    public async Task DeleteBanAsync(string name, string? ip, CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        await database.PoolBans.Where(ban => ban.Name == name || (ip != null && ban.Ip == ip)).ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<long> InsertGameAsync(PoolGameRecord record, CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        database.PoolGames.Add(record);
        await database.SaveChangesAsync(cancellationToken);

        return record.Id;
    }
}
