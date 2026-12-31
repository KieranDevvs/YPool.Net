using System;
using YPool.Common.Protocol.Wire;
using YPool.Original.Numerics;

namespace YPool.Original.Pool;

/// <summary>A mutable fixed-point point.</summary>
[SnapshotState(Kind = 2)]
public partial class YIPoint : IWireSerializable
{
    public Fixed X;
    public Fixed Y;

    public YIPoint() => SetCoordinates(Fixed.Zero, Fixed.Zero);

    /// <summary>
    /// From pixels as floats. A factory, not a constructor: an int would convert to float silently and be scaled.
    /// </summary>
    public static YIPoint FromFloats(float x, float y) => new(Fixed.FromFloat(x), Fixed.FromFloat(y));

    public YIPoint(Fixed x, Fixed y) => SetCoordinates(x, y);

    public YIPoint(YIPoint point) => SetCoordinates(point);

    public Fixed Abs() => Distance(Fixed.Zero, Fixed.Zero);

    public void Add(YIVector vector) => SetCoordinates(X + vector.X, Y + vector.Y);

    public Fixed Distance(Fixed x, Fixed y)
    {
        // The differences are taken in 32 bits (they wrap there) and squared in 64.
        Fixed64 deltaX = x - X;
        Fixed64 deltaY = y - Y;

        return (Fixed)(deltaX * deltaX + deltaY * deltaY).Sqrt();
    }

    public Fixed Distance(YIPoint point) => Distance(point.X, point.Y);

    public YIPoint NewCopy() => new(X, Y);

    public virtual void Read(IWireReader input)
    {
        X = Fixed.FromRaw(input.ReadInt());
        Y = Fixed.FromRaw(input.ReadInt());
    }

    public bool Same(Fixed x, Fixed y) => x == X && y == Y;

    public bool Same(YIPoint point) => point.X == X && point.Y == Y;

    public void SetCoordinates(Fixed x, Fixed y)
    {
        X = x;
        Y = y;
    }

    public void SetCoordinates(YIPoint point) => SetCoordinates(point.X, point.Y);

    /// <summary>As a floating-point point. (The original's two converters had each other's names.)</summary>
    public YPoint ToFloatPoint() => new(X.ToFloat(), Y.ToFloat());

    public YVector ToFloatVector() => new(X.ToFloat(), Y.ToFloat());

    public virtual void Write(IWireWriter output)
    {
        output.WriteInt(X.Raw);
        output.WriteInt(Y.Raw);
    }

    public override string ToString() => FormattableString.Invariant($"x,y=({X.ToFloat()},{Y.ToFloat()})");
}
