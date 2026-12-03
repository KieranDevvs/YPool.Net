using System;
namespace YPool.Client.Drawing;

/// <summary>
/// The outline renderer of the original's non-antialiased pipeline: OpenJDK's <c>ProcessPath.c</c> in draw mode
/// (<c>doDrawPath</c>), which <c>LoopPipe.draw</c> uses for thin strokes (<c>drawOval</c>, <c>drawArc</c>,
/// <c>draw(Shape)</c>). Curves are split into monotonic pieces and flattened by adaptive forward differencing in
/// 10-bit fixed point; each piece is drawn as a Bresenham line (the original's <c>drawLine</c> loop) between pixel
/// positions chosen with sub-pixel precision. A line-for-line port: names, constants, float/double evaluation
/// order and integer truncation follow the C source.
/// </summary>
internal sealed class PathRenderer
{
    public const byte SegmentMoveTo = 0;
    public const byte SegmentLineTo = 1;
    public const byte SegmentQuadTo = 2;
    public const byte SegmentCubicTo = 3;
    public const byte SegmentClose = 4;

    private const int MaxCubicSize = 256;
    private const int MaxQuadSize = 1024;
    private const int ForwardPrecision = 7;
    private const int FixedPointPrecision = 10;
    private const int FixedPointMultiplier = 1 << FixedPointPrecision;
    private const int FixedPointHalfMultiplier = FixedPointMultiplier >> 1;
    private const int FixedPointWholeMask = -FixedPointMultiplier;
    private const int ForwardDifferenceCubicSteps = 3;
    private const int DfQuadSteps = 2;
    private const int ForwardDifferenceCubicShift = ForwardPrecision + ForwardDifferenceCubicSteps * 3 - FixedPointPrecision;
    private const int DfQuadShift = ForwardPrecision + DfQuadSteps * 2 - FixedPointPrecision;
    private const int ForwardDifferenceCubicCount = 1 << ForwardDifferenceCubicSteps;
    private const int DfQuadCount = 1 << DfQuadSteps;
    private const int ForwardDifferenceCubicDecreaseBound = 1 << (ForwardDifferenceCubicSteps * 3 + ForwardPrecision + 2);
    private const int ForwardDifferenceCubicIncreaseBound = 1 << (ForwardDifferenceCubicSteps * 3 + ForwardPrecision - 1);
    private const int ForwardDifferenceQuadDecreaseBound = 1 << (DfQuadSteps * 2 + ForwardPrecision + 2);
    private const int CubicAFixedPointMultiplier = 1 << ForwardPrecision;
    private const int CubicBFixedPointMultiplier = 1 << (ForwardDifferenceCubicSteps + ForwardPrecision + 1);
    private const int CubicCFixedPointMultiplier = 1 << (ForwardDifferenceCubicSteps * 2 + ForwardPrecision);
    private const int QuadAFixedPointMultiplier = 1 << ForwardPrecision;
    private const int QuadBFixedPointMultiplier = 1 << (DfQuadSteps + ForwardPrecision);
    private const float UpperBound = float.MaxValue / 4.0f;
    private const float LowerBound = -UpperBound;
    private const int UpperOutputBound = 1 << (30 - FixedPointPrecision);
    private const int LowerOutputBound = -UpperOutputBound;
    private const float Epsf = 1.0f / FixedPointMultiplier;

    private enum ClipResult
    {
        MinClipped,
        MaxClipped,
        NotClipped,
        Invisible,
    }

    private readonly Action<int, int, int, int> _drawLine;
    private readonly Action<int, int> _drawPixel;
    private int _xMin;
    private int _yMin;
    private int _xMax;
    private int _yMax;
    private float _xMinimum;
    private float _yMinimum;
    private float _xMaximum;
    private float _yMaximum;

    private PathRenderer(Action<int, int, int, int> drawLine, Action<int, int> drawPixel, int xMin, int yMin, int xMax, int yMax)
    {
        _drawLine = drawLine;
        _drawPixel = drawPixel;
        _xMin = xMin;
        _yMin = yMin;
        _xMax = xMax;
        _yMax = yMax;
    }

    /// <summary>
    /// <c>doDrawPath</c> with the default stroke-control hint: draws the path (<paramref name="coordinates"/> as stored by
    /// a <c>Path2D.Float</c>) translated by (<paramref name="transX"/>, <paramref name="transY"/>), clipped to
    /// [xMin, xMax) × [yMin, yMax). <paramref name="drawLine"/> draws a line with both ends (like the original's <c>drawLine</c>);
    /// <paramref name="drawPixel"/> one pixel.
    /// </summary>
    public static void DrawPath(float[] coordinates, byte[] types, int typeCount, int transX, int transY,
        int xMin, int yMin, int xMax, int yMax, Action<int, int, int, int> drawLine, Action<int, int> drawPixel)
    {
        new PathRenderer(drawLine, drawPixel, xMin, yMin, xMax, yMax).ProcessPath(transX, transY, coordinates, coordinates.Length, types, typeCount);
    }

