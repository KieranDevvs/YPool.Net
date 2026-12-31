namespace YPool.Common.Pool.Kernel;

/// <summary>From the end of a shot to the next one: what the rules are told, and which balls go back on the table.</summary>
public static class BetweenShots
{
    /// <summary>
    /// Every ball but the one struck is just where it was racked, which makes a shot a break; after a shot, that nothing but the
    /// cue ball moved.
    /// </summary>
    //@ ensures result <==> forall i :: 0 <= i < Table.Count && i != struck ==> InRack(balls[i], racked[i])
    public static bool IsUntouched(in Balls balls, in Balls racked, int struck)
    {
        //@ invariant 0 <= ball <= Table.Count
        //@ ensures result <==> forall i :: ball <= i < Table.Count && i != struck ==> InRack(balls[i], racked[i])
        //@ decreases Table.Count - ball
        for (var ball = 0; ball < Table.Count; ball++)
        {
            if (ball != struck && !InRack(balls[ball], racked[ball]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool InRack(Ball ball, Ball racked) => ball.Place == racked.Place && ball.Pocket == racked.Pocket;

    /// <summary>What the rules judge a shot by.</summary>
    //@ requires Reports.Sound(report)
    //@ ensures -1 <= result.FirstHit < 32
    public static Shot ForTheRules(Report report, bool rackUntouched) => new(report.FirstHit, report.Cushion, report.Potted, report.EightPocket, rackUntouched);

    /// <summary>The balls the rules send back go to their spots: the 9 first, then the cue ball.</summary>
    //@ requires Legal(balls) && Table.Count == 16
    //@ requires BallSet.Has(back, PoolRules.NineBall) ==> Placing.HasRoom(balls, PoolRules.NineBall, Placing.NineSpot(), Placing.MostPlaces)
    //@ requires BallSet.Has(back, PoolRules.CueBall) ==> Placing.HasRoom(NineBack(balls, back), PoolRules.CueBall, Placing.CueSpot(), Placing.MostPlaces)
    //@ ensures Legal(result) && (forall i :: 0 <= i < Table.Count && i != 0 && i != 9 ==> result[i] == balls[i])
    //@ ensures !BallSet.Has(back, PoolRules.NineBall) ==> result[9] == balls[9]
    //@ ensures !BallSet.Has(back, PoolRules.CueBall) ==> result[0] == balls[0]
    public static void PutBack(ref Balls balls, uint back)
    {
        balls = NineBack(balls, back);

        if (BallSet.Has(back, PoolRules.CueBall))
        {
            Placing.Respot(ref balls, PoolRules.CueBall, Placing.CueSpot());
        }
    }

    //@ ghost predicate Legal(balls: Balls) { Table.AllSane(balls) && Table.AllApart(balls) }
    //@ requires Legal(balls)
    //@ requires BallSet.Has(back, PoolRules.NineBall) ==> Placing.HasRoom(balls, PoolRules.NineBall, Placing.NineSpot(), Placing.MostPlaces)
    //@ ensures Legal(result) && (forall i :: 0 <= i < Table.Count && i != 9 ==> result[i] == balls[i])
    //@ ensures !BallSet.Has(back, PoolRules.NineBall) ==> result == balls
    private static Balls NineBack(Balls balls, uint back)
    {
        if (BallSet.Has(back, PoolRules.NineBall))
        {
            Placing.Respot(ref balls, PoolRules.NineBall, Placing.NineSpot());
        }

        return balls;
    }
}
