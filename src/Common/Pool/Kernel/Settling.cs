namespace YPool.Common.Pool.Kernel;

/// <summary>
/// What happens when the balls have come to rest: rounding leaves balls that touch a hair inside one another, and each such pair
/// is moved apart. The stop is only reported after that, so nothing moves once it is.
/// </summary>
public static class Settling
{
    private const int Passes = 16;

    /// <summary>A ball's width.</summary>
    private const int Width = 20 << 16;

    private const int Margin = 256;

    /// <summary>The furthest a ball is moved in all, each way: half a pixel. Two balls never need as much, and no shot has come near it.</summary>
    private const int Furthest = 1 << 15;

    //@ ghost predicate AllNear(start: Balls, balls: Balls) requires Table.AllSane(start) && Table.AllSane(balls) { forall i :: 0 <= i < Table.Count ==> IsNear(start[i].Place, balls[i].Place) }

    /// <summary>
    /// Every pair closer than a ball's width is moved apart along the line between their centres, each by half of what is
    /// missing, and again while that brings another pair together, up to <see cref="Passes"/> times. None ends more than
    /// <see cref="Furthest"/> from where it stopped.
    /// </summary>
    //@ requires Table.AllSane(balls) && Table.AllApart(balls)
    //@ ensures Table.AllSane(result) && Table.AllApart(result) && Table.OnlyMoved(balls, result) && AllNear(balls, result)
    public static void Settle(ref Balls balls)
    {
        var start = balls;

        //@ invariant Table.AllSane(balls) && Table.AllApart(balls) && Table.AllSane(start) && AllNear(start, balls) && 0 <= pass <= Passes
        //@ ensures Table.AllSane(result) && Table.AllApart(result) && Table.OnlyMoved(balls, result) && AllNear(start, result)
        //@ decreases Passes - pass
        for (var pass = 0; pass < Passes; pass++)
        {
            var nudged = Pass(start, ref balls);

            if (!nudged)
            {
                return;
            }
        }
    }

    /// <summary>Each pair once, in order; gives whether any was too close.</summary>
    //@ requires Table.AllSane(balls) && Table.AllApart(balls) && Table.AllSane(start) && AllNear(start, balls)
    //@ ensures Table.AllSane(result.1) && Table.AllApart(result.1) && Table.OnlyMoved(balls, result.1) && AllNear(start, result.1)
    private static bool Pass(in Balls start, ref Balls balls)
    {
        var nudged = false;

        //@ invariant Table.AllSane(balls) && Table.AllApart(balls) && Table.AllSane(start) && AllNear(start, balls) && 0 <= first <= Table.Count
        //@ ensures Table.AllSane(result.1) && Table.AllApart(result.1) && Table.OnlyMoved(balls, result.1) && AllNear(start, result.1)
        //@ decreases Table.Count - first
        for (var first = 0; first < Table.Count; first++)
        {
            var any = PassFrom(start, ref balls, first);
            nudged = nudged || any;
        }

        return nudged;
    }

    //@ requires Table.AllSane(balls) && Table.AllApart(balls) && Table.AllSane(start) && AllNear(start, balls) && 0 <= first < Table.Count
    //@ ensures Table.AllSane(result.1) && Table.AllApart(result.1) && Table.OnlyMoved(balls, result.1) && AllNear(start, result.1)
    private static bool PassFrom(in Balls start, ref Balls balls, int first)
    {
        var nudged = false;

        //@ invariant Table.AllSane(balls) && Table.AllApart(balls) && Table.AllSane(start) && AllNear(start, balls) && 0 <= first < second <= Table.Count
        //@ ensures Table.AllSane(result.1) && Table.AllApart(result.1) && Table.OnlyMoved(balls, result.1) && AllNear(start, result.1)
        //@ decreases Table.Count - second
        for (var second = first + 1; second < Table.Count; second++)
        {
            if (TooClose(balls[first], balls[second]))
            {
                var step = Step(balls[first].Place, balls[second].Place);
                Nudge(start, ref balls, first, Vectors.Back(step));
                Nudge(start, ref balls, second, step);
                nudged = true;
            }
        }

        return nudged;
    }