    /// <summary>
    /// The path of <c>new Ellipse2D.Float(x, y, w, h)</c> as <c>Path2D.Float</c> stores it (<c>EllipseIterator</c>
    /// in double precision, each coordinate rounded to float).
    /// </summary>
    public static (float[] Coords, byte[] Types) EllipsePath(float x, float y, float width, float height)
    {
        const double controlValue = 0.5522847498307933;
        const double pcv = 0.5 + controlValue * 0.5;
        const double ncv = 0.5 - controlValue * 0.5;
        double[][] ctrlpts =
        [
            [1.0, pcv, pcv, 1.0, 0.5, 1.0],
            [ncv, 1.0, 0.0, pcv, 0.0, 0.5],
            [0.0, ncv, ncv, 0.0, 0.5, 0.0],
            [pcv, 0.0, 1.0, ncv, 1.0, 0.5],
        ];
        double ellipseX = x;
        double ellipseY = y;
        double ellipseWidth = width;
        double ellipseHeight = height;

        if (ellipseWidth < 0 || ellipseHeight < 0)
        {
            return ([], []);
        }

        var coordinates = new float[2 + 4 * 6];
        var types = new byte[] { SegmentMoveTo, SegmentCubicTo, SegmentCubicTo, SegmentCubicTo, SegmentCubicTo, SegmentClose };
        coordinates[0] = (float)(ellipseX + ctrlpts[3][4] * ellipseWidth);
        coordinates[1] = (float)(ellipseY + ctrlpts[3][5] * ellipseHeight);

        for (var segment = 0; segment < 4; segment++)
        {
            var segmentControls = ctrlpts[segment];
            var offset = 2 + segment * 6;

            for (var k = 0; k < 6; k += 2)
            {
                coordinates[offset + k] = (float)(ellipseX + segmentControls[k] * ellipseWidth);
                coordinates[offset + k + 1] = (float)(ellipseY + segmentControls[k + 1] * ellipseHeight);
            }
        }

        return (coordinates, types);
    }

    // ---------------------------------------------------------------- clipping

    /// <summary><c>TESTANDCLIP</c> with <c>TYPE = jint</c>.</summary>
    private static ClipResult TestAndClip(float lineMin, float lineMax, ref int testedStart, ref int otherStart, int testedEnd, int otherEnd)
    {
        double clipValue;
        ClipResult res;

        if (testedStart < lineMin || testedStart > lineMax)
        {
            if (testedStart < lineMin)
            {
                if (testedEnd < lineMin)
                {
                    return ClipResult.Invisible;
                }

                res = ClipResult.MinClipped;
                clipValue = lineMin;
            }
            else
            {
                if (testedEnd > lineMax)
                {
                    return ClipResult.Invisible;
                }

                res = ClipResult.MaxClipped;
                clipValue = lineMax;
            }

            otherStart = (int)(otherStart + ((double)(clipValue - testedStart) * (otherEnd - otherStart)) / (testedEnd - testedStart));
            testedStart = (int)clipValue;

            return res;
        }

        return ClipResult.NotClipped;
    }

    /// <summary><c>TESTANDCLIP</c> with <c>TYPE = jfloat</c>.</summary>
    private static ClipResult TestAndClip(float lineMin, float lineMax, ref float testedStart, ref float otherStart, float testedEnd, float otherEnd)
    {
        double clipValue;
        ClipResult res;

        if (testedStart < lineMin || testedStart > lineMax)
        {
            if (testedStart < lineMin)
            {
                if (testedEnd < lineMin)
                {
                    return ClipResult.Invisible;
                }

                res = ClipResult.MinClipped;
                clipValue = lineMin;
            }
            else
            {
                if (testedEnd > lineMax)
                {
                    return ClipResult.Invisible;
                }

                res = ClipResult.MaxClipped;
                clipValue = lineMax;
            }

            // (b2 - b1) and (a2 - a1) are float subtractions, promoted to double.
            var otherDelta = otherEnd - otherStart;
            var testedDelta = testedEnd - testedStart;
            otherStart = (float)(otherStart + ((double)(clipValue - testedStart) * otherDelta) / testedDelta);
            testedStart = (float)clipValue;

            return res;
        }

        return ClipResult.NotClipped;
    }

    private static bool IsClipped(ClipResult res) => res is ClipResult.MinClipped or ClipResult.MaxClipped;

    // ---------------------------------------------------------------- PROCESS_LINE / PROCESS_POINT

    private void ProcessLineFixed(int fixedX0, int fixedY0, int fixedX1, int fixedY1, bool checkBounds, int[] pixelInfo)
    {
        var x0 = fixedX0 >> FixedPointPrecision;
        var y0 = fixedY0 >> FixedPointPrecision;
        var x1 = fixedX1 >> FixedPointPrecision;
        var y1 = fixedY1 >> FixedPointPrecision;

        if (checkBounds)
        {
            var xMinimum = _xMinimum + 0.5f;
            var yMinimum = _yMinimum + 0.5f;
            var xMaximum = _xMaximum + 0.5f;
            var yMaximum = _yMaximum + 0.5f;

            if (TestAndClip(yMinimum, yMaximum, ref y0, ref x0, y1, x1) == ClipResult.Invisible)
            {
                return;
            }

            if (TestAndClip(yMinimum, yMaximum, ref y1, ref x1, y0, x0) == ClipResult.Invisible)
            {
                return;
            }

            if (TestAndClip(xMinimum, xMaximum, ref x0, ref y0, x1, y1) == ClipResult.Invisible)
            {
                return;
            }

            if (TestAndClip(xMinimum, xMaximum, ref x1, ref y1, x0, y0) == ClipResult.Invisible)
            {
                return;
            }
        }

        // Lines of just one pixel.
        if (((x0 ^ x1) | (y0 ^ y1)) == 0)
        {
            if (pixelInfo[0] == 0)
            {
                pixelInfo[0] = 1;
                pixelInfo[1] = x0;
                pixelInfo[2] = y0;
                pixelInfo[3] = x0;
                pixelInfo[4] = y0;
                _drawPixel(x0, y0);
            }
            else if ((x0 != pixelInfo[3] || y0 != pixelInfo[4]) && (x0 != pixelInfo[1] || y0 != pixelInfo[2]))
            {
                _drawPixel(x0, y0);
                pixelInfo[3] = x0;
                pixelInfo[4] = y0;
            }

            return;
        }

        if (pixelInfo[0] != 0 && ((pixelInfo[1] == x0 && pixelInfo[2] == y0) || (pixelInfo[3] == x0 && pixelInfo[4] == y0)))
        {
            _drawPixel(x0, y0);
        }

        _drawLine(x0, y0, x1, y1);

        if (pixelInfo[0] == 0)
        {
            pixelInfo[0] = 1;
            pixelInfo[1] = x0;
            pixelInfo[2] = y0;
            pixelInfo[3] = x0;
            pixelInfo[4] = y0;
        }

        // Switch the last pixel on again if an earlier segment had drawn it.
        if ((pixelInfo[1] == x1 && pixelInfo[2] == y1) || (pixelInfo[3] == x1 && pixelInfo[4] == y1))
        {
            _drawPixel(x1, y1);
        }

        pixelInfo[3] = x1;
        pixelInfo[4] = y1;
    }

