using System;
using System.Collections.Generic;
using SkiaSharp;

namespace YPool.Client.Drawing;

/// <summary>
/// The applet's drawing surface on a Skia canvas. Coordinates are logical applet pixels. Every primitive covers the
/// pixels the original's non-antialiased loops covered (a <c>drawRect(x, y, w, h)</c> outline is w+1 by h+1, lines include
/// both end points, fills cover pixel centres), scaled by <see cref="RenderSettings.Scale"/> with every edge
/// snapped to device pixels, so 1× matches the applet and larger scales stay sharp.
/// </summary>
/// <remarks>
/// Each instance keeps its own translation and clip and applies them per call, so graphics created with
/// <see cref="Create(int, int, int, int)"/> can be used and disposed in any order, as in the original.
/// </remarks>
public sealed class Graphics : IDisposable
{
    private readonly SKCanvas _canvas;
    private readonly RenderSettings _settings;
    private readonly float _scale;

    /// <summary>The font new graphics start with (Java's default: Dialog, 12 point).</summary>
    public static readonly Font DefaultFont = new("Dialog", FontStyle.Plain, 12);

    // The paints are created by the root graphics and shared by every graphics created from it (each call sets
    // every property it depends on), so painting a component tree doesn't create two native paints per child.
    private readonly SKPaint _fill;
    private readonly SKPaint _stroke;
    private readonly bool _ownsPaints;
    private int _translateX;
    private int _translateY;          // logical translation (absolute)
    private PixelRectangle _clip;      // logical clip, absolute coordinates

    public Graphics(SKCanvas canvas, RenderSettings settings, int width, int height)
    {
        _canvas = canvas;
        _settings = settings;
        _scale = settings.Scale;
        _clip = new PixelRectangle(0, 0, width, height);
        Color = RgbColor.Black;
        Font = DefaultFont;
        _fill = new SKPaint { Style = SKPaintStyle.Fill, IsAntialias = false };
        _stroke = new SKPaint { Style = SKPaintStyle.Stroke };
        _ownsPaints = true;
    }

    private Graphics(Graphics parent)
    {
        _canvas = parent._canvas;
        _settings = parent._settings;
        _scale = parent._scale;
        _translateX = parent._translateX;
        _translateY = parent._translateY;
        _clip = parent._clip;
        Color = parent.Color;
        Font = parent.Font;
        _fill = parent._fill;
        _stroke = parent._stroke;
    }

    public RenderSettings Settings => _settings;

    public RgbColor Color { get; private set; }

    public Font Font { get; private set; }

    public void SetColor(RgbColor? color)
    {
        if (color is not null)
        {
            Color = color;
        }
    }

    public void SetFont(Font? font)
    {
        if (font is not null)
        {
            Font = font;
        }
    }

    public FontMetrics GetFontMetrics() => FontMetrics.For(Font);

    public FontMetrics GetFontMetrics(Font font) => FontMetrics.For(font);

    /// <summary><c>Graphics.create(x, y, w, h)</c>: translated to (x, y) and clipped to the w×h area.</summary>
    public Graphics Create(int x, int y, int width, int height)
    {
        var graphics = new Graphics(this);
        graphics._translateX += x;
        graphics._translateY += y;
        graphics._clip = _clip.Intersect(new PixelRectangle(graphics._translateX, graphics._translateY, width, height));

        return graphics;
    }

    public Graphics Create() => new(this);

    public void Translate(int x, int y)
    {
        _translateX += x;
        _translateY += y;
    }

    /// <summary><c>clipRect</c>: intersects the clip.</summary>
    public void ClipRectangle(int x, int y, int width, int height) =>
        _clip = _clip.Intersect(new PixelRectangle(_translateX + x, _translateY + y, width, height));

    /// <summary><c>getClipBounds()</c>, relative to the current translation.</summary>
    public PixelRectangle GetClipBounds() => new(_clip.X - _translateX, _clip.Y - _translateY, _clip.Width, _clip.Height);

    /// <summary>Releases the paints (only the root graphics owns them).</summary>
    public void Dispose()
    {
        if (_ownsPaints)
        {
            _fill.Dispose();
            _stroke.Dispose();
        }
    }

    // ---- device mapping ----

    private float ToDevice(int logical) => MathF.Round(logical * _scale);

