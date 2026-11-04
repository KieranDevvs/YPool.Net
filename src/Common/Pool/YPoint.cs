using System;
namespace YPool.Common.Pool;

/// <summary>Port of <c>common.po.YPoint</c>: float point (used by the client for drawing and aiming).</summary>
[SnapshotState(Kind = 7)]
public sealed partial class YPoint
{
    public float X;
    public float Y;

    public YPoint() => SetCoordinates(0f, 0f);

    public YPoint(float x, float y) => SetCoordinates(x, y);

    public YPoint(int x, int y) => SetCoordinates(x, y);

    public float Abs() => Distance(0f, 0f);

    public void Add(YVector vector) => SetCoordinates(X + vector.X, Y + vector.Y);

    public float Angle(YVector vector)
    {
        if (vector.X == 0f)
        {
            return X;
        }

        if (vector.Y == 0f)
        {
            return Y;
        }

        double slope = vector.Y / vector.X;
        var product = X * slope;
        var angle = Math.Atan(slope);

        return (float)(product * Math.Cos(angle));
    }

    public YIPoint Copy() => YIPoint.FromFloats(X, Y);

    public float Distance(float x, float y)
    {
        var deltaX = x - X;
        var deltaY = y - Y;

        return (float)Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
    }

    public float Distance(YPoint point) => Distance(point.X, point.Y);

    public void SetCoordinates(float x, float y)
    {
        X = x;
        Y = y;
    }

    public YPoint CopyTo(YPoint target)
    {
        target.X = X;
        target.Y = Y;

        return target;
    }

    public override string ToString() => FormattableString.Invariant($"x,y=({X},{Y})");
}
