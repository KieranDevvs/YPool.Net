using System;
using SkiaSharp;
using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary>
/// The canvas painting, platform-neutral: a persistent primary buffer the container paints into
/// incrementally (only dirty components), and a secondary buffer that is refreshed from it in the repaint area and
/// gets the overlay pass, then shown. Both are at device resolution (logical size × scale), so the incremental
/// algorithm is unchanged at any scale.
/// </summary>
/// <remarks>
/// <see cref="Record"/> is the same painting recorded instead of drawn, for buffers kept elsewhere (on the graphics
/// card): a surface is either painted or recorded, not both.
/// </remarks>
public sealed class CanvasSurface : ICanvasHost, IDisposable
{
    private SKSurface? _primary;
    private SKSurface? _secondary;
    private RenderSettings _settings;
    private SKRectI _pending;      // logical area requested since the last paint
    private bool _hasPending;

    /// <summary>Recording: the device size the last frame was recorded at (null: none yet, or start over).</summary>
    private (int Width, int Height)? _recordedSize;

    /// <summary>Recording: the buffers the frames are played into were lost; the next frame starts over.</summary>
    private volatile bool _restartRecording;

    public CanvasSurface(YahooContainer container, RenderSettings? settings = null)
    {
        Container = container;
        _settings = settings ?? DefaultSettings;
        container.Host = this;
    }

    /// <summary>The settings of surfaces made without any (the frames' own): the tests draw the original's glyphs.</summary>
    internal static RenderSettings DefaultSettings { get; set; } = RenderSettings.Exact;

    public YahooContainer Container { get; }

    public int Width { get; private set; }

    public int Height { get; private set; }

    public RenderSettings Settings => _settings;

    /// <summary>The container asked for a repaint (the platform should call <see cref="Paint"/> soon).</summary>
    public event Action? RepaintRequested;

    public event Action? FocusRequested;

    /// <summary>The container's preferred size may have changed.</summary>
    public event Action? LayoutInvalidated;

    public bool NeedsPaint => _hasPending || _primary is null;

    /// <summary>A new logical size; the buffers are recreated on the next paint.</summary>
    public void SetSize(int width, int height)
    {
        if (width == Width && height == Height && _primary is not null)
        {
            return;
        }

        Width = width;
        Height = height;
        DropBuffers();
        Container.Resize(width, height);
        RepaintRequested?.Invoke();
    }

    public void SetSettings(RenderSettings settings)
    {
        if (settings == _settings)
        {
            return;
        }

        _settings = settings;
        DropBuffers();
        RepaintRequested?.Invoke();
    }

    private void DropBuffers()
    {
        _primary?.Dispose();
        _secondary?.Dispose();
        _primary = _secondary = null;
        _recordedSize = null;
    }

    public void Repaint(int x, int y, int width, int height)
    {
        var rectangle = new SKRectI(x, y, x + width, y + height);

        if (_hasPending)
        {
            _pending.Union(rectangle);
        }
        else
        {
            _pending = rectangle;
        }

        _hasPending = true;
        RepaintRequested?.Invoke();
    }

    public void RequestFocus() => FocusRequested?.Invoke();

    public void InvalidateLayout() => LayoutInvalidated?.Invoke();

