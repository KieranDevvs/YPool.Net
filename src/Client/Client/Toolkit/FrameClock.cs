using System;
using System.Collections.Generic;

namespace YPool.Client.Toolkit;

/// <summary>
/// The display's frames, as the host drives them: after the ticks of a frame run, <see cref="Frame"/> lets views
/// prepare what this frame shows (motion smoothing), then <see cref="FlushRepaints"/> sends pending repaints so they
/// are drawn in the same frame.
/// </summary>
public static class FrameClock
{
    /// <summary>A frame is about to be drawn (argument: <see cref="ClientTime.NowMillisecondsExact"/>).</summary>
    public static event Action<double>? Frame;

    /// <summary>Pending repaints should go out now.</summary>
    public static event Action? FlushRepaints;

    public static void RaiseFrame(double nowMilliseconds)
    {
        Frame?.Invoke(nowMilliseconds);
        FlushRepaints?.Invoke();
    }

    private static readonly Dictionary<object, double> KeepUntil = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Asks for <paramref name="surface"/> to be redrawn on every display frame until <paramref name="untilMilliseconds"/>
    /// (<see cref="ClientTime.NowMillisecondsExact"/>), even when nothing on it changed: while things move. A display frame
    /// with nothing to draw lets the platform's render loop go idle, and the next frame then comes late (on
    /// Windows, ~28 ms instead of one refresh), which shows as stutter.
    /// </summary>
    public static void KeepRendering(object surface, double untilMilliseconds)
    {
        if (!KeepUntil.TryGetValue(surface, out var until) || untilMilliseconds > until)
        {
            KeepUntil[surface] = untilMilliseconds;
        }
    }

    /// <summary>Whether <paramref name="surface"/> should be redrawn this frame (see <see cref="KeepRendering"/>).</summary>
    public static bool ShouldKeepRendering(object surface, double nowMilliseconds)
    {
        if (!KeepUntil.TryGetValue(surface, out var until))
        {
            return false;
        }

        if (nowMilliseconds < until)
        {
            return true;
        }

        KeepUntil.Remove(surface);

        return false;
    }
}
