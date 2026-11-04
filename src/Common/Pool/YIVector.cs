using System;
using YPool.Common.Numerics;
namespace YPool.Common.Pool;

/// <summary>
/// Port of <c>common.po.YIVector</c>: a mutable 16.16 fixed-point vector with a lazily computed
/// cos/sin/length cache guarded by two dirty flags.
/// <para><b>The cache is part of the physics state.</b> Several operations deliberately leave it stale
/// (for example <see cref="Normalize"/> keeps the old angle cache, <see cref="Rotate"/> does not mark the
/// length dirty and <see cref="Negate2"/> keeps the length), and later steps read those stale values.
/// The golden traces check the cache after every tick, so it must stay exactly as in Java.</para>
/// </summary>
public class YIVector
{
    public int X;
    public int Y;

    // Java: protected int cos, sin, e; private boolean angleChanged, absChanged.
    protected int CachedCos;
    protected int CachedSin;
    protected int CachedAbs;
    private bool _angleChanged;
    private bool _absChanged;

    public YIVector() : this(0, 0)
    {
    }

    public YIVector(float x, float y) : this(PoolMath.FloatToFixed(x), PoolMath.FloatToFixed(y))
    {
    }

    public YIVector(int x, int y) => Set(x, y);

    /// <summary>Vector from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public YIVector(YIPoint from, YIPoint to) => Set(to.X - from.X, to.Y - from.Y);

    /// <summary>Exposes the hidden cache for golden-trace comparison (cos, sin, length, flags bit0=angle, bit1=abs).</summary>
    public (int Cos, int Sin, int Abs, int Flags) CacheState =>
        (CachedCos, CachedSin, CachedAbs, (_angleChanged ? 1 : 0) | (_absChanged ? 2 : 0));

    /// <summary>Cached length.</summary>
    public int Abs()
    {
        if (_absChanged)
        {
            CachedAbs = ComputeAbs();
            _absChanged = false;
        }

        return CachedAbs;
    }

    protected int ComputeAbs() => (int)PoolMath64.Sqrt(PoolMath64.Multiply(X, X) + PoolMath64.Multiply(Y, Y));

    /// <summary>Java <c>absMul</c>: scale by a factor, or normalise if the result would drop below unit length.</summary>
    public void AbsoluteMultiply(int factor)
    {
        if (Abs() == 0 || factor < PoolMath.Divide(PoolMath.One, Abs()))
        {
            Normalize();
        }
        else
        {
            X = PoolMath.Multiply(X, factor);
            Y = PoolMath.Multiply(Y, factor);
        }

        _angleChanged = true;
        _absChanged = true;
    }