    private SKRect DeviceRectangle(int x, int y, int width, int height)
    {
        var absoluteX = _translateX + x;
        var absoluteY = _translateY + y;

        return new SKRect(ToDevice(absoluteX), ToDevice(absoluteY), ToDevice(absoluteX + width), ToDevice(absoluteY + height));
    }

    private bool Begin()
    {
        if (_clip.IsEmpty)
        {
            return false;
        }

        _canvas.Save();
        _canvas.ClipRect(new SKRect(ToDevice(_clip.X), ToDevice(_clip.Y), ToDevice(_clip.X + _clip.Width), ToDevice(_clip.Y + _clip.Height)));

        return true;
    }

    private void End() => _canvas.Restore();

    private SKPaint Fill(bool antialias = false)
    {
        _fill.Color = Color.ToSkia();
        _fill.IsAntialias = antialias;
        _fill.Style = SKPaintStyle.Fill;

        return _fill;
    }

    /// <summary>The shared stroke paint, set up for one call.</summary>
    private SKPaint Stroke(float width, SKStrokeCap cap, bool antialias)
    {
        _stroke.Color = Color.ToSkia();
        _stroke.Style = SKPaintStyle.Stroke;
        _stroke.StrokeWidth = width;
        _stroke.StrokeCap = cap;
        _stroke.IsAntialias = antialias;

        return _stroke;
    }

    private bool Smooth => _scale != MathF.Floor(_scale);

    // ---- rectangles ----

    public void FillRectangle(int x, int y, int width, int height)
    {
        if (width <= 0 || height <= 0 || !Begin())
        {
            return;
        }

        _canvas.DrawRect(DeviceRectangle(x, y, width, height), Fill());
        End();
    }

    public void ClearRectangle(int x, int y, int width, int height) => FillRectangle(x, y, width, height);

    /// <summary>The outline of a (w+1)×(h+1) rectangle.</summary>
    public void DrawRectangle(int x, int y, int width, int height)
    {
        if (width < 0 || height < 0 || !Begin())
        {
            return;
        }

        var paint = Fill();

        if (width < 2 || height < 2)
        {
            _canvas.DrawRect(DeviceRectangle(x, y, width + 1, height + 1), paint);
        }
        else
        {
            _canvas.DrawRect(DeviceRectangle(x, y, width + 1, 1), paint);
            _canvas.DrawRect(DeviceRectangle(x, y + height, width + 1, 1), paint);
            _canvas.DrawRect(DeviceRectangle(x, y + 1, 1, height - 1), paint);
            _canvas.DrawRect(DeviceRectangle(x + width, y + 1, 1, height - 1), paint);
        }

        End();
    }

    /// <summary><c>Graphics.fill3DRect</c>.</summary>
    public void Fill3DRectangle(int x, int y, int width, int height, bool raised)
    {
        var color = Color;
        var brighter = color.Brighter();
        var darker = color.Darker();

        if (!raised)
        {
            SetColor(darker);
        }

        FillRectangle(x + 1, y + 1, width - 2, height - 2);
        SetColor(raised ? brighter : darker);
        FillRectangle(x, y, 1, height);
        FillRectangle(x + 1, y, width - 2, 1);
        SetColor(raised ? darker : brighter);
        FillRectangle(x + 1, y + height - 1, width - 1, 1);
        FillRectangle(x + width - 1, y, 1, height - 1);
        SetColor(color);
    }

    /// <summary><c>Graphics.draw3DRect</c>.</summary>
    public void Draw3DRectangle(int x, int y, int width, int height, bool raised)
    {
        var color = Color;
        var brighter = color.Brighter();
        var darker = color.Darker();
        SetColor(raised ? brighter : darker);
        DrawLine(x, y, x, y + height);
        DrawLine(x + 1, y, x + width - 1, y);
        SetColor(raised ? darker : brighter);
        DrawLine(x + 1, y + height, x + width, y + height);
        DrawLine(x + width, y, x + width, y + height - 1);
        SetColor(color);
    }

    public void FillRoundRectangle(int x, int y, int width, int height, int arcWidth, int arcHeight)
    {
        if (width <= 0 || height <= 0 || !Begin())
        {
            return;
        }

        var path = new SpanPath(this, curved: true);
        RoundRectanglePath(path, x, y, width, height, arcWidth, arcHeight);
        path.Fill(SKPathFillType.Winding);
        End();
    }

