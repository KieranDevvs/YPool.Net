using System;
using System.Collections.Generic;

namespace YPool.Client.Toolkit;

/// <summary>
/// <c>y.utils.TimerEngine</c> without its thread: <see cref="Advance"/> runs the ticks that are due. Container
/// repaint timers run at once; everything else is queued on the processor's pool, as in Java.
/// </summary>
public sealed class TimerEngine(long atomicInterval) : IProcessHandler
{
    private readonly List<TimerEntry> _entries = [];
    private Processor? _processor;
    private long _pendingMilliseconds;

    public long AtomicInterval => atomicInterval;

    public TimerEntry Add(ITimerHandler handler) => Add(handler, -1);

    public TimerEntry Add(ITimerHandler handler, long interval) => Add(handler, interval, true);

    public TimerEntry Add(ITimerHandler handler, long interval, bool enabled)
    {
        var timer = new TimerEntry(this, handler, interval, enabled);
        _entries.Add(timer);

        return timer;
    }

    public void Remove(TimerEntry entry) => _entries.Remove(entry);

    internal void SetProcessor(Processor processor) => _processor = processor;

    /// <summary>Runs the engine's ticks for <paramref name="elapsedMilliseconds"/> (catching up at most <paramref name="maxTicks"/>).</summary>
    public void Advance(long elapsedMilliseconds, int maxTicks = 200)
    {
        _pendingMilliseconds += elapsedMilliseconds;
        var ticks = 0;

        while (_pendingMilliseconds >= atomicInterval)
        {
            _pendingMilliseconds -= atomicInterval;

            if (ticks++ >= maxTicks)
            {
                _pendingMilliseconds = 0;
                break;
            }

            Tick();
        }
    }

    /// <summary>Java <c>process</c> (or <c>simplyProcess</c> with no processor): one tick.</summary>
    internal void Tick()
    {
        TimerEntry[] list = [.. _entries];

        foreach (var entry in list)
        {
            entry.ProcessedTime += atomicInterval;

            if (_processor is null || entry.Handler is YahooContainer)
            {
                DoTimer(entry);
            }
            else
            {
                _processor.Pool.Add(this, 0, entry);

                if (entry.ProcessedTime + atomicInterval > entry.NextDue)
                {
                    _processor.GetContainer()?.WakeUp();
                }
            }
        }
    }

    private void DoTimer(TimerEntry entry)
    {
        try
        {
            if (entry.Interval == -1)
            {
                entry.Handler?.HandleTimer(entry.ProcessedTime);
            }
            else
            {
                while (entry.ProcessedTime > entry.NextDue)
                {
                    entry.NextDue += entry.Interval;
                    entry.Handler?.HandleTimer(entry.ProcessedTime);
                }
            }
        }
        catch (Exception exception)
        {
            if (_processor is not null)
            {
                _processor.HandleError(exception);
            }
            else
            {
                throw;
            }
        }
    }

    public void Process(int code, object? obj) => DoTimer((TimerEntry)obj!);
}
