namespace YPool.Common.Pool.Kernel;

/// <summary>What friction does to a ball in a tick. The cue spin is part of the game's feel: this is exactly what it always was.</summary>
public static class Friction
{
    /// <summary>The most a velocity can be along either axis, in a tick: 64 px. No shot comes near it.</summary>
    public const int FastestVelocity = 0x400000;

    /// <summary>The most a roll can be along either axis, in a tick: 128 px.</summary>
    public const int FastestRoll = 0x800000;

    /// <summary>The most side spin: 128 px a tick.</summary>
    public const int MostSpin = 0x800000;

    private const int Linear = 19258;
    private const int Reduced = 7703;
    private const int Rotation = 806;
    private const int Side = 1964;
    private const int SpinTransfer = 19660;

    /// <summary>A slide longer than this (a minute) starts to roll. None ever is: the longest seen is a few hundred ticks.</summary>
    public const int LongestSlide = 4096;

    public static bool SoundVelocity(Vec velocity) =>
        velocity.X >= -FastestVelocity && velocity.X <= FastestVelocity && velocity.Y >= -FastestVelocity && velocity.Y <= FastestVelocity;

    /// <summary>What every ball's motion keeps to.</summary>
    public static bool Sound(Motion ball) =>
        SoundVelocity(ball.Velocity)
        && ball.Roll.X >= -FastestRoll && ball.Roll.X <= FastestRoll && ball.Roll.Y >= -FastestRoll && ball.Roll.Y <= FastestRoll
        && ball.Spin >= -MostSpin && ball.Spin <= MostSpin;

    /// <summary>What every ball's slide keeps to.</summary>
    public static bool SoundSlide(Slide slide) => slide.Ticks >= 0 && slide.Ticks <= LongestSlide && slide.NextMark >= 1 && slide.NextMark <= 2 * LongestSlide;

    /// <summary>Still going: moving, rolling on the spot or spinning.</summary>
    //@ requires Sound(ball)
    public static bool IsGoing(Motion ball) => !Vectors.IsZero(ball.Velocity) || Vectors.Length(ball.Roll) > 0 || ball.Spin != 0;

    /// <summary><paramref name="value"/>, kept to <paramref name="most"/> either way.</summary>
    //@ requires 0 <= most
    //@ ensures Within(result, most)
    //@ ensures Within(value, most) ==> result == value
    public static int Keep(int value, int most) => value > most ? most : value < -most ? -most : value;

    /// <summary>A velocity kept to the most there is.</summary>
    public static Vec KeptVelocity(Vec velocity) => new(Keep(velocity.X, FastestVelocity), Keep(velocity.Y, FastestVelocity));

    //@ ensures Sound(result)
    public static Motion Kept(Vec velocity, Vec roll, int spin, bool sliding) => new(
        KeptVelocity(velocity),
        new Vec(Keep(roll.X, FastestRoll), Keep(roll.Y, FastestRoll)),
        Keep(spin, MostSpin),
        sliding);

    /// <summary>The side spin, closer to none by <paramref name="amount"/>.</summary>
    //@ requires Within(spin, MostSpin) && 0 <= amount
    //@ ensures Size(result) <= Size(spin)
    public static int LessSpin(int spin, int amount) =>
        spin >= 0 ? (spin <= amount ? 0 : spin - amount) : (-spin <= amount ? 0 : spin + amount);

    /// <summary>One tick of friction.</summary>
    //@ requires Sound(ball) && SoundSlide(slide)
    //@ ensures Sound(result.0) && SoundSlide(result.1)
    public static (Motion Ball, Slide Slide) Tick(Motion ball, Slide slide)
    {
        var spin = LessSpin(ball.Spin, Side);

        if (!IsGoing(ball))
        {
            return (ball with { Spin = spin }, slide with { Ticks = 0, NextMark = 1 });
        }

        if (!ball.Sliding)
        {
            var slower = Vectors.Shorten(ball.Velocity, Rotation);

            return (Kept(slower, slower, spin, false), slide with { Ticks = 0, NextMark = 1 });
        }

        var next = SlideStep(ball.Velocity, ball.Roll, spin);
        var goneOn = ball.Velocity == slide.LastVelocity && ball.Roll == slide.LastRoll;
        var ticks = goneOn ? slide.Ticks : 0;
        var nextMark = goneOn ? slide.NextMark : 1;

        if (!next.Sliding)
        {
            return (next, slide with { Ticks = ticks, NextMark = nextMark });
        }

        // It has come back to where it was before, so it would go round for ever: it rolls.
        if (ticks > 0 && next.Velocity == slide.MarkVelocity && next.Roll == slide.MarkRoll)
        {
            var round = !Vectors.IsZero(next.Velocity) || !Vectors.IsZero(next.Roll);

            return (round ? next with { Roll = next.Velocity, Sliding = false } : next, new Slide(ticks, nextMark, next.Velocity, next.Roll, slide.MarkVelocity, slide.MarkRoll));
        }

        if (ticks >= LongestSlide)
        {
            return (next with { Roll = next.Velocity, Sliding = false }, slide with { Ticks = 0, NextMark = 1 });
        }

        ticks++;

        return ticks == nextMark && nextMark <= LongestSlide
            ? (next, new Slide(ticks, nextMark * 2, next.Velocity, next.Roll, next.Velocity, next.Roll))
            : (next, new Slide(ticks, nextMark, next.Velocity, next.Roll, slide.MarkVelocity, slide.MarkRoll));
    }

