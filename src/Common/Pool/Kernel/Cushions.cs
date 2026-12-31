namespace YPool.Common.Pool.Kernel;

/// <summary>When a ball meets a cushion, as a fraction of a tick in 16.16.</summary>
public static class Cushions
{
    /// <summary>A place on or round the table: where a ball can get to in a tick, and well beyond.</summary>
    public static bool Placed(Vec place) => place.X >= -0x40_0000 && place.X <= 0x3c0_0000 && place.Y >= -0x40_0000 && place.Y <= 0x3c0_0000;

    /// <summary>A cushion's unit normal, by which the game turns a ball.</summary>
    //@ requires 0 <= cushion < CushionTables.Count
    //@ ensures Within(result.X, Unit) && Within(result.Y, Unit)
    public static Vec Normal(int cushion) => new(CushionTables.NormalX[cushion], CushionTables.NormalY[cushion]);

    /// <summary>The way a cushion faces, in its own steps.</summary>
    //@ requires 0 <= cushion < CushionTables.Count
    //@ ensures Within(result.X, 13) && Within(result.Y, 13) && !Vectors.IsZero(result)
    public static Vec Facing(int cushion) => new(CushionTables.FacingX[cushion], CushionTables.FacingY[cushion]);

    /// <summary>How far in front of a cushion's line a place is, in the cushion's own steps (behind it, less than 0).</summary>
    //@ requires Placed(place) && 0 <= cushion < CushionTables.Count
    //@ ensures Within(result, 0x5000_0000)
    public static long InFront(Vec place, int cushion) =>
        (long)(place.X - (CushionTables.FromX[cushion] << 16)) * CushionTables.FacingX[cushion] + (long)(place.Y - (CushionTables.FromY[cushion] << 16)) * CushionTables.FacingY[cushion];

    /// <summary>How far along a cushion a place is, in the cushion's own steps, from its start.</summary>
    //@ requires Placed(place) && 0 <= cushion < CushionTables.Count
    //@ ensures Within(result, 0x5000_0000)
    public static long Along(Vec place, int cushion) =>
        (long)(place.X - (CushionTables.FromX[cushion] << 16)) * CushionTables.AlongX[cushion] + (long)(place.Y - (CushionTables.FromY[cushion] << 16)) * CushionTables.AlongY[cushion];

    /// <summary>How fast a ball goes towards a cushion's line, in the cushion's own steps.</summary>
    //@ requires Friction.SoundVelocity(velocity) && 0 <= cushion < CushionTables.Count
    //@ ensures Within(result, 0x500_0000)
    public static int Closing(Vec velocity, int cushion) => -(velocity.X * CushionTables.FacingX[cushion] + velocity.Y * CushionTables.FacingY[cushion]);

    //@ requires Friction.SoundVelocity(velocity) && 0 <= cushion < CushionTables.Count
    //@ ensures Within(result, 0x500_0000)
    public static int Going(Vec velocity, int cushion) => velocity.X * CushionTables.AlongX[cushion] + velocity.Y * CushionTables.AlongY[cushion];

    /// <summary>
    /// When a ball meets this cushion: 0 to 65536, or <see cref="Contacts.Never"/>. It does if it goes towards the cushion's
    /// line, gets there within the tick, and crosses it between the cushion's ends, or within 1/64 px of one. A ball already on
    /// the line, or a hair behind it, meets it now.
    /// </summary>
    //@ requires Placed(place) && Friction.SoundVelocity(velocity) && 0 <= cushion < CushionTables.Count
    //@ ensures (0 <= result && result <= Unit) || result == Contacts.Never
    public static int TimeToCushion(Vec place, Vec velocity, int cushion)
    {
        var closing = Closing(velocity, cushion);
        var front = InFront(place, cushion);

        if (closing <= 0 || front > closing || front < -CushionTables.Behind[cushion])
        {
            return Contacts.Never;
        }

        var ahead = front < 0 ? 0 : (int)front;

        return Meets(CrossingAt(place, velocity, cushion, closing, ahead), velocity, cushion, closing) ? Fraction(ahead, closing) : Contacts.Never;
    }