    public void DrawRoundRectangle(int x, int y, int width, int height, int arcWidth, int arcHeight)
    {
        if (width < 0 || height < 0 || !Begin())
        {
            return;
        }

        var paint = Stroke(_scale, SKStrokeCap.Butt, _scale != 1);
        var halfStroke = _scale / 2;
        var rectangle = DeviceRectangle(x, y, width, height);
        using var roundRectangle = new SKRoundRect(new SKRect(rectangle.Left + halfStroke, rectangle.Top + halfStroke, rectangle.Right + halfStroke, rectangle.Bottom + halfStroke), arcWidth * _scale / 2, arcHeight * _scale / 2);
        _canvas.DrawRoundRect(roundRectangle, paint);
        End();
    }

    // ---- lines ----

    public void DrawLine(int x1, int y1, int x2, int y2)
    {
        if (y1 == y2)
        {
            FillRectangle(Math.Min(x1, x2), y1, Math.Abs(x2 - x1) + 1, 1);
            return;
        }

        if (x1 == x2)
        {
            FillRectangle(x1, Math.Min(y1, y2), 1, Math.Abs(y2 - y1) + 1);
            return;
        }

        if (!Begin())
        {
            return;
        }

        if (_scale == 1)
        {
            // The original's line loop: step along the major axis; the minor offset is i·minor/major rounded half up
            // (ties move away from the start), in every octant. Both ends included.
            DrawRasterLine(Fill(), x1, y1, x2, y2);
        }
        else
        {
            // Scaled: a smooth stroke through the pixel centres, one logical pixel wide, ends squared off.
            var paint = Stroke(_scale, SKStrokeCap.Square, true);
            _canvas.DrawLine((_translateX + x1 + 0.5f) * _scale, (_translateY + y1 + 0.5f) * _scale, (_translateX + x2 + 0.5f) * _scale, (_translateY + y2 + 0.5f) * _scale, paint);
        }

        End();
    }

    /// <summary>The original's line loop at 1× (relative coordinates, both ends included).</summary>
    private void DrawRasterLine(SKPaint paint, int x1, int y1, int x2, int y2)
    {
        var deltaX = Math.Abs(x2 - x1);
        var deltaY = Math.Abs(y2 - y1);
        var stepX = x1 < x2 ? 1 : -1;
        var stepY = y1 < y2 ? 1 : -1;
        var major = Math.Max(deltaX, deltaY);
        var minor = Math.Min(deltaX, deltaY);

        if (major == 0)
        {
            _canvas.DrawRect(DeviceRectangle(x1, y1, 1, 1), paint);
            return;
        }

        // Consecutive pixels with the same minor offset form one run, drawn as one rectangle. At 1x device
        // rectangles are exact, so the union of the runs is exactly the pixels drawn one by one.
        var runStart = 0;
        var runOffset = 0;

        for (var i = 1; i <= major + 1; i++)
        {
            var minorOffset = i <= major ? (2 * i * minor + major) / (2 * major) : -1;

            if (i <= major && minorOffset == runOffset)
            {
                continue;
            }

            var runLength = i - runStart;
            var first = RunFirstIndex(runStart, runLength);

            if (deltaX >= deltaY)
            {
                _canvas.DrawRect(DeviceRectangle(x1 + first * stepX, y1 + runOffset * stepY, runLength, 1), paint);
            }
            else
            {
                _canvas.DrawRect(DeviceRectangle(x1 + runOffset * stepX, y1 + first * stepY, 1, runLength), paint);
            }

            runStart = i;
            runOffset = minorOffset;
        }

        // The run's lowest coordinate along the major axis (runs go backwards when stepping by -1).
        int RunFirstIndex(int start, int length) => (deltaX >= deltaY ? stepX : stepY) > 0 ? start : start + length - 1;
    }

    public void DrawPolyline(int[] xPoints, int[] yPoints, int pointCount)
    {
        for (var i = 1; i < pointCount; i++)
        {
            DrawLine(xPoints[i - 1], yPoints[i - 1], xPoints[i], yPoints[i]);
        }
    }

    public void DrawPolygon(Polygon polygon) => DrawPolygon(polygon.XPoints, polygon.YPoints, polygon.NPoints);

