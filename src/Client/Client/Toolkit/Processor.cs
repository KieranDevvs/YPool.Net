using System;
namespace YPool.Client.Toolkit;

/// <summary>
/// <c>y.utils.Processor</c>: one per applet (or standalone frame): the timer engine, the work queue and the active
/// container. Java ran timers on a thread and the queued work during canvas painting, under one lock; here the UI
/// calls <see cref="Tick"/> on its own thread about every 15 ms.
/// </summary>
public sealed class Processor
{
    private long _lastTickMilliseconds = -1;

    public Processor(int atomicInterval = 15)
    {
        Timers = new TimerEngine(atomicInterval);
        Timers.SetProcessor(this);
    }

    public ProcessPool Pool { get; } = new();

    /// <summary>Java <c>timerHandler</c>.</summary>
    public TimerEngine Timers { get; }

    /// <summary>The applet's own container (Java <c>defaultContainer</c>).</summary>
    public YahooContainer? DefaultContainer { get; internal set; }

    /// <summary>The container that last had the focus (Java <c>container</c>).</summary>
    public YahooContainer? Container { get; internal set; }

    /// <summary>Unhandled exceptions from event handlers, timers and queued work.</summary>
    public event Action<Exception>? Error;

    public void AddProcess(IProcessHandler handler, int code, object? obj)
    {
        Pool.Add(handler, code, obj);
        GetContainer()?.WakeUp();
    }

    public YahooContainer? GetContainer() => Container ?? DefaultContainer;

    public void HandleError(Exception error)
    {
        if (Error is null)
        {
            Console.Error.WriteLine(error);
        }
        else
        {
            Error(error);
        }
    }

    public bool IsActive => true;

    /// <summary>Runs the timers that are due and the queued work.</summary>
    public void Tick(long nowMilliseconds)
    {
        var elapsed = _lastTickMilliseconds < 0 ? Timers.AtomicInterval : nowMilliseconds - _lastTickMilliseconds;
        _lastTickMilliseconds = nowMilliseconds;

        try
        {
            Timers.Advance(Math.Max(0, elapsed));
            Pool.Process();
        }
        catch (Exception exception)
        {
            HandleError(exception);
        }
    }
}