    /// <summary>Both on the table and closer than a ball's width.</summary>
    //@ requires Table.SaneBall(first) && Table.SaneBall(second)
    private static bool TooClose(Ball first, Ball second)
    {
        if (!Table.IsInPlay(first) || !Table.IsInPlay(second))
        {
            return false;
        }

        var apart = Vectors.Less(second.Place, first.Place);

        return Fix.Abs(apart.X) < Width && Fix.Abs(apart.Y) < Width && Vectors.Length(apart) < Width;
    }

    /// <summary>What <paramref name="second"/> is moved by, away from <paramref name="first"/>.</summary>
    //@ requires Cushions.Placed(first) && Cushions.Placed(second)
    //@ ensures Within(result.X, Unit) && Within(result.Y, Unit)
    private static Vec Step(Vec first, Vec second)
    {
        var apart = Vectors.Less(second, first);
        var distance = Vectors.Length(apart);
        var half = (Width - distance) / 2 + Margin;

        return distance == 0 ? new Vec(0, 0) : new Vec(Part(apart.X, half, distance), Part(apart.Y, half, distance));
    }

    //@ requires Within(half, 0x2000_0000) && Within(apart, 0x2000_0000)
    //@ ensures Within(result, Unit)
    private static int Part(int apart, int half, int distance) =>
        Fix.Abs(apart) < Width && half > 0 && half < Fix.One && distance > 0 ? Friction.Keep(Fix.Over(Fix.Times(apart, half), distance), Fix.One) : 0;

    /// <summary>
    /// Moves a ball by <paramref name="step"/>, kept inside the long cushions if it was inside. If that would put it off the
    /// table, too far into another ball or too far from where it stood at the <paramref name="start"/>, it stays.
    /// </summary>
    //@ requires Table.AllSane(balls) && Table.AllApart(balls) && Table.AllSane(start) && AllNear(start, balls) && 0 <= number < Table.Count && Within(step.X, Unit) && Within(step.Y, Unit)
    //@ ensures Table.AllSane(result) && Table.AllApart(result) && Table.OnlyMoved(balls, result) && AllNear(start, result)
    public static void Nudge(in Balls start, ref Balls balls, int number, Vec step)
    {
        var place = Vectors.Add(balls[number].Place, step);

        if (IsWithin(balls[number].Place))
        {
            place = new Vec(Fix.Least(Fix.Most(place.X, TableArea.Left), TableArea.Right - 1), Fix.Least(Fix.Most(place.Y, TableArea.Top), TableArea.Bottom - 1));
        }

        Put(start, ref balls, number, place);
    }

    /// <summary>Inside the long cushions, and not on the right or the bottom one's line.</summary>
    private static bool IsWithin(Vec place) => TableArea.Inside(place, 0) && place.X < TableArea.Right && place.Y < TableArea.Bottom;

    /// <summary>Puts a ball on the table at <paramref name="place"/>, if that is on the table, not on another ball and near where it stood.</summary>
    //@ requires Table.AllSane(balls) && Table.AllApart(balls) && Table.AllSane(start) && AllNear(start, balls) && 0 <= number < Table.Count
    //@ ensures Table.AllSane(result) && Table.AllApart(result) && Table.OnlyMoved(balls, result) && AllNear(start, result)
    private static void Put(in Balls start, ref Balls balls, int number, Vec place)
    {
        var moved = balls;
        moved[number] = balls[number] with { Place = place };

        if (Table.IsInPlay(balls[number]) && Cushions.Placed(place) && IsNear(start[number].Place, place) && Table.IsFine(moved, number))
        {
            balls = moved;
        }
    }

    //@ requires Cushions.Placed(start) && Cushions.Placed(place)
    private static bool IsNear(Vec start, Vec place) =>
        place.X >= start.X - Furthest && place.X <= start.X + Furthest && place.Y >= start.Y - Furthest && place.Y <= start.Y + Furthest;
}
