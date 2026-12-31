namespace YPool.Common.Pool.Kernel;

/// <summary>
/// What a shot will do, before it is struck: the ball its line leads to, and whether it gets the break's extra power. The shooter's
/// screen shows this and names the ball; the server works it out again, by the same code, and refuses a strike that says otherwise.
/// </summary>
public static class Aiming
{
    /// <summary>No ball.</summary>
    public const int NoBall = -1;

    /// <summary>The struck ball is sent along its line at 20 px a tick, without friction, to see what it meets.</summary>
    private const int Pace = 20 << 16;

    /// <summary>At that pace it leaves the table long before this.</summary>
    private const int MostTicks = 64;

    /// <summary>A ball's radius: the tip of a cue that isn't pulled back is this far from the ball's centre.</summary>
    private const int Radius = 10 << 16;

    /// <summary>The longest pull the controls give: 120 px.</summary>
    public const int FullPull = 120 << 16;

    /// <summary>The furthest the spin mark goes from the centre, halved, squared, in pixels: half of 13, squared.</summary>
    private const int FurthestSpin = 42;

    /// <summary>How much longer a boosted shot's pull is made, from the ball's centre: 1.4, as the game has it.</summary>
    private const int BreakStretch = 91750;

    /// <summary>A break is boosted while more than this many balls are where they were racked.</summary>
    private const int RackLeft = 5;

    /// <summary>A ball is in the rack if this many others are near it there.</summary>
    private const int Neighbours = 2;

    /// <summary>How near, centre to centre: 26 px.</summary>
    private const int NextTo = 26 << 16;

    //@ ghost predicate Ready(balls: Balls, number: int) { Table.AllSane(balls) && 0 <= number < Table.Count && Table.IsInPlay(balls[number]) && (forall i :: 0 <= i < Table.Count && i != number ==> WholeShot.Still(balls[i])) }
    /// <summary>
    /// The first ball that ball <paramref name="number"/> would touch if a cue with its tip at <paramref name="tip"/> (from the
    /// ball's centre) sent it straight on: before any cushion or jaw, and before a pocket catches it.
    /// </summary>
    //@ requires WholeShot.Legal(balls) && 0 <= number < Table.Count && (forall i :: 0 <= i < Table.Count ==> WholeShot.Still(balls[i])) && Vectors.Bounded(tip)
    //@ ensures result.Ball == NoBall || (0 <= result.Ball < Table.Count && result.Ball != number && Table.IsInPlay(balls[result.Ball]))
    public static Sight Ahead(Balls balls, int number, Vec tip)
    {
        if (!Table.IsInPlay(balls[number]))
        {
            return new Sight(NoBall, balls[number].Place);
        }

        balls[number] = balls[number] with { Motion = Sent(tip) };

        return Follow(balls, number, 0);
    }

    /// <summary>Straight away from the tip.</summary>
    //@ requires Vectors.Bounded(tip)
    //@ ensures Friction.Sound(result)
    private static Motion Sent(Vec tip) => new(Vectors.Scale(Vectors.Direction(Vectors.Back(tip)), Pace), new Vec(0, 0), 0, true);

    //@ requires Ready(balls, number) && 0 <= tick <= MostTicks
    //@ ensures result.Ball == NoBall || (0 <= result.Ball < Table.Count && result.Ball != number && Table.IsInPlay(balls[result.Ball]))
    private static Sight Follow(Balls balls, int number, int tick)
    {
        //@ invariant Ready(balls, number) && 0 <= tick <= MostTicks
        //@ ensures result.Ball == NoBall || (0 <= result.Ball < Table.Count && result.Ball != number && Table.IsInPlay(balls[result.Ball]))
        //@ decreases MostTicks - tick
        //@ isolate
        while (tick < MostTicks)
        {
            var first = Table.First(balls, Fix.One);
            var moved = Table.Gone(balls[number], first.Time);

            if (first.Contact.Kind == ContactKind.Ball && Table.IsInPlay(moved))
            {
                return new Sight(first.Contact.Ball == number ? first.Contact.Other : first.Contact.Ball, moved.Place);
            }

            if (first.Contact.Kind != ContactKind.None || !Table.IsInPlay(moved) || !TableArea.Lies(moved.Place))
            {
                return new Sight(NoBall, moved.Place);
            }

            balls[number] = moved;
            tick++;
        }

        return new Sight(NoBall, balls[number].Place);
    }