    private void ProcessPoint(int fX, int fY, bool checkBounds, int[] pixelInfo)
    {
        var x = fX >> FixedPointPrecision;
        var y = fY >> FixedPointPrecision;

        if (checkBounds && (_yMin > y || _yMax <= y || _xMin > x || _xMax <= x))
        {
            return;
        }

        if (pixelInfo[0] == 0)
        {
            pixelInfo[0] = 1;
            pixelInfo[1] = x;
            pixelInfo[2] = y;
            pixelInfo[3] = x;
            pixelInfo[4] = y;
            _drawPixel(x, y);
        }
        else if ((x != pixelInfo[3] || y != pixelInfo[4]) && (x != pixelInfo[1] || y != pixelInfo[2]))
        {
            _drawPixel(x, y);
            pixelInfo[3] = x;
            pixelInfo[4] = y;
        }
    }

    // ---------------------------------------------------------------- ProcessFixedLine

    /// <summary><c>ProcessFixedLine</c>: a segment with sub-pixel end points (<c>MDP_PREC</c> fraction bits).</summary>
    private void ProcessFixedLine(int x1, int y1, int x2, int y2, int[] pixelInfo, bool checkBounds)
    {
        // Inside one (X, Y)–(X + 1, Y + 1) box?
        var differentBits = (x1 ^ x2) | (y1 ^ y2);
        int adjustedX1;
        int adjustedY1;
        int adjustedX2;
        int adjustedY2;

        if ((differentBits & FixedPointWholeMask) == 0)
        {
            // Segments with the same integer start and end points.
            if (differentBits == 0)
            {
                ProcessPoint(x1 + FixedPointHalfMultiplier, y1 + FixedPointHalfMultiplier, checkBounds, pixelInfo);
            }

            return;
        }

        if (x1 == x2 || y1 == y2)
        {
            adjustedX1 = x1 + FixedPointHalfMultiplier;
            adjustedX2 = x2 + FixedPointHalfMultiplier;
            adjustedY1 = y1 + FixedPointHalfMultiplier;
            adjustedY2 = y2 + FixedPointHalfMultiplier;
        }
        else
        {
            var deltaX = x2 - x1;
            var deltaY = y2 - y1;
            var floorX1 = x1 & FixedPointWholeMask;
            var floorY1 = y1 & FixedPointWholeMask;
            var floorX2 = x2 & FixedPointWholeMask;
            var floorY2 = y2 & FixedPointWholeMask;

            // First end point.
            if (floorX1 == x1 || floorY1 == y1)
            {
                adjustedX1 = x1 + FixedPointHalfMultiplier;
                adjustedY1 = y1 + FixedPointHalfMultiplier;
            }
            else
            {
                var boundaryX1 = x1 < x2 ? floorX1 + FixedPointMultiplier : floorX1;
                var boundaryY1 = y1 < y2 ? floorY1 + FixedPointMultiplier : floorY1;
                var cross = y1 + (boundaryX1 - x1) * deltaY / deltaX;

                if (cross >= floorY1 && cross <= floorY1 + FixedPointMultiplier)
                {
                    adjustedX1 = boundaryX1;
                    adjustedY1 = cross + FixedPointHalfMultiplier;
                }
                else
                {
                    cross = x1 + (boundaryY1 - y1) * deltaX / deltaY;
                    adjustedX1 = cross + FixedPointHalfMultiplier;
                    adjustedY1 = boundaryY1;
                }
            }

            // Second end point.
            if (floorX2 == x2 || floorY2 == y2)
            {
                adjustedX2 = x2 + FixedPointHalfMultiplier;
                adjustedY2 = y2 + FixedPointHalfMultiplier;
            }
            else
            {
                var boundaryX2 = x1 > x2 ? floorX2 + FixedPointMultiplier : floorX2;
                var boundaryY2 = y1 > y2 ? floorY2 + FixedPointMultiplier : floorY2;
                var cross = y2 + (boundaryX2 - x2) * deltaY / deltaX;

                if (cross >= floorY2 && cross <= floorY2 + FixedPointMultiplier)
                {
                    adjustedX2 = boundaryX2;
                    adjustedY2 = cross + FixedPointHalfMultiplier;
                }
                else
                {
                    cross = x2 + (boundaryY2 - y2) * deltaX / deltaY;
                    adjustedX2 = cross + FixedPointHalfMultiplier;
                    adjustedY2 = boundaryY2;
                }
            }
        }

        ProcessLineFixed(adjustedX1, adjustedY1, adjustedX2, adjustedY2, checkBounds, pixelInfo);
    }

    // ---------------------------------------------------------------- quads

