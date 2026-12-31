using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using YPool.Data;
using YPool.Server.Persistence;

namespace YPool.ProtocolBench;

/// <summary>A database that knows one room, lets everyone in and forgets every write.</summary>
internal sealed class BenchPersistence : IPoolPersistence
{
    public Task<IReadOnlyList<PoolRoom>> LoadRoomsAsync() =>
        Task.FromResult<IReadOnlyList<PoolRoom>>([new PoolRoom { Name = "bench", Label = "Bench", WelcomeMessage = "" }]);

    public Task<long?> EnterRoomAsync(string name, string room, long carriesOn) => Task.FromResult<long?>(1);

    public void KeepSignedIn(string name, string sessionToken)
    {
    }

    public Task<LoginCheck> CheckLoginAsync(string name, string sessionToken) => Task.FromResult(LoginCheck.Ok);

    public Task<PlayerSnapshot?> LoadPlayerAsync(string name, string ip) =>
        Task.FromResult<PlayerSnapshot?>(new PlayerSnapshot(name, (byte)(name.Length % 30), 0, 0, ip, 1500, 50, null));

    public Task<IReadOnlyList<KeyValuePair<string, string>>> LoadPreferencesAsync(string name) =>
        Task.FromResult<IReadOnlyList<KeyValuePair<string, string>>>([KeyValuePair.Create("games_common_sound", "1")]);

    public Task<PoolStats?> LoadStatsAsync(string name) => Task.FromResult<PoolStats?>(new PoolStats(1500, 30, 20, 0, 0, 2));

    public void SetPreference(string name, string key, string value)
    {
    }

    public void SetRoomOccupancy(string room, int count)
    {
    }

    public void SetAvatar(string name, byte avatar)
    {
    }

    public void SetFlags(string name, long flags)
    {
    }

    public void SetMoreFlags(string name, int moreFlags)
    {
    }

    public void SetRating(string name, int rating)
    {
    }

    public void RecordResult(string name, GameOutcome outcome, int newRating)
    {
    }

    public void Ban(string name, BanSnapshot ban, string admin, string? ip, bool isOrder)
    {
    }

    public void DeleteEndedBans(string name, string? ip, DateTime now)
    {
    }

    public void InsertGame(PoolGameRecord record)
    {
    }
}
