using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using YPool.Data;
using YPool.Server.Persistence;

namespace YPool.Server.Tests;

/// <summary>In-memory <see cref="IPoolPersistence"/>: accounts, profiles, bans, plus a log of every write.</summary>
internal sealed class FakePersistence : IPoolPersistence
{
    public sealed class FakeAccount
    {
        public required string Name { get; init; }
        public string Token { get; set; } = "token";

        /// <summary>Other tokens also accepted (a player who logged in again from the web keeps old sessions).</summary>
        public HashSet<string> OtherTokens { get; } = [];
        public byte Avatar { get; set; } = 1;
        public long Flags { get; set; }
        public int MoreFlags { get; set; }
        public int Rating { get; set; } = 1200;
        public int Wins { get; set; }
        public int Losses { get; set; }
        public int Draws { get; set; }
        public int Aborteds { get; set; }
        public int Streak { get; set; }
        public BanSnapshot? Ban { get; set; }
        public Account Preferences { get; } = new();
    }

    public Dictionary<string, FakeAccount> Accounts { get; } = new(StringComparer.Ordinal);

    public List<string> Writes { get; } = [];

    public List<PoolGameRecord> Games { get; } = [];

    public IReadOnlyList<PoolRoom> RoomRows { get; set; } = SortedSeedRooms();

    public static IReadOnlyList<PoolRoom> SortedSeedRooms() =>
        RoomSeed.CreateRooms().OrderBy(room => room.Name, StringComparer.Ordinal).ThenBy(room => room.Country, StringComparer.Ordinal).ToList();

    public FakeAccount Add(string name, Action<FakeAccount>? configure = null)
    {
        var account = new FakeAccount { Name = name };
        configure?.Invoke(account);
        Accounts[name] = account;

        return account;
    }

    public Task<IReadOnlyList<PoolRoom>> LoadRoomsAsync() => Task.FromResult(RoomRows);

    public Task<LoginCheck> CheckLoginAsync(string name, string sessionToken) => Task.FromResult(
        !Accounts.TryGetValue(name, out var account) ? LoginCheck.UnknownName : account.Token == sessionToken || account.OtherTokens.Contains(sessionToken) ? LoginCheck.Ok : LoginCheck.InvalidToken);

    public Task<PlayerSnapshot?> LoadPlayerAsync(string name, string ip) => Task.FromResult(
        Accounts.TryGetValue(name, out var account)
            ? new PlayerSnapshot(name, account.Avatar, account.Flags, account.MoreFlags, ip, account.Rating, account.Wins + account.Losses + account.Aborteds, account.Ban)
            : null);

    public Task<IReadOnlyList<KeyValuePair<string, string>>> LoadPreferencesAsync(string name) =>
        Task.FromResult<IReadOnlyList<KeyValuePair<string, string>>>(Accounts.TryGetValue(name, out var account)
            ? AccountPreferences.PoolRoomKeys.Select(key => KeyValuePair.Create(key, AccountPreferences.Get(account.Preferences, key))).ToList()
            : []);

    public Task<PoolStats?> LoadStatsAsync(string name) => Task.FromResult(
        Accounts.TryGetValue(name, out var account) ? new PoolStats(account.Rating, account.Wins, account.Losses, account.Draws, account.Aborteds, account.Streak) : null);

    public void SetPreference(string name, string key, string value)
    {
        Writes.Add($"pref {name} {key}={value}");

        if (Accounts.TryGetValue(name, out var account))
        {
            AccountPreferences.TrySet(account.Preferences, key, value);
        }
    }

    public void SetRoomOccupancy(string room, int count) => Writes.Add($"occupancy {room} {count}");

    public void SetAvatar(string name, byte avatar) => Writes.Add($"avatar {name} {avatar}");

    public void SetFlags(string name, long flags) => Writes.Add($"flags {name} {flags}");

    public void SetMoreFlags(string name, int moreFlags) => Writes.Add($"moreflags {name} {moreFlags}");

    public void SetRating(string name, int rating) => Writes.Add($"rating {name} {rating}");

    public void RecordResult(string name, GameOutcome outcome, int newRating)
    {
        Writes.Add($"result {name} {outcome} {newRating}");

        if (Accounts.TryGetValue(name, out var account))
        {
            account.Rating = newRating;

            switch (outcome)
            {
                case GameOutcome.Win: account.Wins++; account.Streak = account.Streak <= 0 ? 1 : account.Streak + 1; break;
                case GameOutcome.Loss: account.Losses++; account.Streak = account.Streak >= 0 ? -1 : account.Streak - 1; break;
                default: account.Draws++; account.Streak = 0; break;
            }
        }
    }

    public void Ban(string name, BanType type, DateTime date, long minutes, string reason, string admin, string? ip)
    {
        Writes.Add($"ban {name} {type} {minutes} {reason} by {admin}");

        if (Accounts.TryGetValue(name, out var account))
        {
            account.Ban = new BanSnapshot(type, date, minutes, reason);
        }
    }

    public void DeleteBan(string name, string? ip)
    {
        Writes.Add($"unban {name}");

        if (Accounts.TryGetValue(name, out var account))
        {
            account.Ban = null;
        }
    }

    public void InsertGame(PoolGameRecord record)
    {
        Writes.Add("game");
        Games.Add(record);
    }
}
