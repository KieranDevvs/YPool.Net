using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Threading;
using YPool.Client.Toolkit;

namespace YPool.Client.Hosting;

/// <summary>
/// The client's clock (the original ran a timer thread per applet; here everything runs on the UI thread). It runs on the
/// display's frames: each frame calls the registered ticks with <see cref="ClientTime.NowMilliseconds"/> (they run whatever is
/// due: network, the 15 ms engine steps, toolkit timers), then <see cref="FrameClock.RaiseFrame"/> (motion
/// smoothing, then repaints flushed into this frame). When the display's frames stop coming (all windows
/// minimised, or the platform not delivering them), a timer runs the frames instead, every ~15 ms, so the network
/// and the game carry on and motion stays as smooth as the timer allows.
/// </summary>
public static class ClientClock
{
    private static readonly List<Action<long>> Ticks = [];
    private static readonly HashSet<TopLevel> TopLevels = [];
    private static DispatcherTimer? _fallback;
    private static double _lastFrameMilliseconds = double.NegativeInfinity;
    private static double _lastDisplayFrameMilliseconds = double.NegativeInfinity;

    /// <summary>Frames closer together than this are the same display frame seen by several windows.</summary>
    private const double SameFrameMilliseconds = 1.0;

    /// <summary>The timer takes over when the display hasn't delivered a frame for this long.</summary>
    private const double FallbackAfterMilliseconds = 50;

    public static void Register(Action<long> tick)
    {
        Ticks.Add(tick);

        if (_fallback is null)
        {
            _fallback = new DispatcherTimer(TimeSpan.FromMilliseconds(15), DispatcherPriority.Render, (_, _) =>
            {
                var now = ClientTime.NowMillisecondsExact;

                if (now - _lastDisplayFrameMilliseconds >= FallbackAfterMilliseconds && now - _lastFrameMilliseconds >= SameFrameMilliseconds)
                {
                    RunFrame(fromDisplay: false);
                }
            });
            _fallback.Start();
        }
    }

    public static void Unregister(Action<long> tick) => Ticks.Remove(tick);

    /// <summary>A window whose frames drive the clock (until it closes).</summary>
    public static void Attach(TopLevel topLevel)
    {
        if (TopLevels.Add(topLevel))
        {
            Diagnostics.Log($"clock: frames from window '{(topLevel as Window)?.Title}'");
            topLevel.RequestAnimationFrame(_ => OnAnimationFrame(topLevel));
        }
    }

    public static void Detach(TopLevel topLevel) => TopLevels.Remove(topLevel);

    private static void OnAnimationFrame(TopLevel topLevel)
    {
        if (!TopLevels.Contains(topLevel))
        {
            return;
        }

        // Ask for the next frame first: nothing that goes wrong in this one may stop the loop.
        topLevel.RequestAnimationFrame(_ => OnAnimationFrame(topLevel));
        var now = ClientTime.NowMillisecondsExact;
        _lastDisplayFrameMilliseconds = now;

        // One display frame reaches every window; run it once.
        if (now - _lastFrameMilliseconds >= SameFrameMilliseconds)
        {
            RunFrame(fromDisplay: true);
        }
    }

    private static void RunFrame(bool fromDisplay)
    {
        var now = ClientTime.NowMillisecondsExact;
        Diagnostics.CountFrame(now, fromDisplay);
        _lastFrameMilliseconds = now;
        var nowMilliseconds = (long)now;

        try
        {
            foreach (var tick in Ticks.ToArray())
            {
                tick(nowMilliseconds);
            }

            FrameClock.RaiseFrame(now);
            Diagnostics.CountWork(ClientTime.NowMillisecondsExact - now);
        }
        catch (Exception exception)
        {
            Diagnostics.Log($"frame error: {exception}");
            Console.Error.WriteLine(exception);
        }
    }
}
