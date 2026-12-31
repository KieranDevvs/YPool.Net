namespace YPool.Common.Pool.Kernel;

/// <summary>
/// The rail. The waiting balls are let onto it one at a time, and each rolls on until it lies against the one before it. A ball
/// has its own place there from the start, so none can ever be on another.
/// </summary>
public static class Rail
{
    /// <summary>The most balls there can be.</summary>
    public const int Room = 16;

    /// <summary>Where a ball starts, and how far it rolls in a tick.</summary>
    public const int Start = 60;

    public const int Speed = 5;

    /// <summary>Ticks between two balls, less one.</summary>
    public const int Interval = 40;

    private const int EndOfRail = 470;
    private const int Width = 20;

    //@ ghost predicate Orderly(rail: RailState) { 0 <= rail.Out && 0 <= rail.Waiting && rail.Out + rail.Waiting <= Room && 0 <= rail.Ticks <= Interval && (forall i :: 0 <= i < rail.Out ==> InPlace(rail.Line[i], i)) && (forall i, j :: 0 <= i < j < rail.Out ==> Follows(rail.Line[i], rail.Line[j])) && (rail.Out > 0 ==> Ahead(rail.Line[rail.Out - 1], rail.Out - 1, rail.Ticks)) }
    //@ ghost predicate InPlace(ball: RailBall, i: int) { Start <= ball.X <= EndOfRail - Width * i }
    //@ ghost predicate Follows(ball: RailBall, next: RailBall) { ball.X - next.X >= Width }
    //@ ghost predicate Ahead(last: RailBall, i: int, ticks: int) { last.X >= Start + Speed * ticks || last.X == EndOfRail - Width * i }
    /// <summary>Where the ball with this number on the rail comes to lie.</summary>
    //@ requires 0 <= number < Room
    //@ ensures result == EndOfRail - Width * number
    public static int PlaceOf(int number) => EndOfRail - Width * number;

    /// <summary>A tick: the balls roll on, and the next one is let out if it is time.</summary>
    //@ requires Orderly(rail)
    //@ ensures Orderly(result)
    public static RailState Tick(RailState rail)
    {
        var rolled = rail with { Line = Rolled(rail.Line, rail.Out) };

        if (rail.Ticks < Interval)
        {
            return rolled with { Ticks = rail.Ticks + 1 };
        }

        return rail.Waiting == 0 ? rolled with { Ticks = 0 } : Released(rolled);
    }

    //@ requires 0 <= count <= Room && (forall i :: 0 <= i < count ==> InPlace(line[i], i))
    //@ ensures forall i :: 0 <= i < Room ==> result[i] == if i < count then line[i].(X := if line[i].X + Speed < PlaceOf(i) then line[i].X + Speed else PlaceOf(i)) else line[i]
    private static RailLine Rolled(RailLine line, int count)
    {
        //@ invariant 0 <= ball && count <= Room && (forall i :: ball <= i < count ==> InPlace(line[i], i))
        //@ ensures forall i :: 0 <= i < Room ==> result[i] == if ball <= i < count then line[i].(X := if line[i].X + Speed < PlaceOf(i) then line[i].X + Speed else PlaceOf(i)) else line[i]
        //@ decreases Room - ball
        for (var ball = 0; ball < count; ball++)
        {
            //@ assert InPlace(line[ball], ball)
            line[ball] = line[ball] with { X = Fix.Least(line[ball].X + Speed, PlaceOf(ball)) };
        }

        return line;
    }

    /// <summary>Lets the ball that was potted last onto the rail.</summary>
    //@ requires 0 < rail.Waiting <= Room && 0 <= rail.Out < Room
    //@ ensures result.Line == rail.Line[rail.Out := RailBall(rail.Queue[rail.Waiting - 1], Start)] && result == rail.(Line := result.Line, Out := rail.Out + 1, Waiting := rail.Waiting - 1, Ticks := 0)
    private static RailState Released(RailState rail)
    {
        var line = rail.Line;
        line[rail.Out] = new RailBall(rail.Queue[rail.Waiting - 1], Start);

        return rail with { Line = line, Out = rail.Out + 1, Waiting = rail.Waiting - 1, Ticks = 0 };
    }

    /// <summary>Whether a ball has dropped, and belongs on the rail.</summary>
    public static bool HasDropped(Ball ball) => ball.Pocket >= 0 && ball.Pocket < Pockets.Count;