    /// <summary>A sliding ball's velocity and roll go towards each other.</summary>
    //@ requires Sound(Motion(velocity, roll, spin, true))
    //@ ensures Sound(result)
    public static Motion SlideStep(Vec velocity, Vec roll, int spin)
    {
        var opposite = Vectors.OppositeDirection(velocity, roll);
        var rollSpeed = Vectors.Length(roll);

        if (Vectors.SameDirection(velocity, roll) || opposite || rollSpeed == 0)
        {
            var (along, rollAlong) = opposite
                ? (Vectors.Shorten(velocity, Reduced), Vectors.Shorten(roll, Linear))
                : SlideAlong(velocity, roll, rollSpeed - Vectors.Length(velocity));

            return Kept(along, rollAlong, spin, along.X >> 8 != rollAlong.X >> 8 || along.Y >> 8 != rollAlong.Y >> 8);
        }

        var given = Traded(velocity);
        var taken = Traded(roll);
        var step = Vectors.Less(taken, given);

        // The trade would carry them past each other: they meet halfway, and the ball rolls (docs/divergences.md row 60).
        if (4 * Vectors.Norm(step) >= Vectors.Norm(Vectors.Less(velocity, roll)))
        {
            var middle = Vectors.Scale(Vectors.Add(velocity, roll), Fix.One / 2);

            return Kept(middle, middle, spin, false);
        }

        var turned = Vectors.Less(roll, step);

        return Vectors.SameDirection(turned, velocity)
            ? Kept(velocity, Vectors.Scale(Vectors.Direction(velocity), Vectors.Length(turned)), spin, true)
            : Kept(Vectors.Add(velocity, step), turned, spin, true);
    }

    /// <summary>Velocity and roll the same way: <paramref name="excess"/> is how much faster the roll is.</summary>
    //@ requires Sound(Motion(velocity, roll, 0, true)) && Within(excess, 0x1fff_ff00)
    //@ ensures Vectors.Bounded(result.0) && Vectors.Bounded(result.1)
    private static (Vec Velocity, Vec Roll) SlideAlong(Vec velocity, Vec roll, int excess)
    {
        if (excess < 0 && -excess <= Linear + Reduced)
        {
            var both = Vectors.Shorten(velocity, Linear);

            return (both, both);
        }

        if (excess < 0)
        {
            var slower = Vectors.Shorten(velocity, Reduced);

            return (slower, Lengthened(Vectors.IsZero(roll) ? Vectors.Direction(slower) : roll, Linear));
        }

        if (excess <= Linear + Reduced)
        {
            var both = Vectors.Shorten(velocity, Reduced);

            return (both, both);
        }

        return (Lengthened(velocity, Reduced), Vectors.Shorten(roll, Linear));
    }

    /// <summary>Longer by <paramref name="amount"/>, the same way.</summary>
    //@ requires Within(vector.X, FastestRoll) && Within(vector.Y, FastestRoll) && 0 <= amount <= Unit
    //@ ensures Within(result.X, FastestRoll + 2 * Unit) && Within(result.Y, FastestRoll + 2 * Unit)
    private static Vec Lengthened(Vec vector, int amount) => Vectors.Add(vector, Vectors.Scale(Vectors.Direction(vector), amount));

    /// <summary>What a sliding ball gives of its velocity, or takes of its roll, in a tick: at least a whole friction's worth.</summary>
    //@ requires Within(vector.X, FastestRoll) && Within(vector.Y, FastestRoll)
    //@ ensures Within(result.X, 2 * FastestRoll) && Within(result.Y, 2 * FastestRoll)
    private static Vec Traded(Vec vector)
    {
        var length = Vectors.Length(vector);
        var part = length == 0 || SpinTransfer < Fix.Over(Fix.One, length) ? Vectors.Over(vector, length) : Vectors.Scale(vector, SpinTransfer);

        return Vectors.Scale(part, Linear);
    }
}
