namespace YPool.Common.Pool.Kernel;

/// <summary>
/// What a ball does off another ball and off a cushion. The cue spin and the break's extra power are part of the game's
/// feel, and a cushion turns a ball by the game's own lookup tables: all of it is exactly what it always was.
/// </summary>
public static class Bounces
{
    private const int KeptByBall = 55536;
    private const int Half = 0x8000;
    private const int Tenth = 6553;
    private const int Quarter = 0x4000;
    private const int RollLoss = 0x60000;
    private const int SpinGiven = 0x80000;

    /// <summary>Where the break's extra power acts: within 40 px of here, for balls 0 to 10.</summary>
    private const int BoostX = 431 << 16;
    private const int BoostY = 172 << 16;

    /// <summary>The cosine at and under which a contact has turned a ball by more than an eighth of a turn, by the game's table.</summary>
    private const int EighthTurn = 46464;

    /// <summary>The first contact of a break sets the extra power, by the speed of the ball that moves.</summary>
    //@ requires Within(velocity.X, Friction.FastestVelocity) && Within(velocity.Y, Friction.FastestVelocity)
    //@ ensures 0 <= result <= 3 * Unit
    public static int BoostFor(Vec velocity)
    {
        var speed = Fix.Whole(Vectors.Length(velocity));

        return speed > 5 ? Fix.One + (speed - 5) * 579 : Fix.One;
    }

    /// <summary>
    /// A ball after touching another, <paramref name="toOther"/> away and going at <paramref name="otherVelocity"/>.
    /// </summary>
    //@ requires Friction.Sound(ball) && Within(otherVelocity.X, Friction.FastestVelocity) && Within(otherVelocity.Y, Friction.FastestVelocity)
    //@ requires Vectors.Bounded(toOther) && 0 <= factor <= 3 * Unit
    //@ ensures Friction.Sound(result)
    public static Motion OffBall(Motion ball, Vec toOther, Vec otherVelocity, bool boosted, int factor)
    {
        var direction = Vectors.Direction(toOther);
        var push = Vectors.Scale(direction, (int)(Vectors.Dot(ball.Velocity, direction) - Vectors.Dot(otherVelocity, direction)));
        var velocity = Friction.KeptVelocity(Vectors.Less(ball.Velocity, push));

        if (boosted && (Vectors.Norm(ball.Velocity) < 5 || Vectors.Cosine(ball.Velocity, velocity) <= EighthTurn))
        {
            velocity = Friction.KeptVelocity(Vectors.Scale(velocity, Vectors.Norm(velocity) >= Fix.One ? factor : factor * SlowPart(velocity)));
        }

        var impulse = Fix.Abs(Vectors.Along(velocity, push));
        var normal = Vectors.Direction(Vectors.Direction(push));
        var rollLoss = Vectors.Along(Vectors.Scale(normal, Fix.Times(impulse, Half)), ball.Roll);
        var roll = rollLoss > 0 ? Vectors.Shorten(ball.Roll, rollLoss) : ball.Roll;
        var spin = Friction.LessSpin(ball.Spin, Fix.Times(Tenth, impulse));
        velocity = Vectors.Scale(velocity, KeptByBall);

        return Vectors.Norm(velocity) < 5
            ? Friction.Kept(new Vec(0, 0), new Vec(0, 0), spin, ball.Sliding)
            : Friction.Kept(velocity, roll, spin, ball.Sliding);
    }

    /// <summary>
    /// Two balls after touching, <paramref name="second"/> lying <paramref name="apart"/> from <paramref name="first"/>. Rounding can
    /// leave them closing by a hair still. That is taken off, as one touch is one collision, unless the break's extra power
    /// drives them together again.
    /// </summary>
    //@ requires Friction.Sound(first) && Friction.Sound(second) && Within(apart.X, 0x200_0000) && Within(apart.Y, 0x200_0000) && !Vectors.IsZero(apart)
    //@ requires 0 <= factor <= 3 * Unit
    //@ ensures Friction.Sound(result.0) && Friction.Sound(result.1)
    //@ ensures !boostA && !boostB ==> Going(Vectors.Less(result.0.Velocity, result.1.Velocity), apart) <= 0
    public static (Motion A, Motion B) Pair(Motion first, Motion second, Vec apart, bool boostA, bool boostB, int factor)
    {
        var offA = OffBall(first, apart, second.Velocity, boostA, factor);
        var offB = OffBall(second, Vectors.Back(apart), first.Velocity, boostB, factor);

        if (boostA || boostB)
        {
            return (offA, offB);
        }

        var (velocityA, velocityB) = Parted(offA.Velocity, offB.Velocity, apart);

        return (offA with { Velocity = velocityA }, offB with { Velocity = velocityB });
    }