    public void DrawPolygon(int[] xPoints, int[] yPoints, int pointCount)
    {
        if (pointCount <= 0)
        {
            return;
        }

        DrawPolyline(xPoints, yPoints, pointCount);
        DrawLine(xPoints[pointCount - 1], yPoints[pointCount - 1], xPoints[0], yPoints[0]);
    }

    public void FillPolygon(Polygon polygon) => FillPolygon(polygon.XPoints, polygon.YPoints, polygon.NPoints);

    public void FillPolygon(int[] xPoints, int[] yPoints, int pointCount)
    {
        if (pointCount < 3 || !Begin())
        {
            return;
        }

        var path = new SpanPath(this);
        path.MoveTo(xPoints[0], yPoints[0]);

        for (var i = 1; i < pointCount; i++)
        {
            path.LineTo(xPoints[i], yPoints[i]);
        }

        path.Fill(SKPathFillType.EvenOdd);
        End();
    }

    /// <summary>
    /// A path filled the way the original's non-antialiased pipeline fills it: with the default
    /// stroke-normalisation hint every end point moves to <c>floor(c + 0.25) + 0.25</c> (control points move with
    /// their end points), and pixels whose centres are inside are set. Scaled up, the same path is drawn smoothly.
    /// </summary>
    private sealed class SpanPath(Graphics graphics, bool curved = false) : ISpanSink
    {
        // At 1x the path is filled from its spans; scaled, Skia fills it. Only the one used is built.
        private readonly SKPath? _path = graphics._scale == 1 ? null : new SKPath();
        private readonly SpanFiller? _spans = graphics._scale == 1 ? new SpanFiller() : null;
        private SKPaint? _spanPaint;
        private double _adjX;
        private double _adjY;

        private bool Exact => _spans is not null;

        private (double X, double Y, double Ax, double Ay) Adjust(double x, double y)
        {
            x += graphics._translateX;
            y += graphics._translateY;

            if (!Exact)
            {
                return (x, y, 0, 0);
            }

            if (curved)
            {
                return (x + 0.5, y + 0.5, 0.5, 0.5); // fits the original runtime's oval and round-rect fills (see SpanFiller)
            }

            var snappedX = Math.Floor(x + 0.25) + 0.25;
            var snappedY = Math.Floor(y + 0.25) + 0.25;

            return (snappedX, snappedY, snappedX - x, snappedY - y);
        }

        private float Scaled(double value) => (float)(value * graphics._scale);

        public void MoveTo(double x, double y)
        {
            var (adjustedX, adjustedY, shiftX, shiftY) = Adjust(x, y);
            _adjX = shiftX;
            _adjY = shiftY;
            _path?.MoveTo(Scaled(adjustedX), Scaled(adjustedY));
            _spans?.MoveTo(adjustedX, adjustedY);
        }

        public void LineTo(double x, double y)
        {
            var (adjustedX, adjustedY, shiftX, shiftY) = Adjust(x, y);
            _adjX = shiftX;
            _adjY = shiftY;
            _path?.LineTo(Scaled(adjustedX), Scaled(adjustedY));
            _spans?.LineTo(adjustedX, adjustedY);
        }

        public void CubicTo(double x1, double y1, double x2, double y2, double x3, double y3)
        {
            var (adjustedX, adjustedY, shiftX, shiftY) = Adjust(x3, y3);
            var c1x = x1 + graphics._translateX + _adjX;
            var c1y = y1 + graphics._translateY + _adjY;
            var c2x = x2 + graphics._translateX + shiftX;
            var c2y = y2 + graphics._translateY + shiftY;
            _adjX = shiftX;
            _adjY = shiftY;
            _path?.CubicTo(Scaled(c1x), Scaled(c1y), Scaled(c2x), Scaled(c2y), Scaled(adjustedX), Scaled(adjustedY));
            _spans?.CubicTo(c1x, c1y, c2x, c2y, adjustedX, adjustedY);
        }

        public void Close()
        {
            _path?.Close();
            _spans?.Close();
        }

        public void Fill(SKPathFillType rule)
        {
            if (_spans is not null)
            {
                _spanPaint = graphics.Fill();
                _spans.Fill(rule == SKPathFillType.EvenOdd, this);
            }
            else if (_path is not null)
            {
                _path.Close();
                _path.FillType = rule;
                graphics._canvas.DrawPath(_path, graphics.Fill(true));
                _path.Dispose();
            }
        }

