using System;
using System.Numerics;
using YPool.Original.Numerics;

namespace YPool.Original.Pool;

/// <summary>
/// A mutable fixed-point vector with a lazily computed cos/sin/length cache guarded by two dirty flags.
/// <para><b>The cache is part of the physics state.</b> Several operations deliberately leave it stale
/// (for example <see cref="Normalize"/> keeps the old angle cache, <see cref="Rotate"/> does not mark the
/// length dirty and <see cref="Negate2"/> keeps the length), and later steps read those stale values.
/// The golden traces check the cache after every tick, so it must stay exactly as it is.</para>
/// </summary>
[SnapshotState(Kind = 0)]
public partial class YIVector
{
    public Fixed X;
    public Fixed Y;

    protected Fixed CachedCos;
    protected Fixed CachedSin;
    protected Fixed CachedAbs;
    private bool _angleChanged;
    private bool _absChanged;

    public YIVector() : this(Fixed.Zero, Fixed.Zero)
    {
    }

    /// <summary>
    /// From pixels as floats. A factory, not a constructor: an int would convert to float silently and be scaled.
    /// </summary>
    public static YIVector FromFloats(float x, float y) => new(Fixed.FromFloat(x), Fixed.FromFloat(y));

    public YIVector(Fixed x, Fixed y) => Set(x, y);

    /// <summary>Vector from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public YIVector(YIPoint from, YIPoint to) => Set(to.X - from.X, to.Y - from.Y);

    /// <summary>The hidden cache, raw, for the golden-trace comparison (cos, sin, length, flags bit0=angle, bit1=abs).</summary>
    public (int Cos, int Sin, int Abs, int Flags) CacheState =>
        (CachedCos.Raw, CachedSin.Raw, CachedAbs.Raw, (_angleChanged ? 1 : 0) | (_absChanged ? 2 : 0));

    /// <summary>Cached length.</summary>
    public Fixed Abs()
    {
        if (_absChanged)
        {
            CachedAbs = ComputeAbs();
            _absChanged = false;
        }

        return CachedAbs;
    }

    protected Fixed ComputeAbs() => (Fixed)((Fixed64)X * X + (Fixed64)Y * Y).Sqrt();

    /// <summary>Scales by <paramref name="factor"/>, or normalises if the result would drop below unit length.</summary>
    public void AbsoluteMultiply(Fixed factor)
    {
        if (Abs() == Fixed.Zero || factor < Fixed.One / Abs())
        {
            Normalize();
        }
        else
        {
            X *= factor;
            Y *= factor;
        }

        _angleChanged = true;
        _absChanged = true;
    }

    /// <summary>Lengthens along the (cached) direction. Overridden by <see cref="Vel"/>.</summary>
    public virtual void Add(Fixed amount)
    {
        ComputeCosSin();
        X += CachedCos * amount;
        Y += CachedSin * amount;
        _angleChanged = true;
        _absChanged = true;
    }

    public void Add(YIVector vector)
    {
        X += vector.X;
        Y += vector.Y;
        _angleChanged = true;
        _absChanged = true;
    }

    /// <summary>Signed angle from this vector to <paramref name="other"/>, wrapped to (-π, π].</summary>
    public Fixed AngleFrom(YIVector other)
    {
        var ownAngle = PoolMath.Arctan(Y, X);
        var otherAngle = PoolMath.Arctan(other.Y, other.X);
        var difference = otherAngle - ownAngle;

        if (difference.Abs() > Fixed.Pi)
        {
            difference = difference > Fixed.Zero ? -(Fixed.Pi * 2 - difference) : Fixed.Pi * 2 - difference.Abs();
        }

        return difference;
    }

    protected void ComputeCosSin()
    {
        if (_angleChanged)
        {
            var length = Abs();

            if (length == Fixed.Zero)
            {
                CachedCos = Fixed.Zero;
                CachedSin = Fixed.Zero;
            }
            else
            {
                CachedCos = X / length;
                CachedSin = Y / length;
            }

            _angleChanged = false;
        }
    }