    /// <summary>
    /// A strike the controls can make: the cue pulled back, by no more than it goes, the spin mark within its reach and cut to whole
    /// steps, and the ball it names the one it leads to.
    /// </summary>
    //@ requires WholeShot.Legal(balls) && 0 <= number < Table.Count && (forall i :: 0 <= i < Table.Count ==> WholeShot.Still(balls[i]))
    public static bool IsFair(in Balls balls, int number, Vec tip, Vec offset, int hint) =>
        IsPulled(tip) && IsSpin(offset) && Ahead(balls, number, tip).Ball == hint;

    /// <summary>A cue pulled back far enough to move a ball, and no further than it goes.</summary>
    public static bool IsPulled(Vec tip) => Vectors.Bounded(tip) && Vectors.Length(tip) > Radius && Vectors.Length(tip) <= Radius + FullPull;

    /// <summary>A spin the mark can give.</summary>
    public static bool IsSpin(Vec offset) =>
        offset.X >= -6 << 16 && offset.X <= 6 << 16 && offset.Y >= -6 << 16 && offset.Y <= 6 << 16 && Vectors.Bounded(offset)
        && (offset.X >> 16) << 16 == offset.X && (offset.Y >> 16) << 16 == offset.Y
        && (offset.X >> 16) * (offset.X >> 16) + (offset.Y >> 16) * (offset.Y >> 16) <= FurthestSpin;

    // ---- the break's extra power ----

    /// <summary>
    /// Whether a shot gets the break's extra power: most of the rack still stands, and the ball the strike names is in it. (Exactly
    /// when the game always gave it: it is a design choice.)
    /// </summary>
    //@ requires WholeShot.Legal(balls) && WholeShot.Legal(racked)
    public static bool IsBoosted(in Balls balls, in Balls racked, int struck, int hint) =>
        Standing(balls, racked, struck) > RackLeft && hint > 0 && hint < Table.Count && Stands(balls[hint], racked[hint]) && IsInRack(balls, racked, hint);

    /// <summary>A ball that is where it was racked.</summary>
    private static bool Stands(Ball ball, Ball racked) => Table.IsInPlay(ball) && ball.Place == racked.Place;

    /// <summary>How many balls but the one struck are.</summary>
    //@ ensures 0 <= result <= Table.Count
    private static int Standing(in Balls balls, in Balls racked, int struck)
    {
        var count = 0;

        //@ invariant 0 <= count <= ball <= Table.Count
        //@ ensures 0 <= result <= Table.Count
        //@ decreases Table.Count - ball
        for (var ball = 0; ball < Table.Count; ball++)
        {
            if (ball != struck && Stands(balls[ball], racked[ball]))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Whether at least two others stand near a ball that stands, the cue ball not counted.</summary>
    //@ requires WholeShot.Legal(balls) && 0 <= number < Table.Count && Table.IsInPlay(balls[number])
    private static bool IsInRack(in Balls balls, in Balls racked, int number)
    {
        var near = 0;

        //@ invariant WholeShot.Legal(balls) && 0 <= number < Table.Count && Table.IsInPlay(balls[number]) && 0 <= near <= ball && 1 <= ball <= Table.Count
        //@ decreases Table.Count - ball
        for (var ball = 1; ball < Table.Count; ball++)
        {
            if (ball != number && Stands(balls[ball], racked[ball]) && Vectors.Length(Vectors.Less(balls[ball].Place, balls[number].Place)) <= NextTo)
            {
                near++;
            }
        }

        return near >= Neighbours;
    }

    /// <summary>The tip of a boosted shot: as aimed, but further back. (The game's draw then varies it: <see cref="Strike.Varied"/>.)</summary>
    //@ requires IsPulled(tip)
    //@ ensures Vectors.Bounded(result)
    public static Vec Stretched(Vec tip) => Vectors.Scale(tip, BreakStretch);
}