    /// <summary>
    /// The balls on the table have changed: those that dropped wait their turn, and those that are back on it, or not in the game
    /// any more, leave the rail.
    /// </summary>
    //@ requires Orderly(rail)
    //@ ensures Orderly(result)
    public static RailState Follow(RailState rail, in Balls before, in Balls after)
    {
        //@ invariant 0 <= ball <= Room && Orderly(rail)
        //@ ensures Orderly(result)
        //@ decreases Room - ball
        for (var ball = 0; ball < Room; ball++)
        {
            if (HasDropped(before[ball]) != HasDropped(after[ball]))
            {
                rail = HasDropped(after[ball]) ? Add(rail, ball) : Take(rail, ball);
            }
        }

        return rail;
    }

    /// <summary>A ball has dropped: it waits its turn. (There is always room: it wasn't there, and there are only sixteen.)</summary>
    //@ requires Orderly(rail)
    //@ ensures Orderly(result)
    public static RailState Add(RailState rail, int ball)
    {
        if (rail.Out + rail.Waiting >= Room)
        {
            return rail;
        }

        var queue = rail.Queue;
        queue[rail.Waiting] = ball;

        return rail with { Queue = queue, Waiting = rail.Waiting + 1 };
    }

    /// <summary>Takes a ball off the rail, or out of those that wait, wherever it is.</summary>
    //@ requires Orderly(rail)
    //@ ensures Orderly(result)
    public static RailState Take(RailState rail, int ball)
    {
        var number = NumberOf(rail, ball);

        if (number < rail.Out)
        {
            return Without(rail, number);
        }

        var place = PlaceInQueue(rail, ball);

        return place < rail.Waiting ? rail with { Queue = ClosedQueue(rail.Queue, place, rail.Waiting), Waiting = rail.Waiting - 1 } : rail;
    }

    /// <summary>Which ball on the rail it is, or how many there are if it isn't there.</summary>
    //@ requires Orderly(rail)
    //@ ensures 0 <= result <= rail.Out && (result < rail.Out ==> rail.Line[result].Ball == ball) && (forall i :: 0 <= i < result ==> rail.Line[i].Ball != ball)
    public static int NumberOf(RailState rail, int ball)
    {
        //@ invariant Orderly(rail) && 0 <= number <= rail.Out && (forall i :: 0 <= i < number ==> rail.Line[i].Ball != ball)
        //@ ensures 0 <= result <= rail.Out && (result < rail.Out ==> rail.Line[result].Ball == ball) && (forall i :: 0 <= i < result ==> rail.Line[i].Ball != ball)
        //@ decreases rail.Out - number
        for (var number = 0; number < rail.Out; number++)
        {
            if (rail.Line[number].Ball == ball)
            {
                return number;
            }
        }

        return rail.Out;
    }

    //@ requires Orderly(rail)
    //@ ensures 0 <= result <= rail.Waiting && (result < rail.Waiting ==> rail.Queue[result] == ball) && (forall i :: 0 <= i < result ==> rail.Queue[i] != ball)
    private static int PlaceInQueue(RailState rail, int ball)
    {
        //@ invariant Orderly(rail) && 0 <= place <= rail.Waiting && (forall i :: 0 <= i < place ==> rail.Queue[i] != ball)
        //@ ensures 0 <= result <= rail.Waiting && (result < rail.Waiting ==> rail.Queue[result] == ball) && (forall i :: 0 <= i < result ==> rail.Queue[i] != ball)
        //@ decreases rail.Waiting - place
        for (var place = 0; place < rail.Waiting; place++)
        {
            if (rail.Queue[place] == ball)
            {
                return place;
            }
        }

        return rail.Waiting;
    }

    //@ ghost function MovedUp(queue: RailQueue, place: int, count: int, i: int): int32 requires 0 <= i < Room && 0 < count <= Room { if place <= i < count - 1 then queue[i + 1] else queue[i] }
    //@ requires 0 <= place < count <= Room
    //@ ensures forall i :: 0 <= i < Room ==> result[i] == MovedUp(queue, place, count, i)
    private static RailQueue ClosedQueue(RailQueue queue, int place, int count)
    {
        //@ invariant 0 <= ball < count <= Room
        //@ ensures forall i :: 0 <= i < Room ==> result[i] == MovedUp(queue, ball, count, i)
        //@ decreases Room - ball
        for (var ball = place; ball < count - 1; ball++)
        {
            queue[ball] = queue[ball + 1];
        }

        return queue;
    }