    /// <summary>Equal after dropping the low 8 bits of each component.</summary>
    public bool EqualsCoarse(YIVector vector) => X.Truncate8() == vector.X.Truncate8() && Y.Truncate8() == vector.Y.Truncate8();

    public virtual YIVector Copy() => new(X, Y);

    public void Multiply(Fixed factor)
    {
        X *= factor;
        Y *= factor;
        _angleChanged = true;
        _absChanged = true;
    }

    /// <summary>The dot product, in 64 bits.</summary>
    public Fixed64 Dot(YIVector vector) => (Fixed64)X * vector.X + (Fixed64)Y * vector.Y;

    public void Negate()
    {
        X = -X;
        Y = -Y;
        _angleChanged = true;
        _absChanged = true;
    }

    /// <summary>Negates without marking the (unchanged) length dirty.</summary>
    public void Negate2()
    {
        X = -X;
        Y = -Y;
        _angleChanged = true;
    }

    /// <summary>The directions are (nearly) opposite.</summary>
    public bool IsOpposite(YIVector vector)
    {
        ComputeCosSin();
        vector.ComputeCosSin();
        // The products are added in 32 bits, then compared in 64.
        Fixed64 dot = CachedCos * vector.CachedCos + CachedSin * vector.CachedSin;

        return WrappingMath.Abs((Fixed64.One + dot).Raw) < 1000L;
    }

    public bool IsNonZero => X != Fixed.Zero || Y != Fixed.Zero;

    /// <summary>
    /// <see cref="Abs"/> would return zero without computing anything: the length is cached, and it is zero. (The
    /// cached length is what counts: a stale one can be non-zero for a zero vector.)
    /// </summary>
    internal bool HasCachedZeroLength => !_absChanged && CachedAbs == Fixed.Zero;

    /// <summary>The squared length, in 64 bits.</summary>
    public Fixed64 Norm() => (Fixed64)X * X + (Fixed64)Y * Y;

    /// <summary>The directions are (nearly) the same.</summary>
    public bool IsSameDirection(YIVector vector)
    {
        ComputeCosSin();
        vector.ComputeCosSin();
        // The products are added in 32 bits, then compared in 64.
        Fixed64 dot = CachedCos * vector.CachedCos + CachedSin * vector.CachedSin;

        return WrappingMath.Abs((Fixed64.One - dot).Raw) < 1000L;
    }

    /// <summary>Projection of this vector onto the direction of <paramref name="vector"/>.</summary>
    public Fixed Projection(YIVector vector)
    {
        vector.ComputeCosSin();
        return X * vector.CachedCos + Y * vector.CachedSin;
    }

    /// <summary>Rotates by <paramref name="angle"/>. Marks only the angle dirty.</summary>
    public void Rotate(Fixed angle)
    {
        if (Abs() == Fixed.Zero)
        {
            return;
        }

        var cos = PoolMath.Cos(angle);
        var sin = PoolMath.Sin(angle);
        var x = X * cos - Y * sin;
        var y = X * sin + Y * cos;
        X = x;
        Y = y;
        _angleChanged = true;
    }

    public void Set(Fixed x, Fixed y)
    {
        X = x;
        Y = y;
        _angleChanged = true;
        _absChanged = true;
    }

    public void SetFrom(YIPoint point) => Set(point.X, point.Y);

    public void SetFrom(YIPoint from, YIPoint to) => Set(to.X - from.X, to.Y - from.Y);

    public void SetFrom(YIVector vector) => Set(vector.X, vector.Y);

    /// <summary>Copies this vector into <paramref name="target"/>.</summary>
    public YIVector CopyTo(YIVector target)
    {
        target.Set(X, Y);
        return target;
    }

