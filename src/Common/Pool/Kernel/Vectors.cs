namespace YPool.Common.Pool.Kernel;

/// <summary>
/// What <c>YIVector</c> does, without its hidden length and angle: those only ever saved work, but for the turn of a cushion
/// bounce, which goes by the length from before it (<see cref="ShortenFrom"/>).
/// </summary>
public static class Vectors
{
    /// <summary>No component past 8192 px: what every length needs.</summary>
    public static bool Bounded(Vec vector) => vector.X >= -0x2000_0000 && vector.X <= 0x2000_0000 && vector.Y >= -0x2000_0000 && vector.Y <= 0x2000_0000;

    public static bool IsZero(Vec vector) => vector.X == 0 && vector.Y == 0;

    /// <summary>The squared length.</summary>
    //@ requires Bounded(vector)
    //@ ensures 0 <= result <= 0x8000_0000_0000
    public static long Norm(Vec vector) => Fix.Times64(vector.X, vector.X) + Fix.Times64(vector.Y, vector.Y);

    /// <summary>The length, to 1/256 (0 for a vector of under 1/256).</summary>
    //@ requires Bounded(vector)
    //@ ensures 0 <= result <= 0x1fff_ff00
    //@ ensures Size(vector.X) <= result + 256 && Size(vector.Y) <= result + 256
    //@ ensures result == 0 || result >= 256
    //@ ensures result <= Size(vector.X) + Size(vector.Y)
    //@ reveal Fix.Times64()
    //@ by LengthReaches(vector.X, vector.Y, Fix.Root(Norm(vector)))
    public static int Length(Vec vector) => Fix.Root(Norm(vector));

    //@ requires Bounded(vector) && Bounded(other)
    //@ ensures Within(result, 0x8000_0000_0000)
    public static long Dot(Vec vector, Vec other) => Fix.Times64(vector.X, other.X) + Fix.Times64(vector.Y, other.Y);

    /// <summary>The unit vector along <paramref name="vector"/>, by a length of <paramref name="length"/> (zero if that is zero).</summary>
    public static Vec Over(Vec vector, int length) => length == 0 ? new Vec(0, 0) : new Vec(Fix.Over(vector.X, length), Fix.Over(vector.Y, length));

    /// <summary>The unit vector along <paramref name="vector"/>. (A very short one's rounded length can make it as long as 2.)</summary>
    //@ requires Bounded(vector)
    //@ ensures Within(result.X, 2 * Unit) && Within(result.Y, 2 * Unit)
    public static Vec Direction(Vec vector) => Over(vector, Length(vector));

    //@ requires Fits(vector.X, factor) && Fits(vector.Y, factor)
    public static Vec Scale(Vec vector, int factor) => new(Fix.Times(vector.X, factor), Fix.Times(vector.Y, factor));

    //@ requires Bounded(vector) && Bounded(other)
    public static Vec Add(Vec vector, Vec other) => new(vector.X + other.X, vector.Y + other.Y);

    //@ requires Bounded(vector) && Bounded(other)
    public static Vec Less(Vec vector, Vec other) => new(vector.X - other.X, vector.Y - other.Y);

    //@ requires Bounded(vector)
    public static Vec Back(Vec vector) => new(-vector.X, -vector.Y);

    /// <summary><paramref name="vector"/> shortened by <paramref name="amount"/>, or zero if it isn't that long.</summary>
    //@ requires Bounded(vector) && 0 <= amount
    public static Vec Shorten(Vec vector, int amount) => ShortenFrom(vector, Length(vector), amount);

    /// <summary>
    /// As <see cref="Shorten"/>, by a length of <paramref name="length"/>: a cushion bounce turns the velocity, then
    /// shortens it by the length it had before the turn.
    /// </summary>
    //@ requires Bounded(vector) && 0 <= length <= 0x1fff_ff00 && 0 <= amount
    //@ requires length == 0 || (Size(vector.X) <= 2 * length && Size(vector.Y) <= 2 * length) || (length <= 0x80_0000 && Size(vector.X) <= 4 * length && Size(vector.Y) <= 4 * length)
    //@ ensures length <= 0x80_0000 ==> Within(result.X, 4 * length) && Within(result.Y, 4 * length)
    public static Vec ShortenFrom(Vec vector, int length, int amount) => length <= amount ? new Vec(0, 0) : Scale(Over(vector, length), length - amount);

    /// <summary>The length of <paramref name="vector"/> along the direction of <paramref name="other"/>.</summary>
    //@ requires Within(vector.X, 0x1000_0000) && Within(vector.Y, 0x1000_0000) && Bounded(other)
    public static int Along(Vec vector, Vec other)
    {
        var direction = Direction(other);

        return Fix.Times(vector.X, direction.X) + Fix.Times(vector.Y, direction.Y);
    }

    /// <summary>The cosine of the angle between the two (0 if either is zero).</summary>
    //@ requires Bounded(vector) && Bounded(other)
    //@ ensures Within(result, 8 * Unit)
    public static int Cosine(Vec vector, Vec other)
    {
        var first = Direction(vector);
        var second = Direction(other);

        return Fix.Times(first.X, second.X) + Fix.Times(first.Y, second.Y);
    }

    /// <summary>Whether the directions are the same, to about 10 degrees.</summary>
    //@ requires Bounded(vector) && Bounded(other)
    public static bool SameDirection(Vec vector, Vec other) => Fix.Abs(Fix.One - Cosine(vector, other)) < 1000;

    /// <summary>Whether the directions are opposite, to about 10 degrees.</summary>
    //@ requires Bounded(vector) && Bounded(other)
    public static bool OppositeDirection(Vec vector, Vec other) => Fix.Abs(Fix.One + Cosine(vector, other)) < 1000;
}
