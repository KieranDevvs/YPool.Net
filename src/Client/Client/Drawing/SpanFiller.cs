using System;
using System.Collections.Generic;
namespace YPool.Client.Drawing;

/// <summary>
/// The original's non-antialiased shape filler: curves are subdivided until flat (at most 10 levels), and on each scanline the pixels whose centres lie in
/// <c>[ceil(xl - 0.5), ceil(xr - 0.5))</c> are filled, sampling at the pixel centre <c>y + 0.5</c>.
/// </summary>
internal sealed class SpanFiller
{
    private const int SubdivideMax = 10;

    // The original's polygons are exact with any flattening; 0.02 (squared distance) best fits its curve flattening.
    private const double MaxFlatnessSquared = 0.02;

    private readonly List<(double X0, double Y0, double X1, double Y1)> _edges = [];
    private readonly List<(double X, int Dir)> _crossings = [];
    private double _currentX;
    private double _currentY;
    private double _subpathStartX;
    private double _subpathStartY;

    public void MoveTo(double x, double y)
    {
        Close();
        _currentX = _subpathStartX = x;
        _currentY = _subpathStartY = y;
    }

    public void LineTo(double x, double y)
    {
        _edges.Add((_currentX, _currentY, x, y));
        _currentX = x;
        _currentY = y;
    }

    public void CubicTo(double x1, double y1, double x2, double y2, double x3, double y3)
    {
        Subdivide(0, _currentX, _currentY, x1, y1, x2, y2, x3, y3);
        _currentX = x3;
        _currentY = y3;
    }

    private void Subdivide(int level, double x0, double y0, double x1, double y1, double x2, double y2, double x3, double y3)
    {
        if (level < SubdivideMax && (PointSegmentDistanceSquared(x0, y0, x3, y3, x1, y1) > MaxFlatnessSquared || PointSegmentDistanceSquared(x0, y0, x3, y3, x2, y2) > MaxFlatnessSquared))
        {
            var ctrx = (x1 + x2) / 2;
            var ctry = (y1 + y2) / 2;
            var leftControl1X = (x0 + x1) / 2;
            var leftControl1Y = (y0 + y1) / 2;
            var rightControl2X = (x2 + x3) / 2;
            var rightControl2Y = (y2 + y3) / 2;
            var leftControl2X = (leftControl1X + ctrx) / 2;
            var leftControl2Y = (leftControl1Y + ctry) / 2;
            var rightControl1X = (ctrx + rightControl2X) / 2;
            var rightControl1Y = (ctry + rightControl2Y) / 2;
            var splitX = (leftControl2X + rightControl1X) / 2;
            var splitY = (leftControl2Y + rightControl1Y) / 2;
            Subdivide(level + 1, x0, y0, leftControl1X, leftControl1Y, leftControl2X, leftControl2Y, splitX, splitY);
            Subdivide(level + 1, splitX, splitY, rightControl1X, rightControl1Y, rightControl2X, rightControl2Y, x3, y3);

            return;
        }

        _edges.Add((x0, y0, x3, y3));
    }

    private static double PointSegmentDistanceSquared(double x1, double y1, double x2, double y2, double pointX, double pointY)
    {
        x2 -= x1;
        y2 -= y1;
        pointX -= x1;
        pointY -= y1;
        var dot = pointX * x2 + pointY * y2;
        double projectionLengthSquared;

        if (dot <= 0)
        {
            projectionLengthSquared = 0;
        }
        else
        {
            pointX = x2 - pointX;
            pointY = y2 - pointY;
            dot = pointX * x2 + pointY * y2;
            projectionLengthSquared = dot <= 0 ? 0 : dot * dot / (x2 * x2 + y2 * y2);
        }

        var distanceSquared = pointX * pointX + pointY * pointY - projectionLengthSquared;

        return distanceSquared < 0 ? 0 : distanceSquared;
    }

    public void Close()
    {
        if (_currentX != _subpathStartX || _currentY != _subpathStartY)
        {
            LineTo(_subpathStartX, _subpathStartY);
        }
    }

    /// <summary>Calls <paramref name="sink"/>.Span(y, x0, x1) for each horizontal run of pixels to fill.</summary>
    public void Fill(bool evenOdd, ISpanSink sink)
    {
        Close();

        if (_edges.Count == 0)
        {
            return;
        }

        var minY = double.MaxValue;
        var maxY = double.MinValue;

        foreach (var edge in _edges)
        {
            minY = Math.Min(minY, Math.Min(edge.Y0, edge.Y1));
            maxY = Math.Max(maxY, Math.Max(edge.Y0, edge.Y1));
        }

        var y0 = (int)Math.Ceiling(minY - 0.5);
        var y1 = (int)Math.Ceiling(maxY - 0.5);
        var crossings = _crossings;

        for (var y = y0; y < y1; y++)
        {
            var sampleY = y + 0.5;
            crossings.Clear();

            foreach (var (edgeX0, edgeY0, edgeX1, edgeY1) in _edges)
            {
                if (edgeY0 == edgeY1)
                {
                    continue;
                }

                var dir = edgeY1 > edgeY0 ? 1 : -1;
                var top = Math.Min(edgeY0, edgeY1);
                var bottom = Math.Max(edgeY0, edgeY1);

                if (sampleY < top || sampleY >= bottom)
                {
                    continue;
                }

                var x = edgeX0 + (sampleY - edgeY0) * (edgeX1 - edgeX0) / (edgeY1 - edgeY0);
                crossings.Add((x, dir));
            }

            crossings.Sort((first, second) => first.X.CompareTo(second.X));
            var winding = 0;

            for (var i = 0; i < crossings.Count - 1; i++)
            {
                winding += evenOdd ? 1 : crossings[i].Dir;
                var inside = evenOdd ? (winding & 1) != 0 : winding != 0;

                if (!inside)
                {
                    continue;
                }

                var spanStart = (int)Math.Ceiling(crossings[i].X - 0.5);
                var spanEnd = (int)Math.Ceiling(crossings[i + 1].X - 0.5);

                if (spanEnd > spanStart)
                {
                    sink.Span(y, spanStart, spanEnd);
                }
            }
        }
    }
}