    private void DrawMonotonicQuad(float[] coordinates, bool checkBounds, int[] pixelInfo)
    {
        var x0 = (int)(coordinates[0] * FixedPointMultiplier);
        var y0 = (int)(coordinates[1] * FixedPointMultiplier);
        var endX = (int)(coordinates[4] * FixedPointMultiplier);
        var endY = (int)(coordinates[5] * FixedPointMultiplier);

        var positionX = (x0 & ~FixedPointWholeMask) << DfQuadShift;
        var positionY = (y0 & ~FixedPointWholeMask) << DfQuadShift;
        var count = DfQuadCount;
        var shift = DfQuadShift;

        var coefficientAX = (int)((coordinates[0] - 2 * coordinates[2] + coordinates[4]) * QuadAFixedPointMultiplier);
        var coefficientAY = (int)((coordinates[1] - 2 * coordinates[3] + coordinates[5]) * QuadAFixedPointMultiplier);
        var coefficientBX = (int)((-2 * coordinates[0] + 2 * coordinates[2]) * QuadBFixedPointMultiplier);
        var by = (int)((-2 * coordinates[1] + 2 * coordinates[3]) * QuadBFixedPointMultiplier);

        var ddpx = 2 * coefficientAX;
        var ddpy = 2 * coefficientAY;
        var dpx = coefficientAX + coefficientBX;
        var dpy = coefficientAY + by;

        int x1;
        int y1;
        var x2 = x0;
        var y2 = y0;

        var maxDD = Math.Max(Abs32(ddpx), Abs32(ddpy));
        var x0w = x0 & FixedPointWholeMask;
        var y0w = y0 & FixedPointWholeMask;
        var deltaX = endX - x0;
        var deltaY = endY - y0;

        while (maxDD > ForwardDifferenceQuadDecreaseBound)
        {
            dpx = (dpx << 1) - coefficientAX;
            dpy = (dpy << 1) - coefficientAY;
            count <<= 1;
            maxDD >>= 2;
            positionX <<= 2;
            positionY <<= 2;
            shift += 2;
        }

        while (count-- > 1)
        {
            positionX += dpx;
            positionY += dpy;
            dpx += ddpx;
            dpy += ddpy;
            x1 = x2;
            y1 = y2;
            x2 = x0w + (positionX >> shift);
            y2 = y0w + (positionY >> shift);

            if (((endX - x2) ^ deltaX) < 0)
            {
                x2 = endX;
            }

            if (((endY - y2) ^ deltaY) < 0)
            {
                y2 = endY;
            }

            ProcessFixedLine(x1, y1, x2, y2, pixelInfo, checkBounds);
        }

        ProcessFixedLine(x2, y2, endX, endY, pixelInfo, checkBounds);
    }

    private void ProcessMonotonicQuad(float[] coordinates, int[] pixelInfo)
    {
        var secondHalf = new float[6];

        float xMin;
        float xMax;
        float yMin;
        float yMax;
        xMin = xMax = coordinates[0];
        yMin = yMax = coordinates[1];

        UpdateMinimum(ref xMin, coordinates[2]);
        UpdateMaximum(ref xMax, coordinates[2]);
        UpdateMinimum(ref yMin, coordinates[3]);
        UpdateMaximum(ref yMax, coordinates[3]);
        UpdateMinimum(ref xMin, coordinates[4]);
        UpdateMaximum(ref xMax, coordinates[4]);
        UpdateMinimum(ref yMin, coordinates[5]);
        UpdateMaximum(ref yMax, coordinates[5]);

        // Drawing: skip curves completely out of bounds.
        if (_xMaximum < xMin || _xMinimum > xMax || _yMaximum < yMin || _yMinimum > yMax)
        {
            return;
        }

        if (xMax - xMin > MaxQuadSize || yMax - yMin > MaxQuadSize)
        {
            secondHalf[4] = coordinates[4];
            secondHalf[5] = coordinates[5];
            secondHalf[2] = (coordinates[2] + coordinates[4]) / 2.0f;
            secondHalf[3] = (coordinates[3] + coordinates[5]) / 2.0f;

            coordinates[2] = (coordinates[0] + coordinates[2]) / 2.0f;
            coordinates[3] = (coordinates[1] + coordinates[3]) / 2.0f;
            coordinates[4] = secondHalf[0] = (coordinates[2] + secondHalf[2]) / 2.0f;
            coordinates[5] = secondHalf[1] = (coordinates[3] + secondHalf[3]) / 2.0f;

            ProcessMonotonicQuad(coordinates, pixelInfo);
            ProcessMonotonicQuad(secondHalf, pixelInfo);
        }
        else
        {
            DrawMonotonicQuad(coordinates, _xMinimum >= xMin || _xMaximum <= xMax || _yMinimum >= yMin || _yMaximum <= yMax, pixelInfo);
        }
    }

    private void ProcessFirstMonotonicPartOfQuad(float[] coordinates, int[] pixelInfo, float splitParameter)
    {
        var firstPart = new float[6];
        firstPart[0] = coordinates[0];
        firstPart[1] = coordinates[1];
        firstPart[2] = coordinates[0] + splitParameter * (coordinates[2] - coordinates[0]);
        firstPart[3] = coordinates[1] + splitParameter * (coordinates[3] - coordinates[1]);
        coordinates[2] = coordinates[2] + splitParameter * (coordinates[4] - coordinates[2]);
        coordinates[3] = coordinates[3] + splitParameter * (coordinates[5] - coordinates[3]);
        coordinates[0] = firstPart[4] = firstPart[2] + splitParameter * (coordinates[2] - firstPart[2]);
        coordinates[1] = firstPart[5] = firstPart[3] + splitParameter * (coordinates[3] - firstPart[3]);

        ProcessMonotonicQuad(firstPart, pixelInfo);
    }

