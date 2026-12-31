using System;
using System.Diagnostics;

namespace YPool.Client.Toolkit;

/// <summary>
/// The client's monotonic clock: high resolution on every platform (<c>Environment.TickCount64</c> only advances in
/// ~15.6 ms steps on Windows, which made the fixed 15 ms engine steps land unevenly on frames).
/// </summary>
public static class ClientTime
{
    private static readonly long Start = Stopwatch.GetTimestamp();

    [ThreadStatic]
    private static Func<double>? _simulated;

    /// <summary>Another clock for the calling thread to go by: a hook for tests. Null: the computer's.</summary>
    internal static Func<double>? Simulated
    {
        get => _simulated;
        set => _simulated = value;
    }

    /// <summary>Milliseconds since the client started.</summary>
    public static long NowMilliseconds => (long)NowMillisecondsExact;

    /// <summary>Milliseconds since the client started, with the fraction (for motion smoothing).</summary>
    public static double NowMillisecondsExact => _simulated?.Invoke() ?? Stopwatch.GetElapsedTime(Start).TotalMilliseconds;
}
