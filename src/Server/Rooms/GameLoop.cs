using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace YPool.Server.Rooms;

/// <summary>
/// The game thread. The original gave every connection, table timer and database call its own thread and guarded shared
/// state with locks; the port runs all game state on this one thread instead: network input, database
/// completions and the 15 ms physics tick (the original's per-table timer) are queued here in order.
/// </summary>
public sealed class GameLoop : IGameScheduler, IDisposable
{
    private readonly BlockingCollection<Action> _queue = new();
    private readonly ILogger _log;
    private readonly TimeSpan _tick;
    private Action? _onTick;
    private Thread? _thread;

    public GameLoop(ILogger<GameLoop> log, TimeSpan? tick = null)
    {
        _log = log;
        _tick = tick ?? TimeSpan.FromMilliseconds(15);
    }

    public int ManagedThreadId => _thread?.ManagedThreadId ?? -1;

    public bool IsOnLoop => Environment.CurrentManagedThreadId == ManagedThreadId;

    public void Start(Action onTick)
    {
        _onTick = onTick;
        _thread = new Thread(Run) { IsBackground = true, Name = "YPool game loop" };
        _thread.Start();
    }

    public void Post(Action work)
    {
        if (!_queue.IsAddingCompleted)
        {
            try
            {
                _queue.Add(work);
            }
            catch (InvalidOperationException)
            {
                // Shutting down.
            }
        }
    }

    /// <summary>Runs <paramref name="work"/> on the loop and waits for it (for shutdown and tests).</summary>
    public Task InvokeAsync(Action work)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Post(() =>
        {
            try
            {
                work();
                done.SetResult();
            }
            catch (Exception exception)
            {
                done.SetException(exception);
            }
        });

        return done.Task;
    }

    public void Stop()
    {
        _queue.CompleteAdding();
        _thread?.Join(TimeSpan.FromSeconds(5));
    }

    public void Dispose()
    {
        Stop();
        _queue.Dispose();
    }

    private void Run()
    {
        // Messages concatenate numbers into text (ratings, durations): format them as the original did.
        Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        var clock = Stopwatch.StartNew();
        var nextTick = _tick;

        while (!_queue.IsCompleted)
        {
            var now = clock.Elapsed;

            if (now >= nextTick)
            {
                RunSafely(_onTick);
                nextTick += _tick;

                // After a stall, don't try to catch up with a burst of ticks.
                if (clock.Elapsed - nextTick > _tick * 10)
                {
                    nextTick = clock.Elapsed + _tick;
                }

                continue;
            }

            var wait = (int)Math.Ceiling((nextTick - now).TotalMilliseconds);

            if (_queue.TryTake(out var work, wait))
            {
                RunSafely(work);
            }
        }
    }

    private void RunSafely(Action? work)
    {
        if (work is null)
        {
            return;
        }

        try
        {
            work();
        }
        catch (Exception exception)
        {
            _log.LogError(exception, "Unhandled error on the game loop");
        }
    }
}
