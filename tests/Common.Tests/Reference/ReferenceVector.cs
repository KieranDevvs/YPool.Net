using System;

namespace YPool.Common.Tests.Reference;

/// <summary>
/// A vector in double precision, with the operations of the engine's <c>YIVector</c> the physics uses, as values.
/// <para>The engine's vector caches its direction and length, and some operations leave the cache stale on purpose
/// (<c>Normalize</c> keeps the direction, <c>Rotate</c> and <c>Negate2</c> keep the length). In exact arithmetic
/// every one of those stale values equals the fresh one (a unit vector has its vector's direction, a rotated or
/// negated vector its length), so here they are always computed fresh: what the cache changes in the engine is its
/// rounding, not the model.</para>
/// </summary>
public readonly record struct ReferenceVector(double X, double Y)
{
    /// <summary>How near 1 the cosine of two directions must be for them to be the same (or opposite): 1000/65536.</summary>
    private const double DirectionTolerance = 1000.0 / 65536;

    public static ReferenceVector Zero => default;

    public double Length => Math.Sqrt(X * X + Y * Y);

    /// <summary>The squared length (the engine's <c>Norm</c>).</summary>
    public double Norm => X * X + Y * Y;

    public bool IsNonZero => X != 0 || Y != 0;

    /// <summary>The unit direction (zero for a zero vector, as the engine's cosine and sine are then).</summary>
    public ReferenceVector Unit
    {
        get
        {
            var length = Length;

            return length == 0 ? Zero : new ReferenceVector(X / length, Y / length);
        }
    }

    public static ReferenceVector operator +(ReferenceVector left, ReferenceVector right) => new(left.X + right.X, left.Y + right.Y);

    public static ReferenceVector operator -(ReferenceVector left, ReferenceVector right) => new(left.X - right.X, left.Y - right.Y);

    public static ReferenceVector operator -(ReferenceVector value) => new(-value.X, -value.Y);

    public static ReferenceVector operator *(ReferenceVector value, double factor) => new(value.X * factor, value.Y * factor);

    public double Dot(ReferenceVector other) => X * other.X + Y * other.Y;

    /// <summary>This vector's component along <paramref name="other"/>'s direction (zero if that is zero).</summary>
    public double Projection(ReferenceVector other) => Dot(other.Unit);

    /// <summary>Shorter by <paramref name="amount"/>, zero if that leaves nothing (<c>YIVector.Shorten</c>).</summary>
    public ReferenceVector Shortened(double amount)
    {
        var length = Length;

        if (length == 0)
        {
            return Zero;
        }

        var remaining = length - amount;

        return remaining <= 0 ? Zero : this * (remaining / length);
    }

    /// <summary>Longer by <paramref name="amount"/> along its direction; a zero vector stays zero (<c>YIVector.Add(Fixed)</c>).</summary>
    public ReferenceVector Lengthened(double amount) => this + Unit * amount;

    /// <summary>
    /// Scaled by <paramref name="factor"/>, or the unit direction if the result would be shorter than 1
    /// (<c>YIVector.AbsoluteMultiply</c>: the model's rule, odd as it is).
    /// </summary>
    public ReferenceVector AbsoluteMultiplied(double factor)
    {
        var length = Length;

        return length == 0 || factor < 1 / length ? Unit : this * factor;
    }

    /// <summary>Turned by <paramref name="angle"/> radians; a zero vector stays as it is.</summary>
    public ReferenceVector Rotated(double angle)
    {
        if (Length == 0)
        {
            return this;
        }

        var cos = Math.Cos(angle);
        var sin = Math.Sin(angle);

        return new ReferenceVector(X * cos - Y * sin, X * sin + Y * cos);
    }

    /// <summary>The signed angle from this vector to <paramref name="other"/>, wrapped to (-π, π] (<c>YIVector.AngleFrom</c>).</summary>
    public double AngleFrom(ReferenceVector other)
    {
        var difference = Math.Atan2(other.Y, other.X) - Math.Atan2(Y, X);

        if (Math.Abs(difference) > Math.PI)
        {
            difference = difference > 0 ? -(Math.PI * 2 - difference) : Math.PI * 2 - Math.Abs(difference);
        }

        return difference;
    }

    /// <summary>The directions are (nearly) the same: their cosine is within 1000/65536 of 1.</summary>
    public bool IsSameDirection(ReferenceVector other) => Math.Abs(1 - Unit.Dot(other.Unit)) < DirectionTolerance;

    /// <summary>The directions are (nearly) opposite: their cosine is within 1000/65536 of -1.</summary>
    public bool IsOpposite(ReferenceVector other) => Math.Abs(1 + Unit.Dot(other.Unit)) < DirectionTolerance;

    /// <summary>
    /// Equal on the 1/256 pixel grid (<c>YIVector.EqualsCoarse</c> drops each component's low 8 bits): a model
    /// threshold, kept as it is, grid lines and all.
    /// </summary>
    public bool EqualsCoarse(ReferenceVector other) =>
        Math.Floor(X * 256) == Math.Floor(other.X * 256) && Math.Floor(Y * 256) == Math.Floor(other.Y * 256);
}
