using System;

namespace YPool.Client.Toolkit;

/// <summary>
/// <c>YPOOL_MOTIONTRACE=1</c>: after each shot, one line about the frames the table window actually rendered while a
/// ball moved (rate, how far the fastest ball moved per rendered frame, frames where it didn't, the longest gap).
/// </summary>
public static class MotionProbe
{
    public static bool Enabled { get; } = Environment.GetEnvironmentVariable("YPOOL_MOTIONTRACE") is "1";

    /// <summary>Where reports go (the host points this at its diagnostics log).</summary>
    public static Action<string> Output { get; set; } = line => Console.Error.WriteLine(line);

    /// <summary>The surface whose renders are measured (the table window's).</summary>
    public static object? Surface { get; set; }

    /// <summary>Where the watched ball is drawn now, or null when nothing moves.</summary>
    public static (int X, int Y)? Ball { get; set; }

    /// <summary>Which ball is watched (a change restarts the per-frame distance).</summary>
    public static int BallId { get; set; } = -1;

    private static int _lastId = -1;

    private static double _start = -1;
    private static double _last;
    private static double _maxGap;
    private static int _frames;
    private static int _still;
    private static int _maxStep;
    private static int _minStep = int.MaxValue;
    private static double _sumStep;
    private static (int X, int Y)? _lastBall;
    private static double _idleSince = -1;

    /// <summary>The surface was rendered (UI thread, after painting).</summary>
    public static void OnRendered(object surface, double now)
    {
        if (!Enabled || !ReferenceEquals(surface, Surface))
        {
            return;
        }

        if (Ball is { } ballPosition)
        {
            _idleSince = -1;

            if (_start < 0)
            {
                _start = _last = now;
                _lastBall = ballPosition;

                return;
            }

            _maxGap = Math.Max(_maxGap, now - _last);
            _last = now;

            if (BallId != _lastId)
            {
                _lastId = BallId;
                _lastBall = ballPosition;

                return;
            }

            var step = (int)Math.Round(Math.Sqrt(Math.Pow(ballPosition.X - _lastBall!.Value.X, 2) + Math.Pow(ballPosition.Y - _lastBall.Value.Y, 2)));
            _lastBall = ballPosition;
            _frames++;
            _sumStep += step;
            _maxStep = Math.Max(_maxStep, step);
            _minStep = Math.Min(_minStep, step);

            if (step == 0)
            {
                _still++;
            }
        }
        else
        {
            Idle(now);
        }
    }

    /// <summary>A frame with nothing moving (from the frame loop, as an idle table doesn't render).</summary>
    public static void Idle(double now)
    {
        if (!Enabled || _start < 0 || Ball is not null)
        {
            return;
        }

        if (_idleSince < 0)
        {
            _idleSince = now;
        }
        else if (now - _idleSince > 100)
        {
            Report();
        }
    }

    private static void Report()
    {
        var milliseconds = _last - _start;

        if (_frames > 0)
        {
            Output($"shot: {_frames} frames in {milliseconds:F0} ms ({_frames * 1000 / Math.Max(milliseconds, 1):F1}/s); ball moved per frame min {_minStep} avg {_sumStep / _frames:F1} max {_maxStep} px; {_still} frames without movement; longest gap {_maxGap:F1} ms; smooth motion {(ClientSettings.SmoothMotion ? "on" : "off")}");
        }

        _start = -1;
        _frames = _still = _maxStep = 0;
        _minStep = int.MaxValue;
        _sumStep = 0;
        _maxGap = 0;
        _idleSince = -1;
        _lastBall = null;
        _lastId = -1;
    }
}
