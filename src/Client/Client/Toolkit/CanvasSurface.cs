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
/// The snapshot shown is still held while the next frame paints, and painting into the buffer it was taken from makes
/// Skia copy the whole buffer first: every frame, megabytes at a phone's resolution. In a browser
/// (<see cref="TwoBuffers"/>) what's shown is instead one of two copies of the secondary buffer, used in turn: each
/// catches up on what the secondary buffer changed since it was last shown, so it's always the same as the secondary
/// buffer, whose own snapshot is never kept.
/// </remarks>
public sealed class CanvasSurface : ICanvasHost, IDisposable
{
    private SKSurface? _primary;
    private SKSurface? _secondary;

    /// <summary>The copies of the secondary buffer shown in turn (with <see cref="TwoBuffers"/>).</summary>
    private readonly SKSurface?[] _shown = new SKSurface?[2];

    /// <summary>The logical area each copy is behind the secondary buffer by.</summary>
    private readonly SKRectI[] _behind = new SKRectI[2];
    private int _next;

    /// <summary>
    /// New surfaces show copies of their secondary buffer, two used in turn, instead of the buffer itself (set by the
    /// platform: the browser, where copying the whole buffer every frame is what costs most). What's shown is the same.
    /// </summary>
    public static bool TwoBuffers { get; set; }

    /// <summary>This surface shows copies of its secondary buffer (see <see cref="TwoBuffers"/>).</summary>
    internal bool AlternateBuffers { get; set; } = TwoBuffers;
    private RenderSettings _settings;
    private SKRectI _pending;      // logical area requested since the last paint
    private bool _hasPending;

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
        _shown[0]?.Dispose();
        _shown[1]?.Dispose();
        _primary = _secondary = _shown[0] = _shown[1] = null;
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

            if (AlternateBuffers)
            {
                for (var index = 0; index < _shown.Length; index++)
                {
                    _shown[index] = SKSurface.Create(info) ?? throw new InvalidOperationException("cannot create surface");
                    _behind[index] = new SKRectI(0, 0, Width, Height);
                }
            }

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

            image = _shown[0] is null ? _secondary!.Snapshot() : ShowCopy(area);
        }
        else
        {
            image = _primary.Snapshot();
        }

        Container.RecordPaintTime((int)System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);

        return image;
    }

    /// <summary>
    /// The next copy of the secondary buffer, caught up on what changed in it since that copy was shown (while the
    /// other was, as well as this frame), and its snapshot.
    /// </summary>
    private SKImage ShowCopy(SKRectI changed)
    {
        var target = _next;
        var other = 1 - target;
        _next = other;
        var copy = Union(changed, _behind[target]);
        _behind[target] = SKRectI.Empty;
        _behind[other] = Union(_behind[other], changed);
        var shown = _shown[target]!;

        if (!copy.IsEmpty)
        {
            var scale = _settings.Scale;
            var canvas = shown.Canvas;
            canvas.Save();
            canvas.ClipRect(new SKRect(MathF.Round(copy.Left * scale), MathF.Round(copy.Top * scale), MathF.Round(copy.Right * scale), MathF.Round(copy.Bottom * scale)));

            // Released at once: the secondary buffer is painted next frame without being copied first.
            using (var snapshot = _secondary!.Snapshot())
            {
                canvas.DrawImage(snapshot, 0, 0);
            }

            canvas.Restore();
        }

        return shown.Snapshot();
    }

    /// <summary>The secondary buffer as it is (for tests: what <see cref="ShowCopy"/> must match).</summary>
    internal SKImage SecondarySnapshot() => _secondary!.Snapshot();

    private static SKRectI Union(SKRectI first, SKRectI second)
    {
        if (first.IsEmpty)
        {
            return second;
        }

        if (second.IsEmpty)
        {
            return first;
        }

        first.Union(second);

        return first;
    }

    public void Dispose() => DropBuffers();
}
