namespace YPool.Common.Pool;

/// <summary>Port of <c>common.po.YILine</c>: fixed-point line between two points.</summary>
public sealed class YILine
{
    public YIPoint From = new();
    public YIPoint To = new();
    private int _lineLength;
    private int _distanceToEnd;
    private int _distanceToStart;

    public YILine() => SetCoordinates(0, 0, 0, 0);

    public YILine(YIPoint from, YIPoint to) => SetCoordinates(from, to);

    /// <summary>Distance from <paramref name="z"/> to the line (Heron's formula, as in Java).</summary>
    public int Distance(YIPoint z)
    {
        _lineLength = From.Distance(To);
        _distanceToEnd = z.Distance(To);
        _distanceToStart = z.Distance(From);

        if (_lineLength > 0)
        {
            var semiPerimeter = PoolMath.Divide(_lineLength + _distanceToEnd + _distanceToStart, PoolMath.Two);
            var area = (int)PoolMath64.Sqrt(PoolMath.Multiply(semiPerimeter, PoolMath.Multiply(semiPerimeter - _lineLength, PoolMath.Multiply(semiPerimeter - _distanceToEnd, semiPerimeter - _distanceToStart))));

            return PoolMath.Divide(PoolMath.Multiply(PoolMath.Two, area), _lineLength);
        }

        return _distanceToEnd;
    }

    /// <summary>Java <c>extendX</c> (ignores its argument, as in Java).</summary>
    public void ExtendFrom(int _)
    {
        var length = Length();

        if (length > 0)
        {
            var cosine = PoolMath.Divide(To.X - From.X, length);
            var sine = PoolMath.Divide(To.Y - From.Y, length);
            From.SetCoordinates(From.X - PoolMath.Multiply(length, cosine), From.Y - PoolMath.Multiply(length, sine));
        }
    }

    /// <summary>Java <c>extendY</c> (ignores its argument and moves <see cref="From"/>, as in Java).</summary>
    public void ExtendTo(int _)
    {
        var length = Length();

        if (length > 0)
        {
            var cosine = PoolMath.Divide(To.X - From.X, length);
            var sine = PoolMath.Divide(To.Y - From.Y, length);
            From.SetCoordinates(From.X + PoolMath.Multiply(length, cosine), From.Y + PoolMath.Multiply(length, sine));
        }
    }

    public bool IsNear() =>
        PoolMath.Multiply(_distanceToEnd, _distanceToEnd) <= PoolMath.Multiply(_lineLength, _lineLength) + PoolMath.Multiply(_distanceToStart, _distanceToStart)
        && PoolMath.Multiply(_distanceToStart, _distanceToStart) <= PoolMath.Multiply(_lineLength, _lineLength) + PoolMath.Multiply(_distanceToEnd, _distanceToEnd);

    /// <summary>Java <c>lenght</c>.</summary>
    public int Length() => From.Distance(To);

    public void SetCoordinates(int x1, int y1, int x2, int y2)
    {
        From.SetCoordinates(x1, y1);
        To.SetCoordinates(x2, y2);
    }

    public void SetCoordinates(YIPoint from, YIPoint to) => SetCoordinates(from.X, from.Y, to.X, to.Y);

    public override string ToString() => $"{From} - {To}";
}