    /// <summary>Whether a ball that crosses the cushion's line at <paramref name="crossing"/> hits the cushion there.</summary>
    //@ requires Friction.SoundVelocity(velocity) && 0 <= cushion < CushionTables.Count
    //@ requires 0 < closing <= 0x500_0000 && Within(crossing, 0x200_0000_0000_0000)
    private static bool Meets(long crossing, Vec velocity, int cushion, int closing)
    {
        var slack = SlackAt(cushion, closing);
        var end = EndAt(cushion, closing);

        if (crossing < -slack || crossing > end + slack)
        {
            return false;
        }

        var atTip = (CushionTables.TipAt[cushion] == 0 && crossing <= slack) || (CushionTables.TipAt[cushion] == 1 && crossing >= end - slack);

        return !atTip || !PassesTip(velocity, cushion);
    }

    /// <summary>How far past its ends a cushion still counts, times <paramref name="closing"/>.</summary>
    //@ requires 0 <= cushion < CushionTables.Count && 0 < closing <= 0x500_0000
    //@ ensures 0 <= result <= 0x1000_0000_0000
    //@ by ProductWithin(CushionTables.Slack(cushion), closing, 0x1_0000, 0x500_0000)
    private static long SlackAt(int cushion, int closing) => (long)CushionTables.Slack[cushion] * closing;

    /// <summary>Where a cushion ends, times <paramref name="closing"/>.</summary>
    //@ requires 0 <= cushion < CushionTables.Count && 0 < closing <= 0x500_0000
    //@ ensures 0 <= result <= 0x10_0000_0000_0000
    //@ by ProductWithin(CushionTables.Length(cushion) * 65536, closing, 0x100_0000, 0x500_0000)
    private static long EndAt(int cushion, int closing) => CushionTables.Length[cushion] * 65536L * closing;

    /// <summary>What part of a tick <paramref name="ahead"/> takes, rounded down.</summary>
    //@ requires 0 <= ahead <= closing && 0 < closing <= 0x500_0000
    //@ ensures 0 <= result <= Unit
    //@ ensures result * closing <= ahead * Unit < result * closing + closing
    //@ by CutBounds(ahead * Unit, closing)
    //@ by CutWithin(ahead * Unit, closing, Unit)
    private static int Fraction(int ahead, int closing) => (int)(ahead * 65536L / closing);

    /// <summary>Where along the cushion the ball crosses its line, times <paramref name="closing"/>.</summary>
    //@ requires Placed(place) && Friction.SoundVelocity(velocity) && 0 <= cushion < CushionTables.Count
    //@ requires 0 < closing <= 0x500_0000 && 0 <= ahead <= closing
    //@ ensures Within(result, 0x200_0000_0000_0000)
    //@ by ProductWithin(Along(place, cushion), closing, 0x5000_0000, 0x500_0000)
    //@ by ProductWithin(Going(velocity, cushion), ahead, 0x500_0000, 0x500_0000)
    private static long CrossingAt(Vec place, Vec velocity, int cushion, int closing, int ahead) =>
        Along(place, cushion) * closing + (long)Going(velocity, cushion) * ahead;

    /// <summary>
    /// A jaw's tip lies on the line of the long cushion beside it. A ball that moves along that cushion, all but parallel to it
    /// (within 1 in 1024), passes the tip without touching it.
    /// </summary>
    //@ requires Friction.SoundVelocity(velocity) && 0 <= cushion < CushionTables.Count
    private static bool PassesTip(Vec velocity, int cushion)
    {
        var across = velocity.X * CushionTables.PastX[cushion] + velocity.Y * CushionTables.PastY[cushion];

        return (long)Fix.Abs(across) * 1024 <= Fix.Most(Fix.Abs(velocity.X), Fix.Abs(velocity.Y));
    }
}