    /// <summary>Java <c>add(int)</c>: lengthen along the (cached) direction. Overridden by <see cref="Vel"/>.</summary>
    public virtual void Add(int amount)
    {
        ComputeCosSin();
        X += PoolMath.Multiply(CachedCos, amount);
        Y += PoolMath.Multiply(CachedSin, amount);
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
    public int AngleFrom(YIVector other)
    {
        var ownAngle = PoolMath.Arctan(Y, X);
        var otherAngle = PoolMath.Arctan(other.Y, other.X);
        var difference = otherAngle - ownAngle;

        if (WrappingMath.Abs(difference) > PoolMath.Pi)
        {
            difference = difference > 0 ? -(PoolMath.Pi * 2 - difference) : PoolMath.Pi * 2 - WrappingMath.Abs(difference);
        }

        return difference;
    }

    protected void ComputeCosSin()
    {
        if (_angleChanged)
        {
            var length = Abs();

            if (length == 0)
            {
                CachedCos = 0;
                CachedSin = 0;
            }
            else
            {
                CachedCos = PoolMath.Divide(X, length);
                CachedSin = PoolMath.Divide(Y, length);
            }

            _angleChanged = false;
        }
    }

    /// <summary>Java <c>Ef</c>: equal after dropping the low 8 bits of each component.</summary>
    public bool EqualsCoarse(YIVector vector) =>
        PoolMath.Truncate8(X) == PoolMath.Truncate8(vector.X) && PoolMath.Truncate8(Y) == PoolMath.Truncate8(vector.Y);

    /// <summary>Java <c>je</c>.</summary>
    public virtual YIVector Copy() => new(X, Y);

    public void Multiply(int factor)
    {
        X = PoolMath.Multiply(X, factor);
        Y = PoolMath.Multiply(Y, factor);
        _angleChanged = true;
        _absChanged = true;
    }

    /// <summary>Java <c>mul(YIVector)</c>: dot product as a long.</summary>
    public long Dot(YIVector vector) => PoolMath64.Multiply(X, vector.X) + PoolMath64.Multiply(Y, vector.Y);

    public void Negate()
    {
        X = -X;
        Y = -Y;
        _angleChanged = true;
        _absChanged = true;
    }

    /// <summary>Java <c>neg2</c>: negate without marking the (unchanged) length dirty.</summary>
    public void Negate2()
    {
        X = -X;
        Y = -Y;
        _angleChanged = true;
    }

    /// <summary>Java <c>Nf</c>: directions are (nearly) opposite.</summary>
    public bool IsOpposite(YIVector vector)
    {
        ComputeCosSin();
        vector.ComputeCosSin();
        long dot = PoolMath.Multiply(CachedCos, vector.CachedCos) + PoolMath.Multiply(CachedSin, vector.CachedSin);

        return WrappingMath.Abs(PoolMath.One + dot) < 1000L;
    }

    public bool IsNonZero() => X != 0 || Y != 0;

    public long Norm() => PoolMath64.Multiply(X, X) + PoolMath64.Multiply(Y, Y);

    /// <summary>Java <c>Of</c>: directions are (nearly) the same.</summary>
    public bool IsSameDirection(YIVector vector)
    {
        ComputeCosSin();
        vector.ComputeCosSin();
        long dot = PoolMath.Multiply(CachedCos, vector.CachedCos) + PoolMath.Multiply(CachedSin, vector.CachedSin);

        return WrappingMath.Abs(PoolMath.One - dot) < 1000L;
    }

    /// <summary>Projection of this vector onto the direction of <paramref name="vector"/>.</summary>
    public int Projection(YIVector vector)
    {
        vector.ComputeCosSin();
        return PoolMath.Multiply(X, vector.CachedCos) + PoolMath.Multiply(Y, vector.CachedSin);
    }

    /// <summary>Rotate by <paramref name="angle"/>. Marks only the angle dirty, as in Java.</summary>
    public void Rotate(int angle)
    {
        if (Abs() == 0)
        {
            return;
        }

        var cos = PoolMath.Cos(angle);
        var sin = PoolMath.Sin(angle);
        var x = PoolMath.Multiply(X, cos) - PoolMath.Multiply(Y, sin);
        var y = PoolMath.Multiply(X, sin) + PoolMath.Multiply(Y, cos);
        X = x;
        Y = y;
        _angleChanged = true;
    }

    public void Set(int x, int y)
    {
        X = x;
        Y = y;
        _angleChanged = true;
        _absChanged = true;
    }

    public void SetFrom(YIPoint point) => Set(point.X, point.Y);

    public void SetFrom(YIPoint from, YIPoint to) => Set(to.X - from.X, to.Y - from.Y);

    public void SetFrom(YIVector vector) => Set(vector.X, vector.Y);

    /// <summary>Java <c>setTo</c>: copy this vector into <paramref name="target"/>.</summary>
    public YIVector CopyTo(YIVector target)
    {
        target.Set(X, Y);
        return target;
    }

    /// <summary>Java <c>setVersor</c>: write this vector's unit direction into <paramref name="target"/>.</summary>
    public YIVector CopyDirectionTo(YIVector target)
    {
        ComputeCosSin();
        target.Set(CachedCos, CachedSin);

        return target;
    }

    /// <summary>Java <c>sub(int)</c>: shorten by <paramref name="amount"/>, clamping at zero.</summary>
    public void Shorten(int amount)
    {
        var length = Abs();

        if (length == 0)
        {
            Set(0, 0);
            return;
        }

        var remaining = length - amount;

        if (remaining <= 0)
        {
            Set(0, 0);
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

    public YVector ToFloatVector() => new(PoolMath.FixedToFloat(X), PoolMath.FixedToFloat(Y));

    /// <summary>Java <c>versor</c>: replace with the (cached) unit direction. Keeps the angle cache.</summary>
    public void Normalize()
    {
        ComputeCosSin();
        X = CachedCos;
        Y = CachedSin;
        _absChanged = true;
    }

    /// <summary>Java <c>zf</c>: unsigned angle between the two directions (acos of the dot product).</summary>
    public int AngleTo(YIVector other)
    {
        ComputeCosSin();
        other.ComputeCosSin();
        var dot = PoolMath.Multiply(CachedCos, other.CachedCos) + PoolMath.Multiply(CachedSin, other.CachedSin);

        if (dot > PoolMath.One)
        {
            dot = PoolMath.One;
        }

        if (dot < -PoolMath.One)
        {
            dot = -PoolMath.One;
        }

        return PoolMath.Arctan(dot);
    }

    public override string ToString() => FormattableString.Invariant($"({PoolMath.FixedToFloat(X)} {PoolMath.FixedToFloat(Y)})");
}
