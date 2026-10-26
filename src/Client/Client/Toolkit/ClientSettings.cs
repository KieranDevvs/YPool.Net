using System;

namespace YPool.Client.Toolkit;

/// <summary>Client display settings (set by the host from its saved settings or command line).</summary>
public static class ClientSettings
{
    /// <summary>
    /// Draw moving balls between their last two engine positions on each display frame, for smooth motion at any
    /// refresh rate. Off: every frame shows the latest engine step exactly as the applet drew it.
    /// </summary>
    public static bool SmoothMotion { get; set; }

    /// <summary>Raised when <see cref="SmoothMotion"/> is toggled from the UI (so the host can save it).</summary>
    public static event Action<bool>? SmoothMotionChanged;

    public static void SetSmoothMotion(bool on)
    {
        SmoothMotion = on;
        SmoothMotionChanged?.Invoke(on);
    }
}
