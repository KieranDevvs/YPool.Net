using System;
using SkiaSharp;

namespace YPool.Client.Toolkit;

/// <summary>
/// One frame of a canvas's painting, recorded rather than drawn (<see cref="CanvasSurface.Record"/>): what was painted
/// into the primary buffer, the area of the secondary buffer to refresh from it, and the overlay painted over that
/// area. Played back in order, frames build the same buffers <see cref="CanvasSurface.Paint"/> paints, wherever they
/// are (on the graphics card).
/// </summary>
public sealed class RecordedPaint : IDisposable
{
    internal RecordedPaint(int width, int height, bool fresh, SKPicture? primary, SKRect area, SKPicture? overlay, bool showPrimary)
    {
        Width = width;
        Height = height;
        Fresh = fresh;
        Primary = primary;
        Area = area;
        Overlay = overlay;
        ShowPrimary = showPrimary;
    }

    /// <summary>The buffers' size, in device pixels.</summary>
    public int Width { get; }

    public int Height { get; }

    /// <summary>The buffers start over: the primary is cleared to white, and everything is painted.</summary>
    public bool Fresh { get; }

    /// <summary>What was painted into the primary buffer (null: nothing, the window isn't painted while unfocused).</summary>
    public SKPicture? Primary { get; }

    /// <summary>The area of the secondary buffer refreshed from the primary, in device pixels (empty: none).</summary>
    public SKRect Area { get; }

    /// <summary>The overlay painted over <see cref="Area"/> after it's refreshed.</summary>
    public SKPicture? Overlay { get; }

    /// <summary>What's shown is the primary buffer (the window isn't painted while unfocused), not the secondary.</summary>
    public bool ShowPrimary { get; }

    public void Dispose()
    {
        Primary?.Dispose();
        Overlay?.Dispose();
    }
}