    private void ProcessQuad(float[] coordinates, int[] pixelInfo)
    {
        var parameters = new double[2];
        var count = 0;
        double parameter;

        if ((coordinates[0] > coordinates[2] || coordinates[2] > coordinates[4]) && (coordinates[0] < coordinates[2] || coordinates[2] < coordinates[4]))
        {
            double coefficientAX = coordinates[0] - 2 * coordinates[2] + coordinates[4];

            if (coefficientAX != 0)
            {
                double coefficientBX = coordinates[0] - coordinates[2];
                parameter = coefficientBX / coefficientAX;

                if (parameter < 1.0 && parameter > 0.0)
                {
                    parameters[count++] = parameter;
                }
            }
        }

        if ((coordinates[1] > coordinates[3] || coordinates[3] > coordinates[5]) && (coordinates[1] < coordinates[3] || coordinates[3] < coordinates[5]))
        {
            double coefficientAY = coordinates[1] - 2 * coordinates[3] + coordinates[5];

            if (coefficientAY != 0)
            {
                double by = coordinates[1] - coordinates[3];
                parameter = by / coefficientAY;

                if (parameter < 1.0 && parameter > 0.0)
                {
                    if (count > 0)
                    {
                        if (parameters[0] > parameter)
                        {
                            parameters[count++] = parameters[0];
                            parameters[0] = parameter;
                        }
                        else if (parameters[0] < parameter)
                        {
                            parameters[count++] = parameter;
                        }
                    }
                    else
                    {
                        parameters[count++] = parameter;
                    }
                }
            }
        }

        switch (count)
        {
            case 1:
                ProcessFirstMonotonicPartOfQuad(coordinates, pixelInfo, (float)parameters[0]);
                break;
            case 2:
                ProcessFirstMonotonicPartOfQuad(coordinates, pixelInfo, (float)parameters[0]);
                parameter = parameters[1] - parameters[0];

                if (parameter > 0)
                {
                    ProcessFirstMonotonicPartOfQuad(coordinates, pixelInfo, (float)(parameter / (1.0 - parameters[0])));
                }

                break;
        }

        ProcessMonotonicQuad(coordinates, pixelInfo);
    }

    // ---------------------------------------------------------------- cubics

    private void DrawMonotonicCubic(float[] coordinates, bool checkBounds, int[] pixelInfo)
    {
        var x0 = (int)(coordinates[0] * FixedPointMultiplier);
        var y0 = (int)(coordinates[1] * FixedPointMultiplier);
        var endX = (int)(coordinates[6] * FixedPointMultiplier);
        var endY = (int)(coordinates[7] * FixedPointMultiplier);

        var positionX = (x0 & ~FixedPointWholeMask) << ForwardDifferenceCubicShift;
        var positionY = (y0 & ~FixedPointWholeMask) << ForwardDifferenceCubicShift;

        var increaseStepBound1 = ForwardDifferenceCubicIncreaseBound;
        var increaseStepBound2 = ForwardDifferenceCubicIncreaseBound << 1;
        var decreaseStepBound1 = ForwardDifferenceCubicDecreaseBound;
        var decreaseStepBound2 = ForwardDifferenceCubicDecreaseBound << 1;
        var count = ForwardDifferenceCubicCount;
        var shift = ForwardDifferenceCubicShift;

        var coefficientAX = (int)((-coordinates[0] + 3 * coordinates[2] - 3 * coordinates[4] + coordinates[6]) * CubicAFixedPointMultiplier);
        var coefficientAY = (int)((-coordinates[1] + 3 * coordinates[3] - 3 * coordinates[5] + coordinates[7]) * CubicAFixedPointMultiplier);
        var coefficientBX = (int)((3 * coordinates[0] - 6 * coordinates[2] + 3 * coordinates[4]) * CubicBFixedPointMultiplier);
        var by = (int)((3 * coordinates[1] - 6 * coordinates[3] + 3 * coordinates[5]) * CubicBFixedPointMultiplier);
        var coefficientCX = (int)((-3 * coordinates[0] + 3 * coordinates[2]) * CubicCFixedPointMultiplier);
        var coefficientCY = (int)((-3 * coordinates[1] + 3 * coordinates[3]) * CubicCFixedPointMultiplier);

        var dddpx = 6 * coefficientAX;
        var dddpy = 6 * coefficientAY;
        var ddpx = dddpx + coefficientBX;
        var ddpy = dddpy + by;
        var dpx = coefficientAX + (coefficientBX >> 1) + coefficientCX;
        var dpy = coefficientAY + (by >> 1) + coefficientCY;

        int x1;
        int y1;
        var x2 = x0;
        var y2 = y0;

        var x0w = x0 & FixedPointWholeMask;
        var y0w = y0 & FixedPointWholeMask;
        var deltaX = endX - x0;
        var deltaY = endY - y0;

        while (count > 0)
        {
            // Halve the step while the second difference changes too fast.
            while ((uint)(ddpx + decreaseStepBound1) > (uint)decreaseStepBound2 || (uint)(ddpy + decreaseStepBound1) > (uint)decreaseStepBound2)
            {
                ddpx = (ddpx << 1) - dddpx;
                ddpy = (ddpy << 1) - dddpy;
                dpx = (dpx << 2) - (ddpx >> 1);
                dpy = (dpy << 2) - (ddpy >> 1);

                count <<= 1;
                decreaseStepBound1 <<= 3;
                decreaseStepBound2 <<= 3;
                increaseStepBound1 <<= 3;
                increaseStepBound2 <<= 3;
                positionX <<= 3;
                positionY <<= 3;
                shift += 3;
            }

            // Double the step (only on even steps) while the first difference is small.
            while (((count & 1) ^ 1) != 0 && shift > ForwardDifferenceCubicShift
                && (uint)(dpx + increaseStepBound1) <= (uint)increaseStepBound2 && (uint)(dpy + increaseStepBound1) <= (uint)increaseStepBound2)
            {
                dpx = (dpx >> 2) + (ddpx >> 3);
                dpy = (dpy >> 2) + (ddpy >> 3);
                ddpx = (ddpx + dddpx) >> 1;
                ddpy = (ddpy + dddpy) >> 1;

                count >>= 1;
                decreaseStepBound1 >>= 3;
                decreaseStepBound2 >>= 3;
                increaseStepBound1 >>= 3;
                increaseStepBound2 >>= 3;
                positionX >>= 3;
                positionY >>= 3;
                shift -= 3;
            }

            count--;

            if (count != 0)
            {
                positionX += dpx;
                positionY += dpy;
                dpx += ddpx;
                dpy += ddpy;
                ddpx += dddpx;
                ddpy += dddpy;

                x1 = x2;
                y1 = y2;
                x2 = x0w + (positionX >> shift);
                y2 = y0w + (positionY >> shift);

                if (((endX - x2) ^ deltaX) < 0)
                {
                    x2 = endX;
                }

                if (((endY - y2) ^ deltaY) < 0)
                {
                    y2 = endY;
                }

                ProcessFixedLine(x1, y1, x2, y2, pixelInfo, checkBounds);
            }
            else
            {
                ProcessFixedLine(x2, y2, endX, endY, pixelInfo, checkBounds);
            }
        }
    }