        void ISpanSink.Span(int y, int x0, int x1) => graphics._canvas.DrawRect(new SKRect(x0, y, x1, y + 1), _spanPaint!);
    }

    // The original runtime's Bézier approximation of an ellipse.
    private const double ControlValue = 0.5522847498307933;
    private const double Pcv = 0.5 + ControlValue * 0.5;
    private const double Ncv = 0.5 - ControlValue * 0.5;

    private static readonly double[][] EllipseControlPoints =
    [
        [1.0, Pcv, Pcv, 1.0, 0.5, 1.0],
        [Ncv, 1.0, 0.0, Pcv, 0.0, 0.5],
        [0.0, Ncv, Ncv, 0.0, 0.5, 0.0],
        [Pcv, 0.0, 1.0, Ncv, 1.0, 0.5],
    ];

    private void EllipsePath(SpanPath path, double x, double y, double width, double height)
    {
        path.MoveTo(x + width, y + height / 2);

        foreach (var segment in EllipseControlPoints)
        {
            path.CubicTo(x + segment[0] * width, y + segment[1] * height, x + segment[2] * width, y + segment[3] * height, x + segment[4] * width, y + segment[5] * height);
        }

        path.Close();
    }

    // The original runtime's round-rectangle path.
    private static readonly double RrA = 1.0 - Math.Cos(Math.PI / 4.0);
    private static readonly double RrB = Math.Tan(Math.PI / 4.0);
    private static readonly double RrC = Math.Sqrt(1.0 + RrB * RrB) - 1 + RrA;
    private static readonly double RrCv = 4.0 / 3.0 * RrA * RrB / RrC;
    private static readonly double RrAcv = (1.0 - RrCv) / 2.0;

    // (x fraction of width, of arc width, y fraction of height, of arc height) per point: 4 values a line,
    // 12 a cubic.
    private static readonly double[][] RoundRectangleSegments =
    [
        [0.0, 0.0, 0.0, 0.5],
        [0.0, 0.0, 1.0, -0.5],
        [0.0, 0.0, 1.0, -RrAcv, 0.0, RrAcv, 1.0, 0.0, 0.0, 0.5, 1.0, 0.0],
        [1.0, -0.5, 1.0, 0.0],
        [1.0, -RrAcv, 1.0, 0.0, 1.0, 0.0, 1.0, -RrAcv, 1.0, 0.0, 1.0, -0.5],
        [1.0, 0.0, 0.0, 0.5],
        [1.0, 0.0, 0.0, RrAcv, 1.0, -RrAcv, 0.0, 0.0, 1.0, -0.5, 0.0, 0.0],
        [0.0, 0.5, 0.0, 0.0],
        [0.0, RrAcv, 0.0, 0.0, 0.0, 0.0, 0.0, RrAcv, 0.0, 0.0, 0.0, 0.5],
    ];

    private void RoundRectanglePath(SpanPath path, double x, double y, double width, double height, double arcWidth, double arcHeight)
    {
        arcWidth = Math.Min(width, Math.Abs(arcWidth));
        arcHeight = Math.Min(height, Math.Abs(arcHeight));
        var segments = RoundRectangleSegments;
        double PointX(double[] points, int index) => x + points[index] * width + points[index + 1] * arcWidth;
        double PointY(double[] points, int index) => y + points[index + 2] * height + points[index + 3] * arcHeight;
        path.MoveTo(PointX(segments[0], 0), PointY(segments[0], 0));

        for (var k = 1; k < segments.Length; k++)
        {
            var segment = segments[k];

            if (segment.Length == 4)
            {
                path.LineTo(PointX(segment, 0), PointY(segment, 0));
            }
            else
            {
                path.CubicTo(PointX(segment, 0), PointY(segment, 0), PointX(segment, 4), PointY(segment, 4), PointX(segment, 8), PointY(segment, 8));
            }
        }

        path.Close();
    }

    // ---- ovals and arcs ----

    public void FillOval(int x, int y, int width, int height)
    {
        if (width <= 0 || height <= 0 || !Begin())
        {
            return;
        }

        var path = new SpanPath(this, curved: true);
        EllipsePath(path, x, y, width, height);
        path.Fill(SKPathFillType.Winding);
        End();
    }