    /// <summary>Paints what changed; returns a snapshot to show, which the caller owns (and may use on another thread).</summary>
    public SKImage? Paint()
    {
        if (Width <= 0 || Height <= 0)
        {
            return null;
        }

        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        var scale = _settings.Scale;
        var deviceWidth = (int)MathF.Round(Width * scale);
        var deviceHeight = (int)MathF.Round(Height * scale);

        if (_primary is null)
        {
            var info = new SKImageInfo(deviceWidth, deviceHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
            _primary = SKSurface.Create(info) ?? throw new InvalidOperationException("cannot create surface");
            _secondary = SKSurface.Create(info) ?? throw new InvalidOperationException("cannot create surface");
            _primary.Canvas.Clear(SKColors.White);
            Container.MarkDirty();
            _pending = new SKRectI(0, 0, Width, Height);
            _hasPending = true;
        }

        SKImage image;

        if (Container.HasFocus || !Container.PaintOnlyWhenFocused)
        {
            var primary = new Graphics(_primary.Canvas, _settings, Width, Height);
            Container.PaintAll(new YahooGraphics { Graphics = primary });
            primary.Dispose();
            var area = _hasPending ? _pending : new SKRectI(0, 0, 1, 1);
            area.Intersect(new SKRectI(0, 0, Width, Height));
            _hasPending = false;

            if (!area.IsEmpty)
            {
                var device = new SKRect(MathF.Round(area.Left * scale), MathF.Round(area.Top * scale), MathF.Round(area.Right * scale), MathF.Round(area.Bottom * scale));
                var canvas = _secondary!.Canvas;
                canvas.Save();
                canvas.ClipRect(device);

                using (var snapshot = _primary.Snapshot())
                {
                    canvas.DrawImage(snapshot, 0, 0);
                }

                canvas.Restore();
                var overlay = new Graphics(canvas, _settings, Width, Height);
                var overlayGraphics = new YahooGraphics { Graphics = overlay.Create(area.Left, area.Top, area.Width, area.Height) };
                Container.PaintOverlayArea(overlayGraphics, area.Left, area.Top, area.Right - 1, area.Bottom - 1);
                overlay.Dispose();
            }

            image = _secondary!.Snapshot();
        }
        else
        {
            image = _primary.Snapshot();
        }

        Container.RecordPaintTime((int)System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);

        return image;
    }

    /// <summary>
    /// The painting of <see cref="Paint"/>, recorded: the primary buffer's (only what's dirty, as always), and the
    /// overlay over the area to refresh. The first frame, and the first after a new size or settings, or after
    /// <see cref="RestartRecording"/>, paints everything onto a cleared buffer. The caller owns the frame.
    /// </summary>
    public RecordedPaint? Record()
    {
        if (Width <= 0 || Height <= 0)
        {
            return null;
        }

        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        var scale = _settings.Scale;
        var deviceWidth = (int)MathF.Round(Width * scale);
        var deviceHeight = (int)MathF.Round(Height * scale);
        var fresh = _restartRecording || _recordedSize != (deviceWidth, deviceHeight);

        if (fresh)
        {
            _restartRecording = false;
            _recordedSize = (deviceWidth, deviceHeight);
            Container.MarkDirty();
            _pending = new SKRectI(0, 0, Width, Height);
            _hasPending = true;
        }

        var bounds = new SKRect(0, 0, deviceWidth, deviceHeight);
        using var recorder = new SKPictureRecorder();
        RecordedPaint frame;

        if (Container.HasFocus || !Container.PaintOnlyWhenFocused)
        {
            var primary = new Graphics(recorder.BeginRecording(bounds), _settings, Width, Height);
            Container.PaintAll(new YahooGraphics { Graphics = primary });
            primary.Dispose();
            var primaryPicture = recorder.EndRecording();
            var area = _hasPending ? _pending : new SKRectI(0, 0, 1, 1);
            area.Intersect(new SKRectI(0, 0, Width, Height));
            _hasPending = false;
            SKPicture? overlayPicture = null;
            var device = SKRect.Empty;

            if (!area.IsEmpty)
            {
                device = new SKRect(MathF.Round(area.Left * scale), MathF.Round(area.Top * scale), MathF.Round(area.Right * scale), MathF.Round(area.Bottom * scale));
                var overlay = new Graphics(recorder.BeginRecording(bounds), _settings, Width, Height);
                var overlayGraphics = new YahooGraphics { Graphics = overlay.Create(area.Left, area.Top, area.Width, area.Height) };
                Container.PaintOverlayArea(overlayGraphics, area.Left, area.Top, area.Right - 1, area.Bottom - 1);
                overlay.Dispose();
                overlayPicture = recorder.EndRecording();
            }

            frame = new RecordedPaint(deviceWidth, deviceHeight, fresh, primaryPicture, device, overlayPicture, showPrimary: false);
        }
        else
        {
            frame = new RecordedPaint(deviceWidth, deviceHeight, fresh, null, SKRect.Empty, null, showPrimary: true);
        }

        Container.RecordPaintTime((int)System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);

        return frame;
    }

    /// <summary>
    /// The frames' buffers were lost (a new graphics card context): the next frame paints everything. Any thread (the
    /// caller asks for that frame).
    /// </summary>
    public void RestartRecording() => _restartRecording = true;

    public void Dispose() => DropBuffers();
}
