namespace YPool.Common.Pool.Kernel;

/// <summary>
/// What the cue gives a ball. The spin is part of the game's feel, not real physics: it puts on up to about twice as much roll as
/// speed, more than a real cue can. It is exactly what it always was.
/// </summary>
public static class Strike
{
    /// <summary>A ball's radius.</summary>
    private const int Radius = 10 << 16;

    /// <summary>The longest pull there can be, from the ball's edge: 120 px, or 1.4 times as far from its centre for a break, and a margin.</summary>
    public const int LongestPull = 176 << 16;

    /// <summary>What turns a pull into speed: 30, a thousandth and 0.157, as the game's 16.16 has them; and 0.157 times the radius.</summary>
    private const long Force = 30;
    private const long Thousandth = 65;
    private const int Stick = 10289;
    private const int StickByRadius = 102890;

    /// <summary>What turns it into spin: 2.5.</summary>
    private const long SpinForce = 163840;

    /// <summary>The full pull, 120 px.</summary>
    private const int FullPower = 120 << 16;

    /// <summary>How far a break's power can end up from what was pulled, each way.</summary>
    private const int BreakSpread = 10 << 16;

    /// <summary>
    /// 1/64 of a pixel, more than rounding can take off a pull. The draw keeps this far inside its range, so that the pull stays in
    /// it; and a pull this little short of 1 px counts as 1 px.
    /// </summary>
    private const int BreakHair = 1024;

    /// <summary>How much longer the pull of a break aimed at the rack is made, from the ball's centre: 1.4.</summary>
    private const int BreakStretch = 91750;

    /// <summary>A strike the rules allow: the cue no further from the ball than it can be pulled, and its tip on the ball.</summary>
    /// <param name="tip">Where the cue's tip is, from the ball's centre.</param>
    /// <param name="offset">Where on the ball it strikes, from the middle (the spin).</param>
    //@ ensures result ==> Vectors.Bounded(tip) && Vectors.Bounded(offset)
    public static bool IsLegal(Vec tip, Vec offset) =>
        Vectors.Bounded(tip) && Vectors.Bounded(offset) && Vectors.Length(tip) <= Radius + LongestPull && Vectors.Length(offset) < Radius;

    /// <summary>How a ball moves once struck. A cue that isn't pulled back leaves it where it is.</summary>
    //@ requires IsLegal(tip, offset)
    //@ ensures Friction.Sound(result)
    public static Motion Struck(Vec tip, Vec offset)
    {
        var power = Vectors.Length(tip) - Radius;

        if (power <= 0)
        {
            return new Motion(new Vec(0, 0), new Vec(0, 0), 0, false);
        }

        var away = Vectors.Length(offset);
        var part = Fix.Over(away, Radius);
        var velocity = Vectors.Scale(Vectors.Direction(Vectors.Back(tip)), Speed(power, part));

        return away == 0 ? Friction.Kept(velocity, new Vec(0, 0), 0, true) : Spun(velocity, offset, Spin(power, part));
    }

    /// <summary>A struck ball with the spin its tip gave it: roll along its way, and side spin.</summary>
    //@ requires Within(velocity.X, 72 * Unit) && Within(velocity.Y, 72 * Unit) && Vectors.Bounded(offset) && 0 <= size <= 9 * Unit
    //@ ensures Friction.Sound(result)
    private static Motion Spun(Vec velocity, Vec offset, int size)
    {
        var spin = Vectors.Scale(Vectors.Direction(new Vec(offset.X, -offset.Y)), size);

        return Friction.Kept(velocity, Vectors.Scale(Vectors.Direction(velocity), Rolled(spin.Y)), Fix.Times(spin.X, 2 * Fix.One), true);
    }