    /// <summary>
    /// Two velocities, with the least taken off the first to stop the two closing, or off the second if the first is none.
    /// </summary>
    //@ requires Friction.SoundVelocity(first) && Friction.SoundVelocity(second) && Within(apart.X, 0x200_0000) && Within(apart.Y, 0x200_0000) && !Vectors.IsZero(apart)
    //@ ensures Friction.SoundVelocity(result.0) && Friction.SoundVelocity(result.1)
    //@ ensures Going(Vectors.Less(result.0, result.1), apart) <= 0
    //@ ensures Going(Vectors.Less(first, second), apart) <= 0 ==> result == (first, second)
    public static (Vec A, Vec B) Parted(Vec first, Vec second, Vec apart)
    {
        var closing = Going(Vectors.Less(first, second), apart);

        if (closing <= 0)
        {
            return (first, second);
        }

        //@ by Difference(first.X, second.X, apart.X)
        //@ by Difference(first.Y, second.Y, apart.Y)
        //@ assert Going(Vectors.Less(Vec(0, 0), Vec(0, 0)), apart) == 0
        if (Vectors.IsZero(first))
        {
            var held = Held(second, Vectors.Back(apart), closing);

            //@ by Difference(first.X, held.X, apart.X)
            //@ by Difference(first.Y, held.Y, apart.Y)
            return Friction.SoundVelocity(held) ? (first, held) : (first, first);
        }

        var slowed = Held(first, apart, closing);

        //@ by Difference(slowed.X, second.X, apart.X)
        //@ by Difference(slowed.Y, second.Y, apart.Y)
        return Friction.SoundVelocity(slowed) ? (slowed, second) : (new Vec(0, 0), new Vec(0, 0));
    }

    /// <summary>A ball of under a pixel a tick gets the break's extra power up to five times over, the slower the more.</summary>
    //@ requires Within(velocity.X, Friction.FastestVelocity) && Within(velocity.Y, Friction.FastestVelocity)
    //@ ensures 0 <= result <= 5
    private static int SlowPart(Vec velocity)
    {
        var fifths = Fix.Whole(Vectors.Length(velocity) * 5);

        return fifths >= 5 ? 0 : 5 - fifths;
    }

    /// <summary>Whether the break's extra power acts on this ball here.</summary>
    //@ requires Within(place.X, 0x1000_0000) && Within(place.Y, 0x1000_0000)
    public static bool InBoost(int number, Vec place) => number < 11 && Vectors.Length(Vectors.Less(new Vec(BoostX, BoostY), place)) < 40 << 16;

    /// <summary>
    /// A ball after hitting a cushion whose unit normal, towards the table, is <paramref name="normal"/>, and in whole steps
    /// <paramref name="facing"/>.
    /// </summary>
    //@ requires Friction.Sound(ball) && Within(normal.X, Unit) && Within(normal.Y, Unit) && Within(facing.X, Unit) && Within(facing.Y, Unit) && !Vectors.IsZero(facing)
    //@ ensures Friction.Sound(result)
    //@ ensures Going(result.Velocity, facing) >= 0
    public static Motion OffCushion(Motion ball, Vec normal, Vec facing)
    {
        var speed = Fix.Abs(Fix.Times(ball.Velocity.X, normal.X) + Fix.Times(ball.Velocity.Y, normal.Y));

        //@ reveal Fix.Times()
        //@ by TimesWithin(speed, RollLoss, 0x80_0000, RollLoss, 0x300_0000)
        var rollLoss = Vectors.IsZero(ball.Roll) ? 0 : Fix.Abs(Vectors.Along(Vectors.Scale(normal, Fix.Times(speed, RollLoss)), ball.Roll));
        var given = Friction.Keep(ball.Spin, Fix.Times(SpinGiven, speed));
        var turned = TurnedBack(ball.Velocity, normal, Fix.Times(speed, Quarter));
        var spun = given == 0 ? turned : Vectors.Add(turned, Vectors.Scale(AlongCushion(normal), given));

        var velocity = NotInto(Friction.KeptVelocity(Reversed(spun, normal)), facing);

        return Friction.Kept(velocity, rollLoss > 0 ? Vectors.Shorten(ball.Roll, rollLoss) : ball.Roll, ball.Spin - given, true);
    }

    /// <summary>The velocity thrown back by the cushion, slower by <paramref name="loss"/>.</summary>
    //@ requires Within(velocity.X, Friction.FastestVelocity) && Within(velocity.Y, Friction.FastestVelocity)
    //@ requires Within(normal.X, Unit) && Within(normal.Y, Unit) && 0 <= loss
    //@ ensures Within(result.X, 0x200_0000) && Within(result.Y, 0x200_0000)
    private static Vec TurnedBack(Vec velocity, Vec normal, int loss)
    {
        var length = Vectors.Length(velocity);

        return length == 0
            ? new Vec(0, 0)
            : Vectors.ShortenFrom(Vectors.Back(Angles.Turned(velocity, 2 * Angles.Between(velocity, normal))), length, loss);
    }

