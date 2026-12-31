using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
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
    private readonly BlockingCollection<WorkItem> _queue = new();
    private readonly ILogger _log;
    private readonly TimeSpan _tick;
    private Action? _onTick;
    private Thread? _thread;
    private long _busyTimestamps;
    private long _workCount;

    // Output queued during the current burst of work, sent when it ends (loop thread only).
    private readonly List<IGameFlush> _flushes = [];
    private int _sinceFlush;

    /// <summary>The most work items run before queued output is sent anyway, however busy the loop is.</summary>
    private const int FlushEvery = 64;

    public GameLoop(ILogger<GameLoop> log, TimeSpan? tick = null)
    {
        _log = log;
        _tick = tick ?? TimeSpan.FromMilliseconds(15);
    }

    public int ManagedThreadId => _thread?.ManagedThreadId ?? -1;

    /// <summary>The loop was started, and has finished.</summary>
    internal bool HasEnded => _thread is { IsAlive: false };

    /// <summary>How long stopping waits for the work in hand.</summary>
    internal TimeSpan StopPatience { get; init; } = TimeSpan.FromSeconds(5);

    public bool IsOnLoop => Environment.CurrentManagedThreadId == ManagedThreadId;

    /// <summary>
    /// Time the loop spends running work and ticks (not waiting), once <see cref="MeasureBusyTime"/> is on. The loop
    /// is the one thread all game state runs on, so this is what bounds how much a server can take.
    /// </summary>
    public TimeSpan BusyTime => Stopwatch.GetElapsedTime(0, Volatile.Read(ref _busyTimestamps));

    /// <summary>Work items and ticks run while <see cref="MeasureBusyTime"/> was on.</summary>
    public long WorkCount => Volatile.Read(ref _workCount);

    /// <summary>Measure <see cref="BusyTime"/> (off by default: it reads the clock twice per work item).</summary>
    public bool MeasureBusyTime { get; set; }

    /// <summary>
    /// On the loop: <paramref name="target"/> has output queued; flush it when the current burst of work ends (the
    /// queue is empty, or <see cref="FlushEvery"/> items have run). Messages from consecutive work items then go out
    /// in one write per connection instead of one each, in the same order. Each target is added once per burst.
    /// </summary>
    public void FlushAfterWork(IGameFlush target) => _flushes.Add(target);

    private void FlushPending()
    {
        _sinceFlush = 0;

        // A flush only signals a connection's writer, so the list can't change while it runs.
        foreach (var target in _flushes)
        {
            target.Flush();
        }

        _flushes.Clear();
    }

    public void Start(Action onTick)
    {
        _onTick = onTick;
        _thread = new Thread(Run) { IsBackground = true, Name = "YPool game loop" };
        _thread.Start();
    }

    public void Post(Action work) => Enqueue(new WorkItem(work, null, 0, null));

    public void Post(IGameWork work, int argument, object? state) => Enqueue(new WorkItem(null, work, argument, state));

    private void Enqueue(WorkItem item)
    {
        try
        {
            if (!_queue.IsAddingCompleted)
            {
                _queue.Add(item);
            }
        }
        catch (InvalidOperationException)
        {
            // Shutting down, or gone.
        }
    }

    /// <summary>Either a closure or a work object with its argument (stored by value: posting one allocates nothing).</summary>
    private readonly record struct WorkItem(Action? Action, IGameWork? Work, int Argument, object? State)
    {
        public void Run()
        {
            if (Action is not null)
            {
                Action();
            }
            else
            {
                Work!.Run(Argument, State);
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

    /// <summary>Has the loop finish the work it has been given, and waits for that (see <see cref="StopPatience"/>).</summary>
    /// <returns>Whether it has ended.</returns>
    public bool Stop()
    {
        if (_thread is null)
        {
            _queue.CompleteAdding();

            return true;
        }

        // The loop closes its queue itself, as its last work. If it were closed from here while the loop waits on it, the
        // loop could notice seconds late on a busy computer; it wakes for work at once.
        Post(_queue.CompleteAdding);

        return _thread.Join(StopPatience);
    }

    public void Dispose()
    {
        // A loop that is still busy needs its queue: then it's left to the garbage collector.
        if (Stop())
        {
            _queue.Dispose();
        }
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
                RunSafely(new WorkItem(_onTick, null, 0, null));
                FlushIfIdle();
                nextTick += _tick;

                // After a stall, don't try to catch up with a burst of ticks.
                if (clock.Elapsed - nextTick > _tick * 10)
                {
                    nextTick = clock.Elapsed + _tick;
                }

                continue;
            }

            var wait = (int)Math.Ceiling((nextTick - now).TotalMilliseconds);

            // Output waiting to go means no waiting here: send it first, then wait.
            if (_queue.TryTake(out var work, _flushes.Count > 0 ? 0 : wait))
            {
                RunSafely(work);
                FlushIfIdle();
            }
            else if (_flushes.Count > 0)
            {
                FlushPending();
            }
        }
    }

    /// <summary>Sends queued output once nothing else is waiting to run (or after a long burst).</summary>
    private void FlushIfIdle()
    {
        if (_flushes.Count > 0 && (_queue.Count == 0 || ++_sinceFlush >= FlushEvery))
        {
            FlushPending();
        }
    }

    private void RunSafely(WorkItem work)
    {
        if (work.Action is null && work.Work is null)
        {
            return;
        }

        var start = MeasureBusyTime ? Stopwatch.GetTimestamp() : 0;

        try
        {
            work.Run();
        }
        catch (Exception exception)
        {
            _log.LogError(exception, "Unhandled error on the game loop");
        }

        if (start != 0)
        {
            Volatile.Write(ref _busyTimestamps, _busyTimestamps + (Stopwatch.GetTimestamp() - start));
            Volatile.Write(ref _workCount, _workCount + 1);
        }
    }
}
