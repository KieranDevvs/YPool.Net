using System;
using SkiaSharp;

namespace YPool.Client.Awt;

/// <summary>
/// <c>java.awt.Graphics</c> on a Skia canvas. Coordinates are logical applet pixels. Every primitive covers the
/// pixels AWT's non-antialiased loops covered (a <c>drawRect(x, y, w, h)</c> outline is w+1 by h+1, lines include
/// both end points, fills cover pixel centres), scaled by <see cref="RenderSettings.Scale"/> with every edge
/// snapped to device pixels, so 1× matches the applet and larger scales stay sharp.
/// </summary>
/// <remarks>
/// Each instance keeps its own translation and clip and applies them per call, so graphics created with
/// <see cref="Create(int, int, int, int)"/> can be used and disposed in any order, as in Java.
/// </remarks>
public sealed class JGraphics : IDisposable
{
    private readonly SKCanvas _canvas;
    private readonly RenderSettings _settings;
    private readonly float _scale;
    private readonly SKPaint _fill = new() { Style = SKPaintStyle.Fill, IsAntialias = false };
    private int _translateX, _translateY;          // logical translation (absolute)
    private JRectangle _clip;      // logical clip, absolute coordinates

    public JGraphics(SKCanvas canvas, RenderSettings settings, int width, int height)
    {
        _canvas = canvas;
        _settings = settings;
        _scale = settings.Scale;
        _clip = new JRectangle(0, 0, width, height);
        Color = JColor.Black;
        Font = new JFont("Dialog", JFont.Plain, 12);
    }

    private JGraphics(JGraphics parent)
    {
        _canvas = parent._canvas;
        _settings = parent._settings;
        _scale = parent._scale;
        _translateX = parent._translateX;
        _translateY = parent._translateY;
        _clip = parent._clip;
        Color = parent.Color;
        Font = parent.Font;
    }

    public RenderSettings Settings => _settings;

    public JColor Color { get; private set; }

    public JFont Font { get; private set; }

    public void SetColor(JColor? color)
    {
        if (color is not null)
        {
            Color = color;
        }
    }

    public void SetFont(JFont? font)
    {
        if (font is not null)
        {
            Font = font;
        }
    }

    public JFontMetrics GetFontMetrics() => JFontMetrics.For(Font);

    public JFontMetrics GetFontMetrics(JFont font) => JFontMetrics.For(font);

    /// <summary><c>Graphics.create(x, y, w, h)</c>: translated to (x, y) and clipped to the w×h area.</summary>
    public JGraphics Create(int x, int y, int width, int height)
    {
        var graphics = new JGraphics(this);
        graphics._translateX += x;
        graphics._translateY += y;
        graphics._clip = _clip.Intersect(new JRectangle(graphics._translateX, graphics._translateY, width, height));

        return graphics;
    }

    public JGraphics Create() => new(this);

    public void Translate(int x, int y)
    {
        _translateX += x;
        _translateY += y;
    }

    /// <summary><c>clipRect</c>: intersects the clip.</summary>
    public void ClipRectangle(int x, int y, int width, int height) =>
        _clip = _clip.Intersect(new JRectangle(_translateX + x, _translateY + y, width, height));

    /// <summary><c>getClipBounds()</c>, relative to the current translation.</summary>
    public JRectangle GetClipBounds() => new(_clip.X - _translateX, _clip.Y - _translateY, _clip.Width, _clip.Height);

    public void Dispose() => _fill.Dispose();

    // ---- device mapping ----

    private float ToDevice(int logical) => MathF.Round(logical * _scale);

    private SKRect DeviceRectangle(int x, int y, int width, int height)
    {
        int absoluteX = _translateX + x, absoluteY = _translateY + y;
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
        JColor color = Color, brighter = color.Brighter(), darker = color.Darker();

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
        JColor color = Color, brighter = color.Brighter(), darker = color.Darker();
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

        var path = new JavaPath(this, curved: true);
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

        using var paint = new SKPaint { Color = Color.ToSkia(), Style = SKPaintStyle.Stroke, StrokeWidth = _scale, IsAntialias = _scale != 1 };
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
            // AWT's line loop: step along the major axis; the minor offset is i·minor/major rounded half up
            // (ties move away from the start), in every octant. Both ends included.
            JavaLine(Fill(), x1, y1, x2, y2);
        }
        else
        {
            // Scaled: a smooth stroke through the pixel centres, one logical pixel wide, ends squared off.
            using var paint = new SKPaint { Color = Color.ToSkia(), Style = SKPaintStyle.Stroke, StrokeWidth = _scale, StrokeCap = SKStrokeCap.Square, IsAntialias = true };
            _canvas.DrawLine((_translateX + x1 + 0.5f) * _scale, (_translateY + y1 + 0.5f) * _scale, (_translateX + x2 + 0.5f) * _scale, (_translateY + y2 + 0.5f) * _scale, paint);
        }

