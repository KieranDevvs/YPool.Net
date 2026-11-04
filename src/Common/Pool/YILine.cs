using YPool.Common.Numerics;

namespace YPool.Common.Pool;

/// <summary>A fixed-point line between two points.</summary>
[SnapshotState(Kind = 5)]
public sealed partial class YILine
{
    public YIPoint From = new();
    public YIPoint To = new();

    [SnapshotFormerName("_a")]
    private Fixed _lineLength;

    [SnapshotFormerName("_b")]
    private Fixed _distanceToEnd;

    [SnapshotFormerName("_c")]
    private Fixed _distanceToStart;

    public YILine() => SetCoordinates(Fixed.Zero, Fixed.Zero, Fixed.Zero, Fixed.Zero);

    public YILine(YIPoint from, YIPoint to) => SetCoordinates(from, to);

    /// <summary>The distance from <paramref name="point"/> to the line (by Heron's formula).</summary>
    public Fixed Distance(YIPoint point)
    {
        _lineLength = From.Distance(To);
        _distanceToEnd = point.Distance(To);
        _distanceToStart = point.Distance(From);

        if (_lineLength > Fixed.Zero)
        {
            var semiPerimeter = (_lineLength + _distanceToEnd + _distanceToStart) / Fixed.Two;
            var area = (semiPerimeter * ((semiPerimeter - _lineLength) * ((semiPerimeter - _distanceToEnd) * (semiPerimeter - _distanceToStart)))).Sqrt();

            return Fixed.Two * area / _lineLength;
        }

        return _distanceToEnd;
    }

    /// <summary>Moves <see cref="From"/> back by the line's length (the argument is ignored, as it always was).</summary>
    public void ExtendFrom(Fixed _)
    {
        var length = Length();

        if (length > Fixed.Zero)
        {
            var cosine = (To.X - From.X) / length;
            var sine = (To.Y - From.Y) / length;
            From.SetCoordinates(From.X - length * cosine, From.Y - length * sine);
        }
    }

    /// <summary>Moves <see cref="From"/> forward by the line's length (the argument is ignored, and it moves the start, as it always did).</summary>
    public void ExtendTo(Fixed _)
    {
        var length = Length();

        if (length > Fixed.Zero)
        {
            var cosine = (To.X - From.X) / length;
            var sine = (To.Y - From.Y) / length;
            From.SetCoordinates(From.X + length * cosine, From.Y + length * sine);
        }
    }

    public bool IsNear() =>
        _distanceToEnd * _distanceToEnd <= _lineLength * _lineLength + _distanceToStart * _distanceToStart
        && _distanceToStart * _distanceToStart <= _lineLength * _lineLength + _distanceToEnd * _distanceToEnd;

    public Fixed Length() => From.Distance(To);

    public void SetCoordinates(Fixed x1, Fixed y1, Fixed x2, Fixed y2)
    {
        From.SetCoordinates(x1, y1);
        To.SetCoordinates(x2, y2);
    }

    public void SetCoordinates(YIPoint from, YIPoint to) => SetCoordinates(from.X, from.Y, to.X, to.Y);

    public override string ToString() => $"{From} - {To}";
}