    private void ProcessMonotonicCubic(float[] coordinates, int[] pixelInfo)
    {
        var secondHalf = new float[8];

        float middleX;
        float middleY;
        float xMin;
        float xMax;
        float yMin;
        float yMax;
        xMin = xMax = coordinates[0];
        yMin = yMax = coordinates[1];

        UpdateMinimum(ref xMin, coordinates[2]);
        UpdateMaximum(ref xMax, coordinates[2]);
        UpdateMinimum(ref yMin, coordinates[3]);
        UpdateMaximum(ref yMax, coordinates[3]);
        UpdateMinimum(ref xMin, coordinates[4]);
        UpdateMaximum(ref xMax, coordinates[4]);
        UpdateMinimum(ref yMin, coordinates[5]);
        UpdateMaximum(ref yMax, coordinates[5]);
        UpdateMinimum(ref xMin, coordinates[6]);
        UpdateMaximum(ref xMax, coordinates[6]);
        UpdateMinimum(ref yMin, coordinates[7]);
        UpdateMaximum(ref yMax, coordinates[7]);

        if (_xMaximum < xMin || _xMinimum > xMax || _yMaximum < yMin || _yMinimum > yMax)
        {
            return;
        }

        if (xMax - xMin > MaxCubicSize || yMax - yMin > MaxCubicSize)
        {
            secondHalf[6] = coordinates[6];
            secondHalf[7] = coordinates[7];
            secondHalf[4] = (coordinates[4] + coordinates[6]) / 2.0f;
            secondHalf[5] = (coordinates[5] + coordinates[7]) / 2.0f;

            middleX = (coordinates[2] + coordinates[4]) / 2.0f;
            middleY = (coordinates[3] + coordinates[5]) / 2.0f;
            secondHalf[2] = (middleX + secondHalf[4]) / 2.0f;
            secondHalf[3] = (middleY + secondHalf[5]) / 2.0f;

            coordinates[2] = (coordinates[0] + coordinates[2]) / 2.0f;
            coordinates[3] = (coordinates[1] + coordinates[3]) / 2.0f;
            coordinates[4] = (coordinates[2] + middleX) / 2.0f;
            coordinates[5] = (coordinates[3] + middleY) / 2.0f;
            coordinates[6] = secondHalf[0] = (coordinates[4] + secondHalf[2]) / 2.0f;
            coordinates[7] = secondHalf[1] = (coordinates[5] + secondHalf[3]) / 2.0f;

            ProcessMonotonicCubic(coordinates, pixelInfo);
            ProcessMonotonicCubic(secondHalf, pixelInfo);
        }
        else
        {
            DrawMonotonicCubic(coordinates, _xMinimum > xMin || _xMaximum < xMax || _yMinimum > yMin || _yMaximum < yMax, pixelInfo);
        }
    }

    private void ProcessFirstMonotonicPartOfCubic(float[] coordinates, int[] pixelInfo, float splitParameter)
    {
        var firstPart = new float[8];
        float middleX;
        float middleY;

        firstPart[0] = coordinates[0];
        firstPart[1] = coordinates[1];
        middleX = coordinates[2] + splitParameter * (coordinates[4] - coordinates[2]);
        middleY = coordinates[3] + splitParameter * (coordinates[5] - coordinates[3]);
        firstPart[2] = coordinates[0] + splitParameter * (coordinates[2] - coordinates[0]);
        firstPart[3] = coordinates[1] + splitParameter * (coordinates[3] - coordinates[1]);
        firstPart[4] = firstPart[2] + splitParameter * (middleX - firstPart[2]);
        firstPart[5] = firstPart[3] + splitParameter * (middleY - firstPart[3]);

        coordinates[4] = coordinates[4] + splitParameter * (coordinates[6] - coordinates[4]);
        coordinates[5] = coordinates[5] + splitParameter * (coordinates[7] - coordinates[5]);
        coordinates[2] = middleX + splitParameter * (coordinates[4] - middleX);
        coordinates[3] = middleY + splitParameter * (coordinates[5] - middleY);
        coordinates[0] = firstPart[6] = firstPart[4] + splitParameter * (coordinates[2] - firstPart[4]);
        coordinates[1] = firstPart[7] = firstPart[5] + splitParameter * (coordinates[3] - firstPart[5]);

        ProcessMonotonicCubic(firstPart, pixelInfo);
    }