        End();
    }

    /// <summary>AWT's line loop at 1× (relative coordinates, both ends included).</summary>
    private void JavaLine(SKPaint paint, int x1, int y1, int x2, int y2)
    {
        int deltaX = Math.Abs(x2 - x1), deltaY = Math.Abs(y2 - y1);
        int stepX = x1 < x2 ? 1 : -1, stepY = y1 < y2 ? 1 : -1;
        int major = Math.Max(deltaX, deltaY), minor = Math.Min(deltaX, deltaY);

        if (major == 0)
        {
            _canvas.DrawRect(DeviceRectangle(x1, y1, 1, 1), paint);
            return;
        }

        for (var i = 0; i <= major; i++)
        {
            var minorOffset = (2 * i * minor + major) / (2 * major);

            if (deltaX >= deltaY)
            {
                _canvas.DrawRect(DeviceRectangle(x1 + i * stepX, y1 + minorOffset * stepY, 1, 1), paint);
            }
            else
            {
                _canvas.DrawRect(DeviceRectangle(x1 + minorOffset * stepX, y1 + i * stepY, 1, 1), paint);
            }
        }
    }

    public void DrawPolyline(int[] xPoints, int[] yPoints, int pointCount)
    {
        for (var i = 1; i < pointCount; i++)
        {
            DrawLine(xPoints[i - 1], yPoints[i - 1], xPoints[i], yPoints[i]);
        }
    }

    public void DrawPolygon(JPolygon polygon) => DrawPolygon(polygon.XPoints, polygon.YPoints, polygon.NPoints);

    public void DrawPolygon(int[] xPoints, int[] yPoints, int pointCount)
    {
        if (pointCount <= 0)
        {
            return;
        }

        DrawPolyline(xPoints, yPoints, pointCount);
        DrawLine(xPoints[pointCount - 1], yPoints[pointCount - 1], xPoints[0], yPoints[0]);
    }

    public void FillPolygon(JPolygon polygon) => FillPolygon(polygon.XPoints, polygon.YPoints, polygon.NPoints);

    public void FillPolygon(int[] xPoints, int[] yPoints, int pointCount)
    {
        if (pointCount < 3 || !Begin())
        {
            return;
        }

        var path = new JavaPath(this);
        path.MoveTo(xPoints[0], yPoints[0]);

        for (var i = 1; i < pointCount; i++)
        {
            path.LineTo(xPoints[i], yPoints[i]);
        }

        path.Fill(SKPathFillType.EvenOdd);
        End();
    }

    /// <summary>
    /// A <c>java.awt.geom</c> path filled the way Java's non-antialiased pipeline fills it: with the default
    /// stroke-normalisation hint every end point moves to <c>floor(c + 0.25) + 0.25</c> (control points move with
    /// their end points), and pixels whose centres are inside are set. Scaled up, the same path is drawn smoothly.
    /// </summary>
    private sealed class JavaPath(JGraphics graphics, bool curved = false)
    {
        private readonly SKPath _path = new();
        private readonly SpanFiller _spans = new();
        private double _adjX, _adjY;

        private bool Exact => graphics._scale == 1;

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
                return (x + 0.5, y + 0.5, 0.5, 0.5); // fits Java 21's oval and round-rect fills (see SpanFiller)
            }

            double snappedX = Math.Floor(x + 0.25) + 0.25, snappedY = Math.Floor(y + 0.25) + 0.25;

            return (snappedX, snappedY, snappedX - x, snappedY - y);
        }

        private float Scaled(double value) => (float)(value * graphics._scale);

        public void MoveTo(double x, double y)
        {
            var (adjustedX, adjustedY, shiftX, shiftY) = Adjust(x, y);
            _adjX = shiftX;
            _adjY = shiftY;
            _path.MoveTo(Scaled(adjustedX), Scaled(adjustedY));
            _spans.MoveTo(adjustedX, adjustedY);
        }

        public void LineTo(double x, double y)
        {
            var (adjustedX, adjustedY, shiftX, shiftY) = Adjust(x, y);
            _adjX = shiftX;
            _adjY = shiftY;
            _path.LineTo(Scaled(adjustedX), Scaled(adjustedY));
            _spans.LineTo(adjustedX, adjustedY);
        }

        public void CubicTo(double x1, double y1, double x2, double y2, double x3, double y3)
        {
            var (adjustedX, adjustedY, shiftX, shiftY) = Adjust(x3, y3);
            double c1x = x1 + graphics._translateX + _adjX, c1y = y1 + graphics._translateY + _adjY;
            double c2x = x2 + graphics._translateX + shiftX, c2y = y2 + graphics._translateY + shiftY;
            _adjX = shiftX;
            _adjY = shiftY;
            _path.CubicTo(Scaled(c1x), Scaled(c1y), Scaled(c2x), Scaled(c2y), Scaled(adjustedX), Scaled(adjustedY));
            _spans.CubicTo(c1x, c1y, c2x, c2y, adjustedX, adjustedY);
        }

        public void Close()
        {
            _path.Close();
            _spans.Close();
        }

        public void Fill(SKPathFillType rule)
        {
            if (Exact)
            {
                var paint = graphics.Fill();
                _spans.Fill(rule == SKPathFillType.EvenOdd, (y, x0, x1) => graphics._canvas.DrawRect(new SKRect(x0, y, x1, y + 1), paint));
            }
            else
            {
                _path.Close();
                _path.FillType = rule;
                graphics._canvas.DrawPath(_path, graphics.Fill(true));
            }

            _path.Dispose();
        }
    }

    // java.awt.geom.Ellipse2D's Bézier approximation.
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

    private void EllipsePath(JavaPath path, double x, double y, double width, double height)
    {
        path.MoveTo(x + width, y + height / 2);

        foreach (var segment in EllipseControlPoints)
        {
            path.CubicTo(x + segment[0] * width, y + segment[1] * height, x + segment[2] * width, y + segment[3] * height, x + segment[4] * width, y + segment[5] * height);
        }

        path.Close();
    }

    // java.awt.geom.RoundRectangle2D's path.
    private static readonly double RrA = 1.0 - Math.Cos(Math.PI / 4.0);
    private static readonly double RrB = Math.Tan(Math.PI / 4.0);
    private static readonly double RrC = Math.Sqrt(1.0 + RrB * RrB) - 1 + RrA;
    private static readonly double RrCv = 4.0 / 3.0 * RrA * RrB / RrC;
    private static readonly double RrAcv = (1.0 - RrCv) / 2.0;

    private void RoundRectanglePath(JavaPath path, double x, double y, double width, double height, double arcWidth, double arcHeight)
    {
        arcWidth = Math.Min(width, Math.Abs(arcWidth));
        arcHeight = Math.Min(height, Math.Abs(arcHeight));
        var acv = RrAcv;
        double[][] segments =
        [
            [0.0, 0.0, 0.0, 0.5],
            [0.0, 0.0, 1.0, -0.5],
            [0.0, 0.0, 1.0, -acv, 0.0, acv, 1.0, 0.0, 0.0, 0.5, 1.0, 0.0],
            [1.0, -0.5, 1.0, 0.0],
            [1.0, -acv, 1.0, 0.0, 1.0, 0.0, 1.0, -acv, 1.0, 0.0, 1.0, -0.5],
            [1.0, 0.0, 0.0, 0.5],
            [1.0, 0.0, 0.0, acv, 1.0, -acv, 0.0, 0.0, 1.0, -0.5, 0.0, 0.0],
            [0.0, 0.5, 0.0, 0.0],
            [0.0, acv, 0.0, 0.0, 0.0, 0.0, 0.0, acv, 0.0, 0.0, 0.0, 0.5],
        ];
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

        var path = new JavaPath(this, curved: true);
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
            // Java: LoopPipe.drawOval → draw(new Ellipse2D.Float(x, y, w, h)) → the native outline renderer
            // (ProcessPath in draw mode), whose segments are drawLine loops. As in Java the translation is added to
            // the float coordinates inside the renderer, and the clip and the output are absolute.
            var paint = Fill();
            var (coordinates, types) = JavaPathRenderer.EllipsePath(x, y, width, height);
            JavaPathRenderer.DrawPath(coordinates, types, types.Length, _translateX, _translateY,
                _clip.X, _clip.Y, _clip.X + _clip.Width, _clip.Y + _clip.Height,
                (x0, y0, x1, y1) => JavaLine(paint, x0 - _translateX, y0 - _translateY, x1 - _translateX, y1 - _translateY),
                (pixelX, pixelY) => _canvas.DrawRect(DeviceRectangle(pixelX - _translateX, pixelY - _translateY, 1, 1), paint));
        }
        else
        {
            // Scaled: a smooth stroke through the pixel centres, one logical pixel wide.
            using var paint = new SKPaint { Color = Color.ToSkia(), Style = SKPaintStyle.Stroke, StrokeWidth = _scale, IsAntialias = true };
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

        using var paint = new SKPaint { Color = Color.ToSkia(), Style = SKPaintStyle.Stroke, StrokeWidth = _scale == 1 ? 0 : _scale, IsAntialias = _scale != 1 };
        var halfStroke = _scale / 2;
        var rectangle = DeviceRectangle(x, y, width, height);
        _canvas.DrawArc(new SKRect(rectangle.Left + halfStroke, rectangle.Top + halfStroke, rectangle.Right + halfStroke, rectangle.Bottom + halfStroke), -startAngle, -arcAngle, false, paint);
        End();
    }

    // ---- text ----

    /// <summary>Draws <paramref name="text"/> with its baseline at y, glyphs at Java's integer advances.</summary>
    public void DrawString(string text, int x, int y)
    {
        if (string.IsNullOrEmpty(text) || !Begin())
        {
            return;
        }

        var metrics = JFontMetrics.For(Font);
        var primary = Font.Typeface;
        using var font = JFontMetrics.CreateSkiaFont(primary, Font.Size * _scale);
        font.Edging = _settings.TextAntialias ? SKFontEdging.Antialias : SKFontEdging.Alias;
        using var paint = new SKPaint { Color = Color.ToSkia(), IsAntialias = _settings.TextAntialias };
        var baseline = ToDevice(_translateY + y);
        var pen = _translateX + x;
        var index = 0;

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

                pen = DrawRun(text, start, index, pen, baseline, primary, font, metrics, paint);
            }
            else
            {
                var fallback = Fonts.Fallback(primary, text[index]);

                if (fallback is null)
                {
                    pen = DrawRun(text, start, index + 1, pen, baseline, primary, font, metrics, paint);
                }
                else
                {
                    using var fallbackFont = JFontMetrics.CreateSkiaFont(fallback, Font.Size * _scale);
                    fallbackFont.Edging = font.Edging;
                    pen = DrawRun(text, start, index + 1, pen, baseline, fallback, fallbackFont, metrics, paint);
                }

                index++;
            }
        }

        End();
    }

    private int DrawRun(string text, int start, int end, int pen, float baseline, SKTypeface typeface, SKFont font, JFontMetrics metrics, SKPaint paint)
    {
        var count = end - start;
        var glyphs = new ushort[count];
        var positions = new SKPoint[count];

        for (var k = 0; k < count; k++)
        {
            var character = text[start + k];
            glyphs[k] = character < 32 ? typeface.GetGlyph(' ') : typeface.GetGlyph(character);
            positions[k] = new SKPoint(ToDevice(pen), baseline);
            pen += metrics.CharWidth(character);
        }

        using var builder = new SKTextBlobBuilder();
        var run = builder.AllocatePositionedRun(font, count);
        run.SetGlyphs(glyphs);
        run.SetPositions(positions);
        using var blob = builder.Build();

        if (blob is not null)
        {
            _canvas.DrawText(blob, 0, 0, paint);
        }

        return pen;
    }

    public void DrawCharacters(char[] data, int offset, int length, int x, int y) =>
        DrawString(new string(data, offset, length), x, y);

    // ---- images ----

    public bool DrawImage(JImage? image, int x, int y) =>
        image is not null && DrawImage(image, x, y, image.Width, image.Height);

    public bool DrawImage(JImage? image, int x, int y, int width, int height)
    {
        if (image is null || width <= 0 || height <= 0 || !Begin())
        {
            return true;
        }

        // Java scaled images by pixel replication; whole-number scales keep that, others may smooth.
        var sampling = Smooth && _settings.SmoothImages
            // No mipmaps: images are only ever scaled up, and Skia rebuilds the mip chain on every draw (25× slower).
            ? new SKSamplingOptions(SKFilterMode.Linear)
            : new SKSamplingOptions(SKFilterMode.Nearest);
        using var paint = new SKPaint();
        _canvas.DrawImage(image.ToSkia(), DeviceRectangle(x, y, width, height), sampling, paint);
        End();

        return true;
    }
}
