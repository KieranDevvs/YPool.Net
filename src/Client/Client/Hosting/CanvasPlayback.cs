using System;
using System.Collections.Concurrent;
using SkiaSharp;
using YPool.Client.Toolkit;

namespace YPool.Client.Hosting;

/// <summary>
/// A canvas's buffers where they're shown: on the graphics card when Avalonia renders with one (in memory when it
/// doesn't). The UI thread records each frame's painting (<see cref="CanvasSurface.Record"/>) and queues it; the render
/// thread plays the frames into the buffers in order, as <see cref="CanvasSurface.Paint"/> paints its own (the primary,
/// then the secondary refreshed from it with the overlay over it), and draws the secondary on the screen. Nothing is
/// rasterised on the processor or copied to the graphics card per frame but what changed.
/// </summary>
/// <remarks>
/// Every frame queued is played, even when Avalonia renders less often than the UI thread records (each frame only
/// paints what changed), and a frame rendered again finds nothing new to play. The buffers belong to the render thread's
/// graphics context: they're released on it, by the next playback of any canvas after this one is let go.
/// </remarks>
public sealed class CanvasPlayback
{
    /// <summary>More frames than this waiting means the render thread isn't drawing (a hidden window): start over instead.</summary>
    private const int MaximumQueued = 120;

    /// <summary>Canvases let go of, whose buffers the render thread releases.</summary>
    private static readonly ConcurrentQueue<CanvasPlayback> Released = new();

    private readonly ConcurrentQueue<RecordedPaint> _frames = new();
    private readonly CanvasSurface _surface;
    private readonly Action _restarted;

    // The render thread's.
    private GRContext? _context;
    private bool _hasContext;
    private SKSurface? _primary;
    private SKSurface? _secondary;
    private int _width;
    private int _height;
    private bool _showPrimary;

    /// <param name="surface">The canvas recording the frames.</param>
    /// <param name="restarted">Called (on the render thread) when the buffers were lost: a frame painting everything is needed.</param>
    public CanvasPlayback(CanvasSurface surface, Action restarted)
    {
        _surface = surface;
        _restarted = restarted;
    }

    /// <summary>The buffers are on the graphics card (as far as the last playback knew; true until then).</summary>
    public bool OnGraphicsCard { get; private set; } = true;

    /// <summary>Queues a frame to play (the UI thread). Takes ownership of it.</summary>
    public void Enqueue(RecordedPaint frame)
    {
        if (_frames.Count >= MaximumQueued)
        {
            // Nobody is drawing these: drop them, and start over with this frame's successor.
            Drop();
            frame.Dispose();
            _surface.RestartRecording();

            return;
        }

        _frames.Enqueue(frame);
    }

    /// <summary>The canvas is gone (the UI thread): its frames are dropped and its buffers released by the render thread.</summary>
    public void Release()
    {
        Drop();
        _surface.RestartRecording();
        Released.Enqueue(this);
    }

    /// <summary>
    /// Plays the waiting frames and draws the result to <paramref name="destination"/> on <paramref name="target"/> (the
    /// render thread). <paramref name="context"/> is the graphics card's, or null when Avalonia renders in memory.
    /// </summary>
    public void Draw(SKCanvas target, GRContext? context, SKRect destination, SKSamplingOptions sampling)
    {
        while (Released.TryDequeue(out var released))
        {
            released.DropBuffers();
        }

        if (!_hasContext || !ReferenceEquals(context, _context))
        {
            var hadBuffers = _primary is not null;
            DropBuffers();
            _context = context;
            _hasContext = true;
            OnGraphicsCard = context is not null;

            if (hadBuffers)
            {
                Restart();
            }
        }

        while (_frames.TryDequeue(out var frame))
        {
            using (frame)
            {
                Play(frame);
            }
        }

        var shown = _showPrimary ? _primary : _secondary;

        if (shown is null)
        {
            return;
        }

        using var image = shown.Snapshot();
        target.DrawImage(image, destination, sampling);
    }

    private void Play(RecordedPaint frame)
    {
        if (_primary is null || _width != frame.Width || _height != frame.Height)
        {
            // New buffers start from a frame painting everything; until one comes, there's nothing to play onto.
            if (!frame.Fresh)
            {
                Restart();

                return;
            }

            DropBuffers();
            _primary = CreateSurface(frame.Width, frame.Height);
            _secondary = CreateSurface(frame.Width, frame.Height);

            if (_primary is null || _secondary is null)
            {
                DropBuffers();

                return;
            }

            (_width, _height) = (frame.Width, frame.Height);
        }

        if (frame.Fresh)
        {
            _primary.Canvas.Clear(SKColors.White);
        }

        if (frame.Primary is { } primary)
        {
            _primary.Canvas.DrawPicture(primary);
        }

        _showPrimary = frame.ShowPrimary;

        if (frame.ShowPrimary || frame.Area.IsEmpty)
        {
            return;
        }

        var canvas = _secondary!.Canvas;
        canvas.Save();
        canvas.ClipRect(frame.Area);

        using (var snapshot = _primary.Snapshot())
        {
            canvas.DrawImage(snapshot, 0, 0);
        }

        canvas.Restore();

        if (frame.Overlay is { } overlay)
        {
            canvas.DrawPicture(overlay);
        }
    }

    /// <summary>
    /// A buffer on the graphics card (a texture to render into; RGBA, which every graphics API can render into), or in
    /// memory without one. The pixels are the same either way.
    /// </summary>
    private SKSurface? CreateSurface(int width, int height)
    {
        if (_context is { } context
            && SKSurface.Create(context, false, new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul)) is { } texture)
        {
            return texture;
        }

        OnGraphicsCard = false;

        return SKSurface.Create(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
    }

    private void Restart()
    {
        _surface.RestartRecording();
        _restarted();
    }

    private void Drop()
    {
        while (_frames.TryDequeue(out var frame))
        {
            frame.Dispose();
        }
    }

    private void DropBuffers()
    {
        _primary?.Dispose();
        _secondary?.Dispose();
        _primary = _secondary = null;
    }
}