    public void DrawOval(int x, int y, int width, int height)
    {
        if (width < 0 || height < 0 || !Begin())
        {
            return;
        }

        if (_scale == 1)
        {
            // The original draws an oval outline as an ellipse path through the native outline renderer
            // (ProcessPath in draw mode), whose segments are drawLine loops. As in the original the translation is added to
            // the float coordinates inside the renderer, and the clip and the output are absolute.
            var paint = Fill();
            var (coordinates, types) = PathRenderer.EllipsePath(x, y, width, height);
            PathRenderer.DrawPath(coordinates, types, types.Length, _translateX, _translateY,
                _clip.X, _clip.Y, _clip.X + _clip.Width, _clip.Y + _clip.Height,
                (x0, y0, x1, y1) => DrawRasterLine(paint, x0 - _translateX, y0 - _translateY, x1 - _translateX, y1 - _translateY),
                (pixelX, pixelY) => _canvas.DrawRect(DeviceRectangle(pixelX - _translateX, pixelY - _translateY, 1, 1), paint));
        }
        else
        {
            // Scaled: a smooth stroke through the pixel centres, one logical pixel wide.
            var paint = Stroke(_scale, SKStrokeCap.Butt, true);
            var halfStroke = _scale / 2;
            var rectangle = DeviceRectangle(x, y, width, height);
            _canvas.DrawOval(new SKRect(rectangle.Left + halfStroke, rectangle.Top + halfStroke, rectangle.Right + halfStroke, rectangle.Bottom + halfStroke), paint);
        }

        End();
    }

    public void FillArc(int x, int y, int width, int height, int startAngle, int arcAngle)
    {
        if (width <= 0 || height <= 0 || !Begin())
        {
            return;
        }

        _canvas.DrawArc(DeviceRectangle(x, y, width, height), -startAngle, -arcAngle, true, Fill(_scale != 1));
        End();
    }

    public void DrawArc(int x, int y, int width, int height, int startAngle, int arcAngle)
    {
        if (width < 0 || height < 0 || !Begin())
        {
            return;
        }

        var paint = Stroke(_scale == 1 ? 0 : _scale, SKStrokeCap.Butt, _scale != 1);
        var halfStroke = _scale / 2;
        var rectangle = DeviceRectangle(x, y, width, height);
        _canvas.DrawArc(new SKRect(rectangle.Left + halfStroke, rectangle.Top + halfStroke, rectangle.Right + halfStroke, rectangle.Bottom + halfStroke), -startAngle, -arcAngle, false, paint);
        End();
    }

    // ---- text ----

    /// <summary>Draws <paramref name="text"/> with its baseline at y, glyphs at the original's integer advances.</summary>
    public void DrawString(string? text, int x, int y) => DrawString(text.AsSpan(), x, y);

    /// <summary>As <see cref="DrawString(string, int, int)"/>, for part of a string or array.</summary>
    public void DrawString(ReadOnlySpan<char> text, int x, int y)
    {
        if (text.IsEmpty || !Begin())
        {
            return;
        }

        var metrics = FontMetrics.For(Font);
        var primary = Font.Typeface;
        var edging = _settings.TextAntialias ? SKFontEdging.Antialias : SKFontEdging.Alias;
        var font = SkiaFont(primary, Font.Size * _scale, edging);
        var paint = Fill(_settings.TextAntialias);
        var baseline = ToDevice(_translateY + y);
        var pen = _translateX + x;
        var index = 0;

        // At the original's size and without antialiasing, the atlas's glyphs (FreeType's, as the original drew them)
        // rather than the platform's rendering of the font.
        var glyphs = _scale == 1 && !_settings.TextAntialias && Font.Atlas is { HasGlyphs: true } atlas ? atlas : null;

        while (index < text.Length)
        {
            // Runs of characters the bundled font has; others fall back to a system font, one at a time.
            var start = index;

            if (primary.GetGlyph(text[index]) != 0 || text[index] < 32)
            {
                while (index < text.Length && (primary.GetGlyph(text[index]) != 0 || text[index] < 32))
                {
                    index++;
                }

                pen = glyphs is not null
                    ? DrawAtlasRun(text, start, index, pen, baseline, glyphs, metrics, paint)
                    : DrawRun(text, start, index, pen, baseline, primary, font, metrics, paint);
            }
            else
            {
                var fallback = Fonts.Fallback(primary, text[index]);

                if (fallback is null)
                {
                    pen = glyphs is not null
                        ? DrawAtlasRun(text, start, index + 1, pen, baseline, glyphs, metrics, paint)
                        : DrawRun(text, start, index + 1, pen, baseline, primary, font, metrics, paint);
                }
                else
                {
                    var fallbackFont = SkiaFont(fallback, Font.Size * _scale, edging);
                    pen = DrawRun(text, start, index + 1, pen, baseline, fallback, fallbackFont, metrics, paint);
                }

                index++;
            }
        }

        End();
    }

