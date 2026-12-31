namespace YPool.Common.Pool.Kernel;

/// <summary>
/// Where each ball is drawn (T47 of docs/physics-verification-plan.md). A ball is drawn where it lies, on the table or on the rail.
/// Between two ticks one that rolls may be drawn part of the way from one place to the other, but only along the table or along the
/// rail: never on its way from a pocket to the rail, nor from the rail back to the table.
/// </summary>
public static class BallView
{
    /// <summary>A whole tick, in the parts that <see cref="InTick"/> counts in.</summary>
    public const int Whole = 256;

    /// <summary>How far down the rail is, in pixels.</summary>
    public const int RailY = 317;

    //@ ghost predicate LiesOnRail(place: Vec) { Rail.Start * Unit < place.X <= Rail.PlaceOf(0) * Unit && place.Y == RailY * Unit }
    /// <summary>
    /// Where a ball lies once a tick is over. One that has dropped and waits for the rail isn't seen, and one just let out is first
    /// seen once it has rolled.
    /// </summary>
    //@ requires 0 <= ball < Table.Count && Rail.Orderly(rail)
    //@ ensures Table.IsInPlay(balls[ball]) <==> result.Where == Whereabouts.OnTable
    //@ ensures result.Where == Whereabouts.OnTable ==> result.Centre == balls[ball].Place
    //@ ensures result.Where == Whereabouts.OnRail ==> Rail.HasDropped(balls[ball]) && LiesOnRail(result.Centre)
    //@ ensures result.Where == Whereabouts.OnRail ==> exists i :: 0 <= i < rail.Out && rail.Line[i].Ball == ball && result.Centre.X == rail.Line[i].X * Unit
    //@ ensures Rail.HasDropped(balls[ball]) && result.Where == Whereabouts.Unseen ==> forall i :: 0 <= i < rail.Out && rail.Line[i].Ball == ball ==> exists j :: 0 <= j <= i && rail.Line[j] == RailBall(ball, Rail.Start)
    public static DrawnBall At(in Balls balls, RailState rail, int ball)
    {
        if (Table.IsInPlay(balls[ball]))
        {
            return new DrawnBall(Whereabouts.OnTable, balls[ball].Place);
        }

        var number = Rail.NumberOf(rail, ball);

        if (!Rail.HasDropped(balls[ball]) || number == rail.Out || rail.Line[number].X == Rail.Start)
        {
            return new DrawnBall(Whereabouts.Unseen, balls[ball].Place);
        }

        //@ assert Rail.InPlace(rail.Line[number], number)
        return new DrawnBall(Whereabouts.OnRail, new Vec(rail.Line[number].X * Fix.One, RailY * Fix.One));
    }

    /// <summary>
    /// Where a ball is drawn when <paramref name="part"/> of <see cref="Whole"/> of a tick has gone by, from how the table was before
    /// the tick to how it is after it.
    /// </summary>
    //@ requires 0 <= ball < Table.Count && Rail.Orderly(railBefore) && Rail.Orderly(railAfter) && 0 <= part <= Whole
    public static DrawnBall InTick(in Balls before, RailState railBefore, in Balls after, RailState railAfter, int ball, int part) =>
        Between(At(before, railBefore, ball), At(after, railAfter, ball), part);

    /// <summary>Part of the way from one place to another, if both are on the table or both on the rail. Otherwise it is there at once.</summary>
    //@ requires 0 <= part <= Whole
    //@ ensures result.Where == after.Where
    public static DrawnBall Between(DrawnBall before, DrawnBall after, int part) =>
        before.Where != after.Where
            ? after
            : after with { Centre = new Vec(PartWay(before.Centre.X, after.Centre.X, part), PartWay(before.Centre.Y, after.Centre.Y, part)) };

    //@ ghost predicate IsBetween(value: int, from: int, to: int) { from <= value <= to || to <= value <= from }
    //@ lemma PartFits(way: int, part: int) requires 0 <= part <= Whole ensures IsBetween(Cut(way * part, Whole), 0, way) && Within(way * part, Whole * Size(way)) { if way >= 0 { assert 0 <= way * part <= way * Whole; } else { assert way * Whole <= way * part <= 0; } }
    //@ requires 0 <= part <= Whole
    //@ ensures IsBetween(result, from, to)
    //@ ensures part == 0 ==> result == from
    //@ ensures part == Whole ==> result == to
    //@ by PartFits(to as int - from as int, part as int)
    public static int PartWay(int from, int to, int part) => (int)(from + ((long)to - from) * part / Whole);
}