    /// <summary><c>SOLVEQUADINRANGE</c>: roots of a·t² + b·t + c in (0, 1).</summary>
    private static void SolveQuadInRange(double coefficientA, double coefficientB, double coefficientC, double[] res, ref int rcnt)
    {
        double parameter;

        if (coefficientA != 0)
        {
            var discriminant = coefficientB * coefficientB - 4 * coefficientA * coefficientC;
            double stableTerm;

            if (discriminant < 0)
            {
                return;
            }

            discriminant = Math.Sqrt(discriminant);

            if (coefficientB < 0)
            {
                discriminant = -discriminant;
            }

            stableTerm = (coefficientB + discriminant) / -2.0;
            parameter = stableTerm / coefficientA;

            if (parameter < 1.0 && parameter > 0.0)
            {
                res[rcnt++] = parameter;
            }

            if (discriminant == 0 || stableTerm == 0)
            {
                return;
            }

            parameter = coefficientC / stableTerm;

            if (parameter < 1.0 && parameter > 0.0)
            {
                res[rcnt++] = parameter;
            }
        }
        else
        {
            if (coefficientB == 0)
            {
                return;
            }

            parameter = -coefficientC / coefficientB;

            if (parameter < 1.0 && parameter > 0.0)
            {
                res[rcnt++] = parameter;
            }
        }
    }

    private void ProcessCubic(float[] coordinates, int[] pixelInfo)
    {
        var parameters = new double[4];
        var count = 0;
        int index;

        if ((coordinates[0] > coordinates[2] || coordinates[2] > coordinates[4] || coordinates[4] > coordinates[6])
            && (coordinates[0] < coordinates[2] || coordinates[2] < coordinates[4] || coordinates[4] < coordinates[6]))
        {
            // Float arithmetic, then widened (as in C with float operands).
            double coefficientAX = -coordinates[0] + 3 * coordinates[2] - 3 * coordinates[4] + coordinates[6];
            double coefficientBX = 2 * (coordinates[0] - 2 * coordinates[2] + coordinates[4]);
            double coefficientCX = -coordinates[0] + coordinates[2];
            SolveQuadInRange(coefficientAX, coefficientBX, coefficientCX, parameters, ref count);
        }

        if ((coordinates[1] > coordinates[3] || coordinates[3] > coordinates[5] || coordinates[5] > coordinates[7])
            && (coordinates[1] < coordinates[3] || coordinates[3] < coordinates[5] || coordinates[5] < coordinates[7]))
        {
            double coefficientAY = -coordinates[1] + 3 * coordinates[3] - 3 * coordinates[5] + coordinates[7];
            double by = 2 * (coordinates[1] - 2 * coordinates[3] + coordinates[5]);
            double coefficientCY = -coordinates[1] + coordinates[3];
            SolveQuadInRange(coefficientAY, by, coefficientCY, parameters, ref count);
        }

        if (count > 0)
        {
            for (index = 1; index < count; index++)
            {
                var value = parameters[index];
                int position;

                for (position = index - 1; position >= 0 && parameters[position] > value; position--)
                {
                    parameters[position + 1] = parameters[position];
                }

                parameters[position + 1] = value;
            }

            ProcessFirstMonotonicPartOfCubic(coordinates, pixelInfo, (float)parameters[0]);

            for (index = 1; index < count; index++)
            {
                var parameterDelta = parameters[index] - parameters[index - 1];

                if (parameterDelta > 0)
                {
                    ProcessFirstMonotonicPartOfCubic(coordinates, pixelInfo, (float)(parameterDelta / (1.0 - parameters[index - 1])));
                }
            }
        }

        ProcessMonotonicCubic(coordinates, pixelInfo);
    }

    // ---------------------------------------------------------------- lines and the path

    private void ProcessLine(float[] startCoordinates, int startOffset, float[] endCoordinates, int endOffset, int[] pixelInfo)
    {
        var x1 = startCoordinates[startOffset];
        var y1 = startCoordinates[startOffset + 1];
        var x2 = endCoordinates[endOffset];
        var y2 = endCoordinates[endOffset + 1];
        var xMin = _xMinimum;
        var yMin = _yMinimum;
        var xMax = _xMaximum;
        var yMax = _yMaximum;
        ClipResult res;

        res = TestAndClip(yMin, yMax, ref y1, ref x1, y2, x2);

        if (res == ClipResult.Invisible)
        {
            return;
        }

        var clipped = IsClipped(res);
        res = TestAndClip(yMin, yMax, ref y2, ref x2, y1, x1);

        if (res == ClipResult.Invisible)
        {
            return;
        }

        var lastClipped = IsClipped(res);
        clipped = clipped || lastClipped;

        res = TestAndClip(xMin, xMax, ref x1, ref y1, x2, y2);

        if (res == ClipResult.Invisible)
        {
            return;
        }

        clipped = clipped || IsClipped(res);
        res = TestAndClip(xMin, xMax, ref x2, ref y2, x1, y1);

        if (res == ClipResult.Invisible)
        {
            return;
        }

        lastClipped = lastClipped || IsClipped(res);
        clipped = clipped || lastClipped;
        var fixedX1 = (int)(x1 * FixedPointMultiplier);
        var fixedY1 = (int)(y1 * FixedPointMultiplier);
        var fixedX2 = (int)(x2 * FixedPointMultiplier);
        var fixedY2 = (int)(y2 * FixedPointMultiplier);
        ProcessFixedLine(fixedX1, fixedY1, fixedX2, fixedY2, pixelInfo, clipped);
    }

