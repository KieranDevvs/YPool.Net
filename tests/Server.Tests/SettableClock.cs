using System;

namespace YPool.Server.Tests;

/// <summary>
/// A computer's clock that can be set, as a real one: the calendar changes, and the time that passes does not. (In
/// <see cref="Microsoft.Extensions.Time.Testing.FakeTimeProvider"/> both do.)
/// </summary>
internal sealed class SettableClock : TimeProvider
{
    private DateTimeOffset _calendar = new(2026, 10, 25, 12, 0, 0, TimeSpan.Zero);
    private TimeSpan _passed;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override DateTimeOffset GetUtcNow() => _calendar;

    public override long GetTimestamp() => _passed.Ticks;

    /// <summary>Time passes.</summary>
    public void Pass(TimeSpan time)
    {
        _passed += time;
        _calendar += time;
    }

    /// <summary>Somebody sets the clock this much further.</summary>
    public void Set(TimeSpan further) => _calendar += further;
}