    /// <summary>The way a ball's side spin throws it along a cushion.</summary>
    //@ requires Within(normal.X, Unit) && Within(normal.Y, Unit)
    //@ ensures Within(result.X, 2 * Unit) && Within(result.Y, 2 * Unit)
    private static Vec AlongCushion(Vec normal) => Vectors.Direction(Angles.Turned(normal, -Angles.HalfPi));

    /// <summary>
    /// Moving all but along the cushion, the turn through nearly a right angle can round back, leaving the ball still heading
    /// into the cushion: then its speed into it is reversed (docs/divergences.md row 55).
    /// </summary>
    //@ requires Within(velocity.X, 0x400_0000) && Within(velocity.Y, 0x400_0000) && Within(normal.X, Unit) && Within(normal.Y, Unit)
    private static Vec Reversed(Vec velocity, Vec normal)
    {
        var into = -Vectors.Dot(velocity, normal);

        return into > 0 ? Vectors.Add(velocity, Vectors.Scale(normal, 2 * (int)into)) : velocity;
    }

    /// <summary>What the rounding leaves of its speed into the cushion, a few 65536ths of a pixel a tick, taken off.</summary>
    //@ requires Friction.SoundVelocity(velocity) && Within(facing.X, Unit) && Within(facing.Y, Unit) && !Vectors.IsZero(facing)
    //@ ensures Friction.SoundVelocity(result) && Going(result, facing) >= 0
    //@ ensures Going(velocity, facing) >= 0 ==> result == velocity
    private static Vec NotInto(Vec velocity, Vec facing)
    {
        var along = Going(velocity, facing);

        if (along >= 0)
        {
            return velocity;
        }

        //@ by Difference(0, velocity.X, facing.X)
        //@ by Difference(0, velocity.Y, facing.Y)
        var held = Held(velocity, Vectors.Back(facing), -along);

        //@ by Difference(0, held.X, facing.X)
        //@ by Difference(0, held.Y, facing.Y)
        //@ assert Going(held, facing) >= 0
        //@ assert Going(Vec(0, 0), facing) == 0
        return Safe(held);
    }

    /// <summary>How far <paramref name="vector"/> goes along <paramref name="other"/>, exactly: their product, not rounded.</summary>
    //@ opaque
    //@ requires Within(vector.X, 0x100_0000) && Within(vector.Y, 0x100_0000) && Within(other.X, 0x200_0000) && Within(other.Y, 0x200_0000)
    //@ ensures result == vector.X * other.X + vector.Y * other.Y
    //@ ensures Within(vector.X, 0x80_0000) && Within(vector.Y, 0x80_0000) ==> Within(result, 0x80_0000 * Span(other))
    //@ by Capped(vector.X, other.X, 0x80_0000)
    //@ by Capped(vector.Y, other.Y, 0x80_0000)
    //@ by Capped(vector.X, other.X, 0x100_0000)
    //@ by Capped(vector.Y, other.Y, 0x100_0000)
    public static long Going(Vec vector, Vec other) => (long)vector.X * other.X + (long)vector.Y * other.Y;

    //@ requires Within(vector.X, 0x200_0000) && Within(vector.Y, 0x200_0000)
    //@ ensures result == Size(vector.X) + Size(vector.Y)
    private static int Span(Vec vector) => Fix.Abs(vector.X) + Fix.Abs(vector.Y);

    /// <summary>
    /// <paramref name="velocity"/> with the least taken off it to lower how far it goes along <paramref name="way"/> by
    /// <paramref name="excess"/>.
    /// </summary>
    //@ requires Friction.SoundVelocity(velocity) && Within(way.X, 0x200_0000) && Within(way.Y, 0x200_0000) && Span(way) > 0
    //@ requires 0 < excess <= 0x80_0000 * Span(way)
    //@ ensures Within(result.X, 0x100_0000) && Within(result.Y, 0x100_0000)
    //@ ensures velocity.X * way.X + velocity.Y * way.Y - excess >= result.X * way.X + result.Y * way.Y
    //@ by HairsAreEnough(excess, Span(way), 0x80_0000)
    //@ by HeldBack(velocity.X, way.X, (excess + Span(way) - 1) / Span(way))
    //@ by HeldBack(velocity.Y, way.Y, (excess + Span(way) - 1) / Span(way))
    //@ by Spread((excess + Span(way) - 1) / Span(way), Size(way.X), Size(way.Y))
    private static Vec Held(Vec velocity, Vec way, long excess)
    {
        var hairs = (int)((excess + Span(way) - 1) / Span(way));

        return new Vec(velocity.X - hairs * Way(way.X), velocity.Y - hairs * Way(way.Y));
    }

    /// <summary>Held at the most speed there is, a ball a hair over it would be stopped. None ever is.</summary>
    //@ ensures Friction.SoundVelocity(result) && (result == velocity || result == Vec(0, 0))
    private static Vec Safe(Vec velocity) => Friction.SoundVelocity(velocity) ? velocity : new Vec(0, 0);

    private static int Way(int value) => value > 0 ? 1 : value < 0 ? -1 : 0;
}
