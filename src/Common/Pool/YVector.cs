using System;
using YPool.Common.Numerics;

namespace YPool.Common.Pool;

/// <summary>Port of <c>common.po.YVector</c>: float vector with the same lazy cos/sin/length cache as <see cref="YIVector"/>.</summary>
public sealed class YVector
{
    public float X;
    public float Y;
    private float _cos;
    private float _sin;
    private float _abs;
    private bool _angleChanged;
    private bool _absChanged;

    public YVector() : this(0f, 0f)
    {
    }

    public YVector(float x, float y)
    {
        _angleChanged = true;
        _absChanged = true;
        X = x;
        Y = y;
    }

    private void ComputeCosSin()
    {
        if (_angleChanged)
        {
            var length = Abs();

            if (length == 0f)
            {
                _cos = 0f;
                _sin = 0f;
            }
            else
            {
                _cos = X / length;
                _sin = Y / length;
            }

            _angleChanged = false;
        }
    }

    public float Abs()
    {
        if (_absChanged)
        {
            _abs = (float)Math.Sqrt(X * X + Y * Y);
            _absChanged = false;
        }

        return _abs;
    }

    public void Add(YVector vector)
    {
        X += vector.X;
        Y += vector.Y;
        _angleChanged = true;
    }

    public double Angle(YVector vector)
    {
        ComputeCosSin();
        vector.ComputeCosSin();
        var dot = _cos * vector._cos + _sin * vector._sin;

        if (dot > 1f)
        {
            dot = 1f;
        }

        if (dot < -1f)
        {
            dot = -1f;
        }

        return Math.Acos(dot);
    }

    /// <summary>Java <c>Dt</c>: projection onto the direction of <paramref name="vector"/>.</summary>
    public float Projection(YVector vector)
    {
        vector.ComputeCosSin();
        return X * vector._cos + Y * vector._sin;
    }

    public void Multiply(float factor)
    {
        X *= factor;
        Y *= factor;
        _angleChanged = true;
        _absChanged = true;
    }

    public void Negate()
    {
        X = -X;
        Y = -Y;
        _angleChanged = true;
    }

    public void Rotate(double angle)
    {
        if (Abs() == 0f)
        {
            return;
        }

        var cos = Math.Cos(angle);
        var sin = Math.Sin(angle);
        var x = (float)(X * cos - Y * sin);
        var y = (float)(X * sin + Y * cos);
        X = x;
        Y = y;
        _angleChanged = true;
    }

    /// <summary>Java <c>setAbs</c>: shorten by <paramref name="amount"/>, clamping at zero.</summary>
    public void Shorten(float amount)
    {
        var length = Abs();

        if (length == 0f)
        {
            SetCoordinates(0f, 0f);
            return;
        }

        var remaining = length - amount;

        if (remaining <= 0f)
        {
            SetCoordinates(0f, 0f);
        }
        else
        {
            Normalize();
            Multiply(remaining);
        }

        _absChanged = true;
    }

    public void SetCoordinates(float x, float y)
    {
        X = x;
        Y = y;
        _angleChanged = true;
        _absChanged = true;
    }

    public void SetCoordinates(YPoint from, YPoint to) => SetCoordinates(to.X - from.X, to.Y - from.Y);

    public YVector CopyTo(YVector target)
    {
        target.SetCoordinates(X, Y);
        return target;
    }

    public void Sub(YVector vector)
    {
        X -= vector.X;
        Y -= vector.Y;
        _angleChanged = true;
    }

    public YIPoint ToFixedPoint() => new(Fixed.FromFloat(X), Fixed.FromFloat(Y));

    public YIVector ToFixedVector() => new(Fixed.FromFloat(X), Fixed.FromFloat(Y));

    /// <summary>Java <c>tt</c>: signed angle from this vector to <paramref name="other"/> in (-π, π].</summary>
    public double AngleFrom(YVector other)
    {
        var ownAngle = Math.Atan2(Y, X);
        var otherAngle = Math.Atan2(other.Y, other.X);
        var difference = otherAngle - ownAngle;

        if (Math.Abs(difference) > 3.1415926535897931D)
        {
            difference = difference > 0.0D ? -(6.2831853071795862D - difference) : 6.2831853071795862D - Math.Abs(difference);
        }

        return difference;
    }

    public void Normalize()
    {
        ComputeCosSin();
        X = _cos;
        Y = _sin;
        _absChanged = true;
    }

    public override string ToString() => FormattableString.Invariant($"({X} {Y})");
}
