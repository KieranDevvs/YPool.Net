namespace YPool.Client.Toolkit;

/// <summary><c>y.utils.TimerEntry</c>.</summary>
public sealed class TimerEntry
{
    internal TimerEntry(TimerEngine engine, ITimerHandler handler, long interval, bool enabled)
    {
        Engine = engine;
        Handler = handler;
        Interval = interval;
        Enabled = enabled;
        Start();
    }

    /// <summary>Time since <see cref="Start"/> (Java <c>processedTime</c>).</summary>
    public long ProcessedTime;

    /// <summary>-1: called every tick; otherwise called once per interval elapsed.</summary>
    public long Interval;

    /// <summary>Java <c>tempInterval</c>: when the next call is due.</summary>
    public long NextDue;

    public ITimerHandler? Handler;

    public TimerEngine Engine { get; }

    public bool Enabled;

    public void SetInterval(long interval) => Interval = interval;

    public void Start()
    {
        ProcessedTime = 0;

        if (Interval >= 0)
        {
            NextDue = Interval;
        }
    }

    public void Stop() => Engine.Remove(this);
}
