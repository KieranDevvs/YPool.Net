using System;
using System.Collections.Concurrent;
using YPool.Server.Rooms;

namespace YPool.Server.Tests;

/// <summary>Game-loop stand-in for tests: work is queued and run by <see cref="RunPending"/> on the test thread.</summary>
internal sealed class ManualScheduler : IGameScheduler
{
    private readonly ConcurrentQueue<Action> _queue = new();

    public void Post(Action work) => _queue.Enqueue(work);

    public void RunPending()
    {
        while (_queue.TryDequeue(out var work))
        {
            work();
        }
    }
}
