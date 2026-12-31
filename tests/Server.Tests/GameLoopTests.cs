using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using YPool.Server.Rooms;

namespace YPool.Server.Tests;

/// <summary>The game thread: work in order, closure-free work items, and output flushed once a burst of work ends.</summary>
public sealed class GameLoopTests : IDisposable
{
    private readonly GameLoop _loop = new(NullLogger<GameLoop>.Instance, TimeSpan.FromHours(1));
    private readonly List<string> _log = [];
    private readonly ManualResetEventSlim _done = new();

    public void Dispose()
    {
        _loop.Dispose();
        _done.Dispose();
    }

    private sealed class Recorder(List<string> log, string name) : IGameFlush, IGameWork
    {
        public void Flush() => log.Add($"flush {name}");

        public void Run(int argument, object? state) => log.Add($"{name} {argument} {state}");
    }

    [Fact]
    public void WorkRunsInOrderWithAndWithoutClosures()
    {
        var work = new Recorder(_log, "item");
        _loop.Post(() => _log.Add("closure"));
        _loop.Post(work, 7, "seven");
        _loop.Post(() => _done.Set());
        _loop.Start(() => { });

        Assert.True(_done.Wait(TimeSpan.FromSeconds(10)));
        Assert.Equal(["closure", "item 7 seven"], _log);
    }

    [Fact]
    public void OutputQueuedDuringABurstIsFlushedWhenItEnds()
    {
        var first = new Recorder(_log, "first");
        var second = new Recorder(_log, "second");

        // Three items queued before the loop starts: one burst.
        _loop.Post(() =>
        {
            _log.Add("a");
            _loop.FlushAfterWork(first);
        });
        _loop.Post(() =>
        {
            _log.Add("b");
            _loop.FlushAfterWork(second);
        });
        _loop.Post(() => _log.Add("c"));
        _loop.Start(() => { });
        SpinWait.SpinUntil(() => _log.Count == 5, TimeSpan.FromSeconds(10));

        Assert.Equal(["a", "b", "c", "flush first", "flush second"], _log);
    }

    [Fact]
    public void AnEndlessBurstStillFlushesEverySixtyFourItems()
    {
        var target = new Recorder(_log, "x");
        var started = new ManualResetEventSlim();

        // Keep the queue from emptying: each item posts the next.
        void Next(int remaining)
        {
            _log.Add("work");
            _loop.FlushAfterWork(target);

            if (remaining > 0)
            {
                _loop.Post(() => Next(remaining - 1));
            }
            else
            {
                started.Set();
            }
        }

        _loop.Post(() => Next(200));
        _loop.Start(() => { });
        Assert.True(started.Wait(TimeSpan.FromSeconds(10)));
        SpinWait.SpinUntil(() => _log.LastOrDefault() == "flush x", TimeSpan.FromSeconds(10));

        // Flushes came while the work went on, not only at the end.
        var firstFlush = _log.IndexOf("flush x");
        Assert.InRange(firstFlush, 1, 140);
        Assert.True(_log.Count(entry => entry == "flush x") >= 3);
    }

    [Fact]
    public void StoppingFinishesTheWorkThatIsWaiting()
    {
        _loop.Start(() => { });
        _loop.Post(() => Assert.True(_done.Wait(TimeSpan.FromSeconds(10))));

        foreach (var number in Enumerable.Range(1, 3))
        {
            _loop.Post(() => _log.Add($"work {number}"));
        }

        _done.Set();
        _loop.Stop();

        Assert.True(_loop.HasEnded);
        Assert.Equal(["work 1", "work 2", "work 3"], _log);
    }

    /// <summary>An exception on its thread would end the whole program.</summary>
    [Fact]
    public void ALoopThrownAwayWhileItIsBusyStillEndsInOrder()
    {
        var loop = new GameLoop(NullLogger<GameLoop>.Instance, TimeSpan.FromHours(1)) { StopPatience = TimeSpan.FromMilliseconds(50) };
        loop.Start(() => { });
        loop.Post(() => Assert.True(_done.Wait(TimeSpan.FromSeconds(10))));
        loop.Post(() => _log.Add("work"));

        loop.Dispose();
        Assert.False(loop.HasEnded);
        _done.Set();

        Assert.True(SpinWait.SpinUntil(() => loop.HasEnded, TimeSpan.FromSeconds(10)));
        Assert.Equal(["work"], _log);
    }

    /// <summary>As when the database answers after the server has closed.</summary>
    [Fact]
    public void WorkForALoopThatIsGoneIsIgnored()
    {
        _loop.Start(() => { });
        _loop.Dispose();

        _loop.Post(() => _log.Add("work"));

        Assert.Empty(_log);
    }

    [Fact]
    public async Task InvokeWaitsForTheWork()
    {
        _loop.Start(() => { });
        var ran = false;
        await _loop.InvokeAsync(() => ran = true);
        Assert.True(ran);
    }
}