    /// <summary>A strike: the count to the next ball starts again.</summary>
    //@ requires Orderly(rail)
    //@ ensures Orderly(result)
    public static RailState Strike(RailState rail) => rail with { Ticks = 0 };

    //@ ghost function Closed(line: RailLine, number: int, count: int, i: int): RailBall requires 0 <= i < Room && 0 < count <= Room { if number <= i < count - 1 then Forward(line[i + 1], i) else line[i] }
    //@ lemma ClosedIsOrderly(rail: RailState, number: int, after: RailState) requires Orderly(rail) && 0 <= number < rail.Out && after.Out == rail.Out - 1 && after.Waiting == rail.Waiting && after.Ticks == rail.Ticks && (forall i :: 0 <= i < Room ==> after.Line[i] == Closed(rail.Line, number, rail.Out, i)) ensures Orderly(after) { forall i | 0 <= i < after.Out ensures InPlace(after.Line[i], i) { assert after.Line[i] == Closed(rail.Line, number, rail.Out, i); assert InPlace(rail.Line[i], i) && InPlace(rail.Line[i + 1], i + 1); } forall i, j | 0 <= i < j < after.Out ensures Follows(after.Line[i], after.Line[j]) { ClosedFollows(rail, number, after, i, j); } if after.Out > 0 { var last: int := after.Out - 1; assert after.Line[last] == Closed(rail.Line, number, rail.Out, last); assert InPlace(rail.Line[last], last) && InPlace(rail.Line[last + 1], last + 1); assert Follows(rail.Line[last], rail.Line[last + 1]); } }
    //@ lemma ClosedFollows(rail: RailState, number: int, after: RailState, i: int, j: int) requires Orderly(rail) && 0 <= number < rail.Out && 0 <= i < j < rail.Out - 1 && after.Line[i] == Closed(rail.Line, number, rail.Out, i) && after.Line[j] == Closed(rail.Line, number, rail.Out, j) ensures Follows(after.Line[i], after.Line[j]) { assert InPlace(rail.Line[i], i) && InPlace(rail.Line[i + 1], i + 1) && InPlace(rail.Line[j], j) && InPlace(rail.Line[j + 1], j + 1); assert Follows(rail.Line[i], rail.Line[j]) && Follows(rail.Line[i], rail.Line[i + 1]) && Follows(rail.Line[i], rail.Line[j + 1]) && Follows(rail.Line[j], rail.Line[j + 1]) && Follows(rail.Line[i + 1], rail.Line[j + 1]); }
    /// <summary>Takes a ball off the rail, back to the table; those behind it close up.</summary>
    //@ requires Orderly(rail) && 0 <= number < rail.Out
    //@ ensures Orderly(result) && result.Out == rail.Out - 1 && result.Waiting == rail.Waiting
    //@ by ClosedIsOrderly(rail, number, rail.(Line := ClosedUp(rail.Line, number, rail.Out), Out := rail.Out - 1))
    public static RailState Without(RailState rail, int number) =>
        rail with { Line = ClosedUp(rail.Line, number, rail.Out), Out = rail.Out - 1 };

    //@ requires 0 <= number < count <= Room && (forall i :: 0 <= i < count ==> InPlace(line[i], i))
    //@ ensures forall i :: 0 <= i < Room ==> result[i] == Closed(line, number, count, i)
    private static RailLine ClosedUp(RailLine line, int number, int count)
    {
        //@ invariant 0 <= ball < count <= Room && (forall i :: ball <= i < count ==> InPlace(line[i], i))
        //@ ensures forall i :: 0 <= i < Room ==> result[i] == Closed(line, ball, count, i)
        //@ decreases Room - ball
        for (var ball = number; ball < count - 1; ball++)
        {
            line[ball] = Forward(line[ball + 1], ball);
        }

        return line;
    }

    /// <summary>A ball that moves up to number <paramref name="to"/>: one that lies in its place goes on to the new one, one that still rolls rolls on.</summary>
    //@ requires 0 <= to < Room - 1
    private static RailBall Forward(RailBall ball, int to) => ball.X == PlaceOf(to + 1) ? ball with { X = PlaceOf(to) } : ball;
}