    /// <summary>The roll at the ball's edge that a spin gives.</summary>
    //@ requires Within(spin, 18 * Unit)
    //@ ensures Within(result, 181 * Unit)
    //@ reveal Fix.Times()
    //@ by ProductWithin(spin, Radius, 18 * Unit, 10 * Unit)
    private static int Rolled(int spin) => Fix.Times(spin, Radius);

    /// <summary>The speed a pull of <paramref name="power"/> gives, less the further <paramref name="part"/> from the middle the tip is.</summary>
    //@ requires 0 < power <= LongestPull && 0 <= part <= Unit
    //@ ensures 0 <= result <= 36 * Unit
    private static int Speed(int power, int part)
    {
        var speed = Quotient((int)((power * Force * Thousandth) >> 16), Stick);

        return part == 0 ? speed : Fix.Times(speed, Share(part));
    }

    /// <summary>What is left of the speed when the tip is <paramref name="part"/> of the way to the ball's edge.</summary>
    //@ requires 0 <= part <= Unit
    //@ ensures 0 <= result <= Unit
    //@ reveal Fix.Times()
    //@ by ProductWithin(part, part, Unit, Unit)
    //@ by RootUnder(Fix.Root(Unit - Fix.Times(part, part)) / 256, Unit - Fix.Times(part, part), 257)
    private static int Share(int part) => Fix.Root(Fix.One - Fix.Times(part, part));

    //@ lemma TurnIsWithin(part: int) requires 0 <= part <= Unit ensures 0 <= part * SpinForce as int / 65536 <= 163840 && 0 <= Thousandth as int * (part * SpinForce as int / 65536) / 65536 <= 162 { assert part * SpinForce as int / 65536 <= 163840; }
    //@ lemma PulledIsWithin(product: int) requires 0 <= product <= LongestPull as int * 162 ensures 0 <= product / 65536 * 30 <= 4860 * 180 {}
    /// <summary>The spin a pull of <paramref name="power"/> gives, the more the further from the middle the tip is.</summary>
    //@ requires 0 < power <= LongestPull && 0 <= part <= Unit
    //@ ensures 0 <= result <= 9 * Unit
    private static int Spin(int power, int part)
    {
        //@ by TurnIsWithin(part)
        var turn = (int)((Thousandth * (int)((part * SpinForce) >> 16)) >> 16);

        //@ by ProductWithin(power, turn, LongestPull, 162)
        //@ by PulledIsWithin(power as int * turn as int)
        return Quotient((int)(((long)power * turn) >> 16) * (int)Force, StickByRadius);
    }

    /// <summary>One 16.16 number over another.</summary>
    //@ requires 0 <= first <= 0x100_0000 && 10289 <= second <= 102890
    //@ ensures result * second <= first * Unit < result * second + second
    //@ by CutBounds(first * Unit, second)
    //@ by CutWithin(first * Unit, second, 0x700_0000)
    private static int Quotient(int first, int second) => (int)(first * 65536L / second);

    /// <summary>
    /// The tip of the cue for a break, with this game's draw (1 to 65536) applied: the pull ends up anywhere within 10 px of
    /// what was pulled, never past full power. A <paramref name="draw"/> of 0 plays it as struck, and so is a pull of less than 1 px.
    /// </summary>
    //@ requires IsLegal(tip, offset) && 0 <= draw <= Unit
    //@ ensures Vectors.Bounded(result)
    public static Vec Varied(Vec tip, Vec offset, bool boosted, int draw)
    {
        var length = Vectors.Length(tip);
        var pulled = boosted ? Fix.Over(length, BreakStretch) : length;
        var power = Fix.Least(pulled - Radius, FullPower);

        if (draw == 0 || power < Fix.One - BreakHair)
        {
            return tip;
        }

        var least = Fix.Most(power - BreakSpread, Fix.One) + BreakHair;
        var most = Fix.Least(power + BreakSpread, FullPower) - BreakHair;
        var played = least + Fix.Times(most - least, draw);

        return Vectors.Scale(tip, Fix.Over(played + Radius, pulled));
    }
}
