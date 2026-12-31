namespace YPool.Common.Pool.Kernel;

/// <summary>A shot: the strike, and a tick at a time until every ball is at rest.</summary>
public static class WholeShot
{
    /// <summary>The longest a shot can take: 4096 ticks, just over a minute. (The longest seen takes seven seconds.) What still moves then is stopped.</summary>
    public const int MostTicks = 4096;

    /// <summary>How long a tick lasts, in milliseconds: whoever runs a table calls <see cref="Table.Tick"/> once for every one of them.</summary>
    public const int TickTime = 15;

    //@ ghost predicate Still(ball: Ball) { ball.Motion.Velocity == Vec(0, 0) && ball.Motion.Roll == Vec(0, 0) && ball.Motion.Spin == 0 }
    //@ ghost predicate AllStill(balls: Balls) { forall i :: 0 <= i < Table.Count ==> Still(balls[i]) }
    //@ ghost predicate Legal(balls: Balls) { Table.AllSane(balls) && Table.AllApart(balls) }
    /// <summary>The cue strikes ball <paramref name="number"/>; nothing else on the table changes.</summary>
    //@ requires Legal(balls) && 0 <= number < Table.Count && Strike.IsLegal(tip, offset)
    //@ ensures Legal(result)
    //@ ensures forall i :: 0 <= i < Table.Count && i != number ==> result[i] == balls[i]
    //@ ensures result[number].Place == balls[number].Place && result[number].Pocket == balls[number].Pocket && result[number].Motion == Strike.Struck(tip, offset)
    public static void Begin(ref Balls balls, int number, Vec tip, Vec offset)
    {
        balls[number] = balls[number] with { Motion = Strike.Struck(tip, offset), Slide = Rested() };
    }

    /// <summary>A ball at rest on the table.</summary>
    //@ ensures TableArea.Lies(place) ==> Table.SaneBall(result)
    //@ ensures Still(result) && Table.IsInPlay(result) && result.Place == place
    public static Ball Resting(Vec place) => new(place, new Motion(new Vec(0, 0), new Vec(0, 0), 0, false), Rested(), Table.InPlay);

    /// <summary>What a ball's slide looks like before it has one.</summary>
    private static Slide Rested() => new(0, 1, new Vec(0, 0), new Vec(0, 0), new Vec(0, 0), new Vec(0, 0));

    /// <summary>
    /// The next tick; <paramref name="tick"/> is its number, from 0. Gives whether the shot goes on. If not, every ball is at
    /// rest and has been put where it stays.
    /// </summary>
    //@ requires Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize && 0 <= tick < MostTicks
    //@ ensures Legal(result.1) && 0 <= result.2.Factor <= 3 * Unit && 0 <= result.4 <= Table.LogSize
    //@ ensures result.0 ==> tick + 1 < MostTicks
    //@ ensures Table.Real(log, logged) ==> Table.Real(result.3, result.4)
    //@ ensures !result.0 ==> AllStill(result.1)
    public static bool Next(ref Balls balls, ref Boost boost, ref ContactLog log, ref int logged, int tick)
    {
        Table.Tick(ref balls, ref boost, ref log, ref logged);

        if (tick + 1 < MostTicks && AnyGoing(balls))
        {
            return true;
        }

        Stop(ref balls);
        Settling.Settle(ref balls);

        return false;
    }

    /// <summary>
    /// From tick <paramref name="tick"/> to the end; gives how many ticks the shot took. All that happens is added to
    /// <paramref name="report"/>, by which the shot is judged.
    /// </summary>
    //@ requires Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= tick < MostTicks && Reports.Sound(report)
    //@ ensures Legal(result.1) && AllStill(result.1) && tick < result.0 <= MostTicks && Reports.Sound(result.2)
    public static int Play(ref Balls balls, Boost boost, ref Report report, ContactLog log, int struck, int tick)
    {
        var goesOn = true;

        //@ invariant Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= tick <= MostTicks && Reports.Sound(report) && if goesOn then tick < MostTicks else AllStill(balls)
        //@ ensures Legal(result.1) && AllStill(result.1) && tick <= result.0 <= MostTicks && (goesOn ==> tick < result.0) && Reports.Sound(result.2)
        //@ reveal Table.Real()
        //@ decreases MostTicks - tick
        while (goesOn)
        {
            var logged = 0;
            goesOn = Next(ref balls, ref boost, ref log, ref logged, tick);
            report = Reports.With(report, log, logged, struck);
            tick++;
        }

        return tick;
    }

    /// <summary>Whether any ball on the table still moves, rolls or spins.</summary>
    //@ requires Table.AllSane(balls)
    //@ ensures !result ==> forall i :: 0 <= i < Table.Count && Table.IsInPlay(balls[i]) ==> !Friction.IsGoing(balls[i].Motion)
    public static bool AnyGoing(in Balls balls)
    {
        //@ invariant Table.AllSane(balls) && 0 <= ball <= Table.Count
        //@ ensures !result ==> forall i :: ball <= i < Table.Count && Table.IsInPlay(balls[i]) ==> !Friction.IsGoing(balls[i].Motion)
        //@ decreases Table.Count - ball
        for (var ball = 0; ball < Table.Count; ball++)
        {
            if (Table.IsInPlay(balls[ball]) && Friction.IsGoing(balls[ball].Motion))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Takes every ball's last motion, where it is.</summary>
    //@ requires Legal(balls)
    //@ ensures Legal(result) && AllStill(result)
    public static void Stop(ref Balls balls)
    {
        balls = Stopped(balls, 0);
    }

    //@ requires Table.AllSane(balls) && 0 <= from <= Table.Count
    //@ ensures forall i :: 0 <= i < Table.Count ==> result[i] == if i < from then balls[i] else balls[i].(Motion := Table.AtRest(balls[i].Motion), Slide := Rested())
    //@ decreases Table.Count - from
    private static Balls Stopped(Balls balls, int from)
    {
        //@ invariant Table.AllSane(balls) && 0 <= ball <= Table.Count
        //@ ensures forall i :: 0 <= i < Table.Count ==> result[i] == if i < ball then balls[i] else balls[i].(Motion := Table.AtRest(balls[i].Motion), Slide := Rested())
        //@ decreases Table.Count - ball
        for (var ball = from; ball < Table.Count; ball++)
        {
            balls[ball] = balls[ball] with { Motion = Table.AtRest(balls[ball].Motion), Slide = Rested() };
        }

        return balls;
    }
}
