namespace YPool.Client.Drawing;

/// <summary>How a canvas is drawn on screen.</summary>
public sealed record RenderSettings
{
    /// <summary>Device pixels per logical (applet) pixel.</summary>
    public float Scale { get; init; } = 1;

    /// <summary>Antialiased text. Off reproduces the original applet's pixels exactly (but for the hand-fixed glyphs).</summary>
    public bool TextAntialias { get; init; }

    /// <summary>
    /// The glyphs as the original drew them: FreeType's, without the hand fixes (tools/YPool.FontAtlas/Fixes)
    /// to the ones Liberation's hinting rounds badly. For comparing with the original's pixels.
    /// </summary>
    public bool OriginalGlyphs { get; init; }

    /// <summary>Smooth image scaling when <see cref="Scale"/> isn't a whole number (otherwise images stay crisp).</summary>
    public bool SmoothImages { get; init; } = true;

    public static RenderSettings Exact { get; } = new();

    /// <summary><see cref="Exact"/> with <see cref="OriginalGlyphs"/>: the original applet's pixels exactly.</summary>
    public static RenderSettings Original { get; } = new() { OriginalGlyphs = true };
}
