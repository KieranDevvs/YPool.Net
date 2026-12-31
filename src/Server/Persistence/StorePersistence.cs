using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using YPool.Data;

namespace YPool.Server.Persistence;

/// <summary>
/// <see cref="IPoolPersistence"/> over <see cref="PoolStore"/> and <see cref="AccountService"/>: one background
/// worker runs the operations one at a time in submission order (the role of the original's database queue).
/// </summary>
public sealed class StorePersistence(PoolStore store, AccountService accounts, ILogger<StorePersistence> log)
    : BackgroundService, IPoolPersistence
{
    private readonly Channel<Func<CancellationToken, Task>> _work =
        Channel.CreateUnbounded<Func<CancellationToken, Task>>(new UnboundedChannelOptions { SingleReader = true });

    public Task<IReadOnlyList<PoolRoom>> LoadRoomsAsync() => Query(cancellationToken => store.LoadRoomsAsync(cancellationToken));

    public Task<LoginCheck> CheckLoginAsync(string name, string sessionToken) => Query(async cancellationToken =>
    {
        if (!AccountService.IsValidName(name) || !await store.AccountExistsAsync(name, cancellationToken))
        {
            return LoginCheck.UnknownName;
        }

        return await accounts.IsValidSessionAsync(name, sessionToken, cancellationToken) ? LoginCheck.Ok : LoginCheck.InvalidToken;
    });

    public Task<long?> EnterRoomAsync(string name, string room, long carriesOn) =>
        Query(cancellationToken => store.EnterRoomAsync(name, room, carriesOn, cancellationToken));

    public void KeepSignedIn(string name, string sessionToken) =>
        Execute(async cancellationToken => await accounts.KeepSignedInAsync(name, sessionToken, cancellationToken), $"keep {name} signed in");

    public Task<PlayerSnapshot?> LoadPlayerAsync(string name, string ip) => Query(cancellationToken => store.LoadPlayerAsync(name, ip, cancellationToken));

    public Task<IReadOnlyList<KeyValuePair<string, string>>> LoadPreferencesAsync(string name) =>
        Query(cancellationToken => store.LoadPreferencesAsync(name, AccountPreferences.PoolRoomKeys, cancellationToken));

    public Task<PoolStats?> LoadStatsAsync(string name) => Query(cancellationToken => store.LoadStatsAsync(name, cancellationToken));

    public void SetPreference(string name, string key, string value) =>
        Execute(async cancellationToken => await store.SetPreferenceAsync(name, key, value, cancellationToken), $"set preference {key} for {name}");

    public void SetRoomOccupancy(string room, int count) =>
        Execute(cancellationToken => store.SetRoomOccupancyAsync(room, count, cancellationToken), $"update occupancy of {room}");

    public void SetAvatar(string name, byte avatar) => Execute(cancellationToken => store.SetAvatarAsync(name, avatar, cancellationToken), $"set avatar of {name}");

    public void SetFlags(string name, long flags) => Execute(cancellationToken => store.SetFlagsAsync(name, flags, cancellationToken), $"set flags of {name}");

    public void SetMoreFlags(string name, int moreFlags) =>
        Execute(cancellationToken => store.SetMoreFlagsAsync(name, moreFlags, cancellationToken), $"set public flags of {name}");

    public void SetRating(string name, int rating) => Execute(cancellationToken => store.SetRatingAsync(name, rating, cancellationToken), $"set rating of {name}");

    public void RecordResult(string name, GameOutcome outcome, int change) =>
        Execute(cancellationToken => store.RecordResultAsync(name, outcome, change, cancellationToken), $"record {outcome} for {name}");

    public void Ban(string name, BanSnapshot ban, string admin, string? ip, bool isOrder) => Execute(
        cancellationToken => store.BanAsync(name, ban.Type, ban.Date, ban.Minutes, ban.Reason, admin, ip, isOrder, cancellationToken), $"{ban.Type} {name}");

    public void DeleteEndedBans(string name, string? ip, DateTime now) =>
        Execute(cancellationToken => store.DeleteEndedBansAsync(name, ip, now, cancellationToken), $"delete ban of {name}");

    public void InsertGame(PoolGameRecord record) => Execute(cancellationToken => store.InsertGameAsync(record, cancellationToken), "insert game record");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Drain what was queued before shutdown so finished games and ratings are not lost.
        await foreach (var work in _work.Reader.ReadAllAsync(CancellationToken.None))
        {
            await work(CancellationToken.None);
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _work.Writer.TryComplete();
        await base.StopAsync(cancellationToken);
    }

    private Task<T> Query<T>(Func<CancellationToken, Task<T>> query)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var queued = _work.Writer.TryWrite(async cancellationToken =>
        {
            try
            {
                completion.SetResult(await query(cancellationToken));
            }
            catch (Exception exception)
            {
                log.LogError(exception, "Database query failed");
                completion.SetException(exception);
            }
        });

        if (!queued)
        {
            completion.SetException(new ObjectDisposedException(nameof(StorePersistence)));
        }

        return completion.Task;
    }

    private void Execute(Func<CancellationToken, Task> write, string what)
    {
        _work.Writer.TryWrite(async cancellationToken =>
        {
            try
            {
                await write(cancellationToken);
            }
            catch (Exception exception)
            {
                log.LogError(exception, "Database write failed: {What}", what);
            }
        });
    }
}
