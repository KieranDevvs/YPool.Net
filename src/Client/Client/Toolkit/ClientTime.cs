using System.Diagnostics;

namespace YPool.Client.Toolkit;

/// <summary>
/// The client's monotonic clock: high resolution on every platform (<c>Environment.TickCount64</c> only advances in
/// ~15.6 ms steps on Windows, which made the fixed 15 ms engine steps land unevenly on frames).
/// </summary>
public static class ClientTime
{
    private static readonly long Start = Stopwatch.GetTimestamp();

    /// <summary>Milliseconds since the client started.</summary>
    public static long NowMilliseconds => (long)Stopwatch.GetElapsedTime(Start).TotalMilliseconds;

    /// <summary>Milliseconds since the client started, with the fraction (for motion smoothing).</summary>
    public static double NowMillisecondsExact => Stopwatch.GetElapsedTime(Start).TotalMilliseconds;
}