    // Per thread (tests render in parallel); the UI only ever uses one. Fonts are keyed by everything they're
    // created with, and are never changed afterwards.
    [ThreadStatic]
    private static Dictionary<(SKTypeface Typeface, float Size, SKFontEdging Edging), SKFont>? _fonts;

    [ThreadStatic]
    private static SKTextBlobBuilder? _blobBuilder;

    private static SKFont SkiaFont(SKTypeface typeface, float size, SKFontEdging edging)
    {
        var fonts = _fonts ??= [];

        if (!fonts.TryGetValue((typeface, size, edging), out var font))
        {
            font = FontMetrics.CreateSkiaFont(typeface, size);
            font.Edging = edging;
            fonts[(typeface, size, edging)] = font;
        }

        return font;
    }

    private int DrawRun(ReadOnlySpan<char> text, int start, int end, int pen, float baseline, SKTypeface typeface, SKFont font, FontMetrics metrics, SKPaint paint)
    {
        var count = end - start;
        // Building a blob resets the builder, so one is reused.
        var builder = _blobBuilder ??= new SKTextBlobBuilder();
        var run = builder.AllocatePositionedRun(font, count);
        var glyphs = run.Glyphs;
        var positions = run.Positions;

        for (var k = 0; k < count; k++)
        {
            var character = text[start + k];
            glyphs[k] = character < 32 ? typeface.GetGlyph(' ') : typeface.GetGlyph(character);
            positions[k] = new SKPoint(ToDevice(pen), baseline);
            pen += metrics.CharWidth(character);
        }

        using var blob = builder.Build();

        if (blob is not null)
        {
            _canvas.DrawText(blob, 0, 0, paint);
        }

        return pen;
    }

    /// <summary>Draws a run of the bundled font's characters with the atlas's glyphs (at scale 1: device = logical pixels), hand-fixed unless the settings want the original glyphs.</summary>
    private int DrawAtlasRun(ReadOnlySpan<char> text, int start, int end, int pen, float baseline, GlyphAtlas.FaceSize glyphs, FontMetrics metrics, SKPaint paint)
    {
        for (var k = start; k < end; k++)
        {
            var character = text[k] < 32 ? ' ' : text[k];
            var glyph = glyphs.GlyphOf(character, _settings.OriginalGlyphs) ?? glyphs.Missing;

            if (glyph is not null && glyph.Rows > 0)
            {
                _canvas.Save();
                _canvas.Translate(pen, baseline);
                _canvas.DrawPath(glyph.Path, paint);
                _canvas.Restore();
            }

            pen += metrics.CharWidth(text[k]);
        }

        return pen;
    }

    public void DrawCharacters(char[] data, int offset, int length, int x, int y) =>
        DrawString(data.AsSpan(offset, length), x, y);

    // ---- images ----

    public bool DrawImage(PixelImage? image, int x, int y) =>
        image is not null && DrawImage(image, x, y, image.Width, image.Height);

    public bool DrawImage(PixelImage? image, int x, int y, int width, int height)
    {
        if (image is null || width <= 0 || height <= 0 || !Begin())
        {
            return true;
        }

        // The original scaled images by pixel replication; whole-number scales keep that, others may smooth.
        var sampling = Smooth && _settings.SmoothImages
            // No mipmaps: images are only ever scaled up, and Skia rebuilds the mip chain on every draw (25× slower).
            ? new SKSamplingOptions(SKFilterMode.Linear)
            : new SKSamplingOptions(SKFilterMode.Nearest);
        // No paint: the default (opaque, no effects), as a new SKPaint was.
        _canvas.DrawImage(image.ToSkia(), DeviceRectangle(x, y, width, height), sampling);
        End();

        return true;
    }
}