    private void ProcessPath(float transXf, float transYf, float[] coordinates, int maxCoordinates, byte[] types, int typeCount)
    {
        var translatedCoordinates = new float[8];
        var closePoint = new float[2];
        var pixelInfo = new int[5];
        var skip = false;
        var subpathStarted = false;
        float lastX;
        float lastY;
        var index = 0;

        pixelInfo[0] = 0;
        // VALUE_STROKE_DEFAULT: (x, y) → (x, y).
        closePoint[0] = 0.0f;
        closePoint[1] = 0.0f;

        Adjust(ref _xMin, LowerOutputBound, UpperOutputBound);
        Adjust(ref _yMin, LowerOutputBound, UpperOutputBound);
        Adjust(ref _xMax, LowerOutputBound, UpperOutputBound);
        Adjust(ref _yMax, LowerOutputBound, UpperOutputBound);

        _xMinimum = _xMin - 0.5f;
        _yMinimum = _yMin - 0.5f;
        _xMaximum = _xMax - 0.5f - Epsf;
        _yMaximum = _yMax - 0.5f - Epsf;

        for (var i = 0; i < typeCount; i++)
        {
            switch (types[i])
            {
                case SegmentMoveTo:
                    if (index + 2 > maxCoordinates)
                    {
                        return;
                    }

                    translatedCoordinates[0] = coordinates[index++] + transXf;
                    translatedCoordinates[1] = coordinates[index++] + transYf;

                    if (InBounds(translatedCoordinates[0]) && InBounds(translatedCoordinates[1]))
                    {
                        subpathStarted = true;
                        skip = false;
                        closePoint[0] = translatedCoordinates[0];
                        closePoint[1] = translatedCoordinates[1];
                    }
                    else
                    {
                        skip = true;
                    }

                    break;
                case SegmentLineTo:
                    if (index + 2 > maxCoordinates)
                    {
                        return;
                    }

                    lastX = translatedCoordinates[2] = coordinates[index++] + transXf;
                    lastY = translatedCoordinates[3] = coordinates[index++] + transYf;

                    if (InBounds(lastX) && InBounds(lastY))
                    {
                        if (skip)
                        {
                            translatedCoordinates[0] = closePoint[0] = lastX;
                            translatedCoordinates[1] = closePoint[1] = lastY;
                            subpathStarted = true;
                            skip = false;
                        }
                        else
                        {
                            ProcessLine(translatedCoordinates, 0, translatedCoordinates, 2, pixelInfo);
                            translatedCoordinates[0] = lastX;
                            translatedCoordinates[1] = lastY;
                        }
                    }

                    break;
                case SegmentQuadTo:
                    if (index + 4 > maxCoordinates)
                    {
                        return;
                    }

                    translatedCoordinates[2] = coordinates[index++] + transXf;
                    translatedCoordinates[3] = coordinates[index++] + transYf;
                    lastX = translatedCoordinates[4] = coordinates[index++] + transXf;
                    lastY = translatedCoordinates[5] = coordinates[index++] + transYf;

                    if (InBounds(lastX) && InBounds(lastY))
                    {
                        if (skip)
                        {
                            translatedCoordinates[0] = closePoint[0] = lastX;
                            translatedCoordinates[1] = closePoint[1] = lastY;
                            subpathStarted = true;
                            skip = false;
                        }
                        else
                        {
                            if (InBounds(translatedCoordinates[2]) && InBounds(translatedCoordinates[3]))
                            {
                                ProcessQuad(translatedCoordinates, pixelInfo);
                            }
                            else
                            {
                                ProcessLine(translatedCoordinates, 0, translatedCoordinates, 4, pixelInfo);
                            }

                            translatedCoordinates[0] = lastX;
                            translatedCoordinates[1] = lastY;
                        }
                    }

                    break;
                case SegmentCubicTo:
                    if (index + 6 > maxCoordinates)
                    {
                        return;
                    }

                    translatedCoordinates[2] = coordinates[index++] + transXf;
                    translatedCoordinates[3] = coordinates[index++] + transYf;
                    translatedCoordinates[4] = coordinates[index++] + transXf;
                    translatedCoordinates[5] = coordinates[index++] + transYf;
                    lastX = translatedCoordinates[6] = coordinates[index++] + transXf;
                    lastY = translatedCoordinates[7] = coordinates[index++] + transYf;

                    if (InBounds(lastX) && InBounds(lastY))
                    {
                        if (skip)
                        {
                            translatedCoordinates[0] = closePoint[0] = translatedCoordinates[6];
                            translatedCoordinates[1] = closePoint[1] = translatedCoordinates[7];
                            subpathStarted = true;
                            skip = false;
                        }
                        else
                        {
                            if (InBounds(translatedCoordinates[2]) && InBounds(translatedCoordinates[3]) && InBounds(translatedCoordinates[4]) && InBounds(translatedCoordinates[5]))
                            {
                                ProcessCubic(translatedCoordinates, pixelInfo);
                            }
                            else
                            {
                                ProcessLine(translatedCoordinates, 0, translatedCoordinates, 6, pixelInfo);
                            }

                            translatedCoordinates[0] = lastX;
                            translatedCoordinates[1] = lastY;
                        }
                    }

                    break;
                case SegmentClose:
                    if (subpathStarted && !skip)
                    {
                        skip = false;

                        if (translatedCoordinates[0] != closePoint[0] || translatedCoordinates[1] != closePoint[1])
                        {
                            ProcessLine(translatedCoordinates, 0, closePoint, 0, pixelInfo);
                            translatedCoordinates[0] = closePoint[0];
                            translatedCoordinates[1] = closePoint[1];
                        }
                        // pProcessEndSubPath: a no-op when drawing.
                    }

                    break;
            }
        }
        // Drawing doesn't close open sub-paths (and ends them with the same no-op).
    }

    private static bool InBounds(float value) => value < UpperBound && value > LowerBound;

    private static void Adjust(ref int x, int lbnd, int ubnd)
    {
        if (x < lbnd)
        {
            x = lbnd;
        }
        else if (x > ubnd)
        {
            x = ubnd;
        }
    }

    private static void UpdateMinimum(ref float min, float x)
    {
        if (x < min)
        {
            min = x;
        }
    }

    private static void UpdateMaximum(ref float max, float x)
    {
        if (x > max)
        {
            max = x;
        }
    }

    private static int Abs32(int x) => (x ^ (x >> 31)) - (x >> 31);
}
