namespace YPool.Common.Pool.Kernel;

/// <summary>When two balls meet, as a fraction of a tick in 16.16.</summary>
public static class Contacts
{
    /// <summary>Not in this tick.</summary>
    public const int Never = 2 * Fix.One;

    /// <summary>Touching, or overlapping, and closing: they meet at the smallest time there is.</summary>
    public const int Now = 1;

    /// <summary>The most the speed of one ball seen from another can be along either axis, in a tick: 128 px.</summary>
    public const int FastestClosing = 2 * Friction.FastestVelocity;

    /// <summary>Two balls' radii, squared.</summary>
    private const long TouchingSquared = 400 << 16;

    /// <summary>
    /// Two balls more than 1/64 px into one another, by their distance squared: 20 x 2/64, in 16.16. If they are closing, however
    /// slowly, they meet at once.
    /// </summary>
    private const long Deep = 40960;

    /// <summary>Further apart than their speed and this, along either axis, two balls can't meet within the tick.</summary>
    private const int Near = 25 << 16;

    /// <summary>
    /// When two balls meet: <paramref name="apart"/> is where the one is seen from the other, and <paramref name="closing"/>
    /// its velocity seen from there. 1 to 65536, or <see cref="Never"/>.
    /// </summary>
    //@ requires Vectors.Bounded(apart) && Within(closing.X, FastestClosing) && Within(closing.Y, FastestClosing)
    //@ ensures (1 <= result && result <= Unit) || result == Never
    public static int TimeToBall(Vec apart, Vec closing)
    {
        if (Vectors.IsZero(closing) || Fix.Abs(apart.X) - Fix.Abs(closing.X) > Near || Fix.Abs(apart.Y) - Fix.Abs(closing.Y) > Near || !AreClosing(apart, closing))
        {
            return Never;
        }

        return Constant(apart) < -Deep ? Now : TimeToTouch(apart, closing);
    }

    /// <summary>Whether they are getting closer, exactly. Rounded, two balls that have just parted could seem to touch again.</summary>
    //@ requires Within(apart.X, 0x99_0000) && Within(apart.Y, 0x99_0000) && Within(closing.X, FastestClosing) && Within(closing.Y, FastestClosing)
    //@ ensures result <==> apart.X * closing.X + apart.Y * closing.Y < 0
    private static bool AreClosing(Vec apart, Vec closing) => Bounces.Going(closing, apart) < 0;

    /// <summary>When two balls that are closing, and no more than <see cref="Deep"/> into one another, touch.</summary>
    //@ requires Within(apart.X, 0x99_0000) && Within(apart.Y, 0x99_0000) && Within(closing.X, FastestClosing) && Within(closing.Y, FastestClosing)
    //@ ensures (1 <= result && result <= Unit) || result == Never
    private static int TimeToTouch(Vec apart, Vec closing)
    {
        var quadratic = Quadratic(closing);

        if (quadratic == 0)
        {
            return Never;
        }

        var half = HalfLinear(apart, closing);
        var constant = Constant(apart);
        var discriminant = Discriminant(quadratic, half, constant);

        if (discriminant < 0)
        {
            return Never;
        }

        var time = (-2 * half - Fix.Root(discriminant)) * Fix.One / (2 * quadratic);

        if (half < 0 && time <= 0 && (constant <= 0 || time == 0))
        {
            return Now;
        }

        return time <= 0 || time > Fix.One ? Never : (int)time;
    }

    //@ requires Within(closing.X, FastestClosing) && Within(closing.Y, FastestClosing)
    //@ ensures 0 <= result <= 0x8000_0000
    //@ reveal Fix.Times64()
    //@ by TimesWithin(closing.X, closing.X, FastestClosing, FastestClosing, 0x4000_0000)
    //@ by TimesWithin(closing.Y, closing.Y, FastestClosing, FastestClosing, 0x4000_0000)
    private static long Quadratic(Vec closing) => Vectors.Norm(closing);

    //@ requires Within(apart.X, 0x99_0000) && Within(apart.Y, 0x99_0000) && Within(closing.X, FastestClosing) && Within(closing.Y, FastestClosing)
    //@ ensures Within(result, 0x9900_0000)
    //@ reveal Fix.Times64()
    //@ by TimesWithin(apart.X, closing.X, 0x99_0000, FastestClosing, 0x4c80_0000)
    //@ by TimesWithin(apart.Y, closing.Y, 0x99_0000, FastestClosing, 0x4c80_0000)
    private static long HalfLinear(Vec apart, Vec closing) => Vectors.Dot(apart, closing);

    //@ requires Within(apart.X, 0x99_0000) && Within(apart.Y, 0x99_0000)
    //@ ensures -TouchingSquared <= result <= 0xb6e2_0000
    //@ reveal Fix.Times64()
    //@ by TimesWithin(apart.X, apart.X, 0x99_0000, 0x99_0000, 0x5b71_0000)
    //@ by TimesWithin(apart.Y, apart.Y, 0x99_0000, 0x99_0000, 0x5b71_0000)
    private static long Constant(Vec apart) => Vectors.Norm(apart) - TouchingSquared;

    /// <summary>The square of twice <paramref name="half"/>, less four times the others' product.</summary>
    //@ requires 0 <= quadratic <= 0x8000_0000 && Within(half, 0x9900_0000) && -TouchingSquared <= constant <= 0xb6e2_0000
    //@ ensures result == 2 * half * (2 * half) / Unit - 4 * (quadratic * constant / Unit)
    //@ by ProductWithin(half, half, 0x9900_0000, 0x9900_0000)
    //@ by ProductWithin(quadratic, constant, 0x8000_0000, 0xb6e2_0000)
    //@ by FourTimes(half * half)
    private static long Discriminant(long quadratic, long half, long constant) => (half * half >> 14) - 4 * (quadratic * constant >> 16);
}
