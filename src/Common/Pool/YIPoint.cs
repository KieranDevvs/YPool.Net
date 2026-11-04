using System;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Pool;

/// <summary>Port of <c>common.po.YIPoint</c>: a mutable 16.16 fixed-point point (Java fields <c>a</c>, <c>b</c>).</summary>
public class YIPoint : IWireSerializable
{
    public int X;
    public int Y;

    public YIPoint() => SetCoordinates(0, 0);

    public YIPoint(float x, float y) => SetCoordinates(PoolMath.FloatToFixed(x), PoolMath.FloatToFixed(y));

    public YIPoint(int x, int y) => SetCoordinates(x, y);

    public YIPoint(YIPoint point) => SetCoordinates(point);

    public int Abs() => Distance(0, 0);

    public void Add(YIVector vector) => SetCoordinates(X + vector.X, Y + vector.Y);

    public int Distance(int x, int y)
    {
        long deltaX = x - X;
        long deltaY = y - Y;

        return (int)PoolMath64.Sqrt(PoolMath64.Multiply(deltaX, deltaX) + PoolMath64.Multiply(deltaY, deltaY));
    }

    public int Distance(YIPoint point) => Distance(point.X, point.Y);

    public YIPoint NewCopy() => new(X, Y);

    public virtual void Read(WireReader input)
    {
        X = input.ReadInt();
        Y = input.ReadInt();
    }

    public bool Same(int x, int y) => x == X && y == Y;

    public bool Same(YIPoint point) => point.X == X && point.Y == Y;

    public void SetCoordinates(int x, int y)
    {
        X = x;
        Y = y;
    }

    public void SetCoordinates(YIPoint point) => SetCoordinates(point.X, point.Y);

    /// <summary>Java <c>toYVector</c> (the Java names of these two converters are swapped).</summary>
    public YPoint ToFloatPoint() => new(PoolMath.FixedToFloat(X), PoolMath.FixedToFloat(Y));

    /// <summary>Java <c>toYPoint</c>.</summary>
    public YVector ToFloatVector() => new(PoolMath.FixedToFloat(X), PoolMath.FixedToFloat(Y));

    public virtual void Write(WireWriter output)
    {
        output.WriteInt(X);
        output.WriteInt(Y);
    }

    public override string ToString() => FormattableString.Invariant($"x,y=({PoolMath.FixedToFloat(X)},{PoolMath.FixedToFloat(Y)})");
}
