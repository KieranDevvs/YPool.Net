using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace YPool.Data;

/// <summary>
/// The pool game server's persistence. Every method uses its own short-lived context; the server runs them one
/// at a time, in order, off its game loop.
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
    /// A player comes into a room. By their own doing (<paramref name="carriesOn"/> is 0), it is a new login, and gets the next number. A
    /// screen that comes back by itself goes on under the number it had, or gets null if the player has come in on another one since.
    /// </summary>
    public async Task<long?> EnterRoomAsync(string name, string room, long carriesOn, CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        var last = await database.RoomLogins.FirstOrDefaultAsync(login => login.Name == name && login.Room == room, cancellationToken);

        if (carriesOn != 0 && last is not null && last.Number > carriesOn)
        {
            return null;
        }

        if (last is null)
        {
            last = new RoomLogin { Name = name, Room = room };
            database.RoomLogins.Add(last);
        }

        last.Number = carriesOn != 0 ? carriesOn : last.Number + 1;
        await database.SaveChangesAsync(cancellationToken);

        return last.Number;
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
            SnapshotOf(ban));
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

    /// <summary>Counts a rated game for a player, and changes their rating by <paramref name="change"/>.</summary>
    public async Task RecordResultAsync(string name, GameOutcome outcome, int change, CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        var profiles = database.PoolProfiles.Where(profile => profile.Name == name);

        switch (outcome)
        {
            case GameOutcome.Win:
                await profiles.ExecuteUpdateAsync(setters => setters
                    .SetProperty(profile => profile.Rating, profile => profile.Rating + change)
                    .SetProperty(profile => profile.Wins, profile => profile.Wins + 1)
                    .SetProperty(profile => profile.Streak, profile => profile.Streak <= 0 ? 1 : profile.Streak + 1), cancellationToken);
                break;
            case GameOutcome.Loss:
                await profiles.ExecuteUpdateAsync(setters => setters
                    .SetProperty(profile => profile.Rating, profile => profile.Rating + change)
                    .SetProperty(profile => profile.Losses, profile => profile.Losses + 1)
                    .SetProperty(profile => profile.Streak, profile => profile.Streak >= 0 ? -1 : profile.Streak - 1), cancellationToken);
                break;
            default:
                await profiles.ExecuteUpdateAsync(setters => setters
                    .SetProperty(profile => profile.Rating, profile => profile.Rating + change)
                    .SetProperty(profile => profile.Draws, profile => profile.Draws + 1)
                    .SetProperty(profile => profile.Streak, 0), cancellationToken);
                break;
        }
    }

    /// <summary>
    /// Bans or mutes a player, and with them whoever else is banned or muted at the same address. Whoever has one that goes on for longer
    /// keeps that, unless an admin's order is to cut it short (<see cref="BanSnapshot.GivesWayTo"/>).
    /// </summary>
    public async Task BanAsync(string name, BanType type, DateTime date, long minutes, string reason, string admin, string? ip, bool isOrder = false,
        CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        var next = new BanSnapshot(type, date, minutes, reason);
        var own = await database.PoolBans.FirstOrDefaultAsync(existing => existing.Name == name, cancellationToken);
        ip ??= own?.Ip
            ?? await database.PoolProfiles.Where(profile => profile.Name == name).Select(profile => profile.Ip).FirstOrDefaultAsync(cancellationToken)
            ?? await database.Accounts.Where(account => account.Name == name).Select(account => account.Ip).FirstOrDefaultAsync(cancellationToken)
            ?? "0.0.0.0";

        if (own is null)
        {
            own = new PoolBan { Name = name };
            database.PoolBans.Add(own);
        }

        if (SnapshotOf(own) is not { } current || current.GivesWayTo(next, isOrder))
        {
            Change(own, next, admin);
            own.Ip = ip;
        }

        foreach (var other in await database.PoolBans.Where(other => other.Ip == ip && other.Name != name).ToListAsync(cancellationToken))
        {
            if (SnapshotOf(other) is { } theirs && !theirs.HasEnded(date) && theirs.GivesWayTo(next, isOrder: false))
            {
                Change(other, next, admin);
            }
        }

        await database.SaveChangesAsync(cancellationToken);
    }

    private static BanSnapshot? SnapshotOf(PoolBan? ban) =>
        ban is null || ban.BanType == BanType.None ? null : new BanSnapshot(ban.BanType, ban.BanDate, ban.BanMinutes, ban.Reason);

    private static void Change(PoolBan ban, BanSnapshot next, string admin)
    {
        ban.BanDate = next.Date;
        ban.BanType = next.Type;
        ban.BanMinutes = next.Minutes;
        ban.Reason = next.Reason;
        ban.Admin = admin;
    }

    /// <summary>Forgets the player's ban or mute, and any from the same address, if they are over.</summary>
    public async Task DeleteEndedBansAsync(string name, string? ip, DateTime now, CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        var bans = await database.PoolBans.Where(ban => ban.Name == name || (ip != null && ban.Ip == ip)).ToListAsync(cancellationToken);
        database.PoolBans.RemoveRange(bans.Where(ban => SnapshotOf(ban) is not { } current || current.HasEnded(now)));
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task<long> InsertGameAsync(PoolGameRecord record, CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        database.PoolGames.Add(record);
        await database.SaveChangesAsync(cancellationToken);

        return record.Id;
    }
}
