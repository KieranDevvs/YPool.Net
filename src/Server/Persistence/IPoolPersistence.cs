using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using YPool.Data;

namespace YPool.Server.Persistence;

/// <summary>
/// Everything the game server reads from or writes to the database. Writes are fire-and-forget (as in the
/// original) but run in submission order, and reads queue behind earlier writes, so a read never sees
/// data older than what the server already wrote. Completions arrive on a thread-pool thread.
/// </summary>
public interface IPoolPersistence
{
    Task<IReadOnlyList<PoolRoom>> LoadRoomsAsync();

    Task<LoginCheck> CheckLoginAsync(string name, string sessionToken);

    /// <summary>
    /// The player comes into a room: gives the login's number. If their screen came back by itself (<paramref name="carriesOn"/> is the
    /// number it had) and they have come in on another one since, null.
    /// </summary>
    Task<long?> EnterRoomAsync(string name, string room, long carriesOn);

    /// <summary>The player's screen is still using its sign-in, which lasts so much longer.</summary>
    void KeepSignedIn(string name, string sessionToken);

    Task<PlayerSnapshot?> LoadPlayerAsync(string name, string ip);

    Task<IReadOnlyList<KeyValuePair<string, string>>> LoadPreferencesAsync(string name);

    Task<PoolStats?> LoadStatsAsync(string name);

    void SetPreference(string name, string key, string value);

    void SetRoomOccupancy(string room, int count);

    void SetAvatar(string name, byte avatar);

    void SetFlags(string name, long flags);

    void SetMoreFlags(string name, int moreFlags);

    void SetRating(string name, int rating);

    /// <summary>A rated game's result for one player.</summary>
    /// <param name="name">The player.</param>
    /// <param name="outcome">How it went for them.</param>
    /// <param name="change">What it does to their rating, whatever that is by now.</param>
    void RecordResult(string name, GameOutcome outcome, int change);

    /// <summary>Bans or mutes a player, unless they have a ban or a mute that goes on for longer (<see cref="BanSnapshot.GivesWayTo"/>).</summary>
    void Ban(string name, BanSnapshot ban, string admin, string? ip, bool isOrder);

    /// <summary>Forgets the player's ban or mute, and any from the same address, if they are over.</summary>
    void DeleteEndedBans(string name, string? ip, DateTime now);

    void InsertGame(PoolGameRecord record);
}
