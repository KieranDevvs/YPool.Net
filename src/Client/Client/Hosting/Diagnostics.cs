using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using YPool.Client.Toolkit;

namespace YPool.Client.Hosting;

/// <summary>
/// Opt-in diagnostics (<c>YPOOL_FRAMESTATS=1</c>, <c>YPOOL_MOTIONTRACE=1</c>): written to the console when there is
/// one and always to <see cref="LogPath"/> (a Windows GUI app has no console).
/// </summary>
public static class Diagnostics
{
    private static readonly bool FrameStats = Environment.GetEnvironmentVariable("YPOOL_FRAMESTATS") is "1" or "2";

    /// <summary><c>YPOOL_FRAMESTATS=2</c>: also one line per frame and per table render.</summary>
    private static readonly bool EveryFrame = Environment.GetEnvironmentVariable("YPOOL_FRAMESTATS") is "2";
    private static readonly object Gate = new();
    private static StreamWriter? _file;

    public static bool Enabled => FrameStats || MotionProbe.Enabled;

    /// <summary>Where the log goes: <c>YPOOL_DIAGLOG</c>, or <c>ypool-diagnostics.log</c> in the current directory.</summary>
    public static string LogPath { get; } = Environment.GetEnvironmentVariable("YPOOL_DIAGLOG") is { Length: > 0 } path
        ? path
        : Path.Combine(Environment.CurrentDirectory, "ypool-diagnostics.log");

    public static void Log(string line)
    {
        if (!Enabled)
        {
            return;
        }

        line = $"{DateTime.Now.ToString("HH:mm:ss.fff", System.Globalization.CultureInfo.InvariantCulture)} {line}";

        lock (Gate)
        {
            try
            {
                if (_file is null)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
                    _file = new StreamWriter(LogPath, append: false) { AutoFlush = true };
                }

                _file.WriteLine(line);
            }
            catch
            {
                // diagnostics never break the client
            }
        }

        try
        {
            Console.Error.WriteLine(line);
        }
        catch
        {
        }
    }

    private static double _start = -1;
    private static double _last;
    private static double _maxGap;
    private static int _frames;
    private static int _displayFrames;
    private static int _timerFrames;
    private static int _renders;
    private static readonly List<double> Intervals = [];
    private static double _workSum;
    private static double _workMax;
    private static double _renderSum;
    private static double _renderMax;
    private static double _lastGap;
    private static int _workCount;

    /// <summary>How long a frame's ticks took (UI thread).</summary>
    public static void CountWork(double milliseconds)
    {
        if (!FrameStats)
        {
            return;
        }

        if (EveryFrame)
        {
            Log($"F gap {_lastGap:F2} ticks {milliseconds:F2}{(MotionProbe.Ball is { } ballPosition ? $" ball {ballPosition.X},{ballPosition.Y}" : "")}");
        }

        _workSum += milliseconds;
        _workMax = Math.Max(_workMax, milliseconds);
        _workCount++;
    }

    /// <summary>A frame ran (from the display, or from the fallback timer).</summary>
    public static void CountFrame(double now, bool fromDisplay)
    {
        if (!FrameStats)
        {
            return;
        }

        if (_start < 0)
        {
            _start = _last = now;
        }

        _maxGap = Math.Max(_maxGap, now - _last);
        _lastGap = now - _last;

        if (now > _last)
        {
            Intervals.Add(now - _last);
        }

        _last = now;
        _frames++;

        if (fromDisplay)
        {
            _displayFrames++;
        }
        else
        {
            _timerFrames++;
        }

        if (now - _start >= 1000)
        {
            var seconds = (now - _start) / 1000;
            Intervals.Sort();
            var median = Intervals.Count > 0 ? Intervals[Intervals.Count / 2] : 0;
            var percentile95 = Intervals.Count > 0 ? Intervals[(int)(Intervals.Count * 0.95)] : 0;
            var late = Intervals.Count(interval => interval > median * 1.5);

            Log($"frames: {_frames / seconds:F1}/s ({_displayFrames / seconds:F1} from the display, {_timerFrames / seconds:F1} from the timer), " +
                $"interval median {median:F1} ms, 95% {percentile95:F1} ms, {late} late (>1.5x median), longest {_maxGap:F1} ms; " +
                $"ticks avg {(_workCount > 0 ? _workSum / _workCount : 0):F1} max {_workMax:F1} ms; " +
                $"table renders {_renders / seconds:F1}/s, paint avg {(_renders > 0 ? _renderSum / _renders : 0):F1} max {_renderMax:F1} ms; " +
                $"smooth motion {(ClientSettings.SmoothMotion ? "on" : "off")}");

            Intervals.Clear();
            _workSum = _workMax = _renderSum = _renderMax = 0;
            _workCount = 0;
            _start = now;
            _frames = _displayFrames = _timerFrames = _renders = 0;
            _maxGap = 0;
        }
    }

    /// <summary>The table window's canvas rendered (and how long its paint took).</summary>
    public static void CountRender(double paintMilliseconds)
    {
        if (!FrameStats)
        {
            return;
        }

        if (EveryFrame)
        {
            Log($"R paint {paintMilliseconds:F2}{(MotionProbe.Ball is { } ballPosition ? $" ball {ballPosition.X},{ballPosition.Y}" : "")}");
        }

        _renders++;
        _renderSum += paintMilliseconds;
        _renderMax = Math.Max(_renderMax, paintMilliseconds);
    }
}
