namespace YPool.Client.Drawing;

/// <summary>How a canvas is drawn on screen.</summary>
public sealed record RenderSettings
{
    /// <summary>Device pixels per logical (applet) pixel.</summary>
    public float Scale { get; init; } = 1;

    /// <summary>Antialiased text. Off reproduces the original applet's pixels exactly.</summary>
    public bool TextAntialias { get; init; }

    /// <summary>Smooth image scaling when <see cref="Scale"/> isn't a whole number (otherwise images stay crisp).</summary>
    public bool SmoothImages { get; init; } = true;

    public static RenderSettings Exact { get; } = new();
}