    /// <summary>Writes this vector's unit direction into <paramref name="target"/>.</summary>
    public YIVector CopyDirectionTo(YIVector target)
    {
        ComputeCosSin();
        target.Set(CachedCos, CachedSin);

        return target;
    }

    /// <summary>Shortens by <paramref name="amount"/>, clamping at zero.</summary>
    public void Shorten(Fixed amount)
    {
        var length = Abs();

        if (length == Fixed.Zero)
        {
            Set(Fixed.Zero, Fixed.Zero);
            return;
        }

        var remaining = length - amount;

        if (remaining <= Fixed.Zero)
        {
            Set(Fixed.Zero, Fixed.Zero);
        }
        else
        {
            Normalize();
            Multiply(remaining);
        }

        _absChanged = true;
    }

    public void SubFrom(YIVector vector)
    {
        X -= vector.X;
        Y -= vector.Y;
        _angleChanged = true;
        _absChanged = true;
    }

    public YIPoint ToFixedPoint() => new(X, Y);

    public YVector ToFloatVector() => new(X.ToFloat(), Y.ToFloat());

    /// <summary>Replaces with the (cached) unit direction. Keeps the angle cache.</summary>
    public void Normalize()
    {
        ComputeCosSin();
        X = CachedCos;
        Y = CachedSin;
        _absChanged = true;
    }

    /// <summary>
    /// Turns to point along <paramref name="direction"/>, keeping the length: each component is rounded to the nearest
    /// 1/65536. (<see cref="Normalize"/> then <see cref="Multiply"/> by <see cref="Abs"/> loses up to 1/256 of a
    /// pixel each time.) A zero direction changes nothing.
    /// </summary>
    public void TurnTo(YIVector direction)
    {
        long directionX = direction.X.Raw;
        long directionY = direction.Y.Raw;
        long x = X.Raw;
        long y = Y.Raw;
        var directionSquared = directionX * directionX + directionY * directionY;

        if (directionSquared == 0L)
        {
            return;
        }

        // Both roots carry as many extra bits as fit (the sums shifted up to 62 bits), so a short direction or a slow
        // ball is as exact as a long or a fast one, and the products stay within 62 bits.
        var directionBits = SpareBits(directionSquared);
        var lengthSquared = x * x + y * y;
        var lengthBits = SpareBits(lengthSquared);
        var length = WrappingMath.IntegerRoot(lengthSquared << (2 * lengthBits));
        var root = WrappingMath.IntegerRoot(directionSquared << (2 * directionBits));
        Set(TurnedPart(directionX), TurnedPart(directionY));

        // The part of the length that goes along one axis: length * part / root, the extra bits taken off again.
        Fixed TurnedPart(long part) => Fixed.FromRaw((int)DivideToNearest(DivideToNearest((part << directionBits) * length, root), 1L << lengthBits));
    }

    /// <summary>How many bits a root gains if its square is shifted up to fill 62 bits (none for zero).</summary>
    private static int SpareBits(long square) => square == 0L ? 0 : Math.Max(0, (BitOperations.LeadingZeroCount((ulong)square) - 2) / 2);

    /// <summary>The whole number nearest the quotient (halves away from zero), <paramref name="divisor"/> above zero.</summary>
    private static long DivideToNearest(long dividend, long divisor) =>
        dividend >= 0L ? (dividend + divisor / 2L) / divisor : -((-dividend + divisor / 2L) / divisor);

    /// <summary>The unsigned angle between the two directions (the arc-cosine of the dot product).</summary>
    public Fixed AngleTo(YIVector other)
    {
        ComputeCosSin();
        other.ComputeCosSin();
        var dot = CachedCos * other.CachedCos + CachedSin * other.CachedSin;

        if (dot > Fixed.One)
        {
            dot = Fixed.One;
        }

        if (dot < -Fixed.One)
        {
            dot = -Fixed.One;
        }

        return PoolMath.Arctan(dot);
    }

    public override string ToString() => FormattableString.Invariant($"({X.ToFloat()} {Y.ToFloat()})");
}
