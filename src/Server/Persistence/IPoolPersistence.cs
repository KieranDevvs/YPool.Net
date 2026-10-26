using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using YPool.Data;

namespace YPool.Server.Persistence;

/// <summary>
/// Everything the game server reads from or writes to the database. Writes are fire-and-forget (Java's
/// <c>assync*</c> calls) but run in submission order, and reads queue behind earlier writes, so a read never sees
/// data older than what the server already wrote. Completions arrive on a thread-pool thread.
/// </summary>
public interface IPoolPersistence
{
    Task<IReadOnlyList<PoolRoom>> LoadRoomsAsync();

    Task<LoginCheck> CheckLoginAsync(string name, string sessionToken);

    Task<PlayerSnapshot?> LoadPlayerAsync(string name, string ip);

    Task<IReadOnlyList<KeyValuePair<string, string>>> LoadPreferencesAsync(string name);

    Task<PoolStats?> LoadStatsAsync(string name);

    void SetPreference(string name, string key, string value);

    void SetRoomOccupancy(string room, int count);

    void SetAvatar(string name, byte avatar);

    void SetFlags(string name, long flags);

    void SetMoreFlags(string name, int moreFlags);

    void SetRating(string name, int rating);

    void RecordResult(string name, GameOutcome outcome, int newRating);

    void Ban(string name, BanType type, DateTime date, long minutes, string reason, string admin, string? ip);

    void DeleteBan(string name, string? ip);

    void InsertGame(PoolGameRecord record);
}
