namespace YPool.Common.Pool.Kernel;

/// <summary>How the balls stand at the start.</summary>
public static class Racks
{
    /// <summary>The spots of 8-ball, by ball: the cue ball's, then the triangle, with the 8 (ball 6) in its middle.</summary>
    public static System.ReadOnlySpan<int> EightX => [154, 393, 412, 412, 431, 431, 431, 450, 450, 450, 450, 469, 469, 469, 469, 469];

    public static System.ReadOnlySpan<int> EightY => [148, 149, 160, 138, 126, 172, 149, 137, 161, 115, 183, 126, 172, 103, 195, 149];

    /// <summary>The spots of 9-ball: the cue ball's, then the diamond, from its front, with its middle last.</summary>
    public static System.ReadOnlySpan<int> NineX => [154, 393, 412, 412, 431, 469, 431, 450, 450, 431];

    public static System.ReadOnlySpan<int> NineY => [148, 149, 160, 138, 126, 149, 172, 137, 161, 149];

    /// <summary>A ball of 9-ball starts less than this off its spot, to the right and down: a tenth of a pixel.</summary>
    public const int OffSpot = 6554;

    //@ ghost predicate IsOrder(spots: Numbers) { spots[0] == 0 && spots[1] == 1 && spots[9] == 9 && (forall i :: 0 <= i < 10 ==> 0 <= spots[i] <= 9) && (forall i, j :: 0 <= i < j < 10 ==> spots[i] != spots[j]) }
    //@ ghost predicate AreDraws(draws: Numbers) { forall i :: 2 <= i < 9 ==> 0 <= draws[i] < 9 - i }
    //@ ghost predicate AreOffSpot(off: Numbers) { off[0] == 0 && forall i :: 0 <= i < 10 ==> 0 <= off[i] < OffSpot }
    /// <summary>The balls of a new game of 8-ball, whatever stood there before.</summary>
    //@ requires 0 <= from <= Table.Count
    //@ ensures forall i :: 0 <= i < Table.Count ==> result[i] == if i < from then balls[i] else WholeShot.Resting(EightSpot(i))
    public static void EightBall(ref Balls balls, int from)
    {
        //@ invariant 0 <= ball <= Table.Count
        //@ ensures forall i :: 0 <= i < Table.Count ==> result[i] == if i < ball then balls[i] else WholeShot.Resting(EightSpot(i))
        //@ decreases Table.Count - ball
        for (var ball = from; ball < Table.Count; ball++)
        {
            balls[ball] = WholeShot.Resting(EightSpot(ball));
        }
    }

    //@ requires 0 <= ball < Table.Count
    public static Vec EightSpot(int ball) => new(EightX[ball] << 16, EightY[ball] << 16);

    /// <summary>
    /// The balls of a new game of 9-ball: each on the spot <paramref name="spots"/> gives it, and as far off it as
    /// <paramref name="right"/> and <paramref name="down"/> say. Balls 10 to 15 aren't in the game.
    /// </summary>
    //@ requires 0 <= from <= Table.Count && IsOrder(spots) && AreOffSpot(right) && AreOffSpot(down)
    //@ ensures forall i :: 0 <= i < Table.Count ==> result[i] == if i < from then balls[i] else NineBallAt(i, spots, right, down)
    public static void NineBall(ref Balls balls, in Numbers spots, in Numbers right, in Numbers down, int from)
    {
        //@ invariant 0 <= ball <= Table.Count && IsOrder(spots) && AreOffSpot(right) && AreOffSpot(down)
        //@ ensures forall i :: 0 <= i < Table.Count ==> result[i] == if i < ball then balls[i] else NineBallAt(i, spots, right, down)
        //@ decreases Table.Count - ball
        for (var ball = from; ball < Table.Count; ball++)
        {
            balls[ball] = NineBallAt(ball, spots, right, down);
        }
    }

    //@ requires 0 <= ball < Table.Count && IsOrder(spots) && AreOffSpot(right) && AreOffSpot(down)
    private static Ball NineBallAt(int ball, in Numbers spots, in Numbers right, in Numbers down) =>
        ball >= 10
            ? WholeShot.Resting(new Vec(0, 0)) with { Pocket = Table.Absent }
            : WholeShot.Resting(new Vec((NineX[spots[ball]] << 16) + right[ball], (NineY[spots[ball]] << 16) + down[ball]));

    /// <summary>Each ball on the spot with its own number.</summary>
    //@ ensures IsOrder(result) && forall i :: 0 <= i < 10 ==> result[i] == i
    public static Numbers InOrder()
    {
        var spots = default(Numbers);

        //@ invariant 0 <= ball <= 10 && forall i :: 0 <= i < ball ==> spots[i] == i
        //@ ensures forall i :: 0 <= i < 10 ==> result[i] == i
        //@ decreases 10 - ball
        for (var ball = 0; ball < 10; ball++)
        {
            spots[ball] = ball;
        }

        return spots;
    }

    /// <summary>
    /// Which spot each ball of 9-ball gets: the 1 in front, the 9 in the middle, and balls 2 to 8 shuffled by
    /// <paramref name="draws"/>, where ball i's is one of 9 - i numbers from 0, each as likely.
    /// </summary>
    //@ requires IsOrder(spots) && AreDraws(draws) && 2 <= from <= 9
    //@ ensures IsOrder(result)
    //@ decreases 9 - from
    public static Numbers Shuffled(Numbers spots, in Numbers draws, int from)
    {
        if (from == 9)
        {
            return spots;
        }

        return Shuffled(Swapped(spots, from, from + draws[from]), draws, from + 1);
    }

    //@ requires IsOrder(spots) && 2 <= one <= other <= 8
    //@ ensures IsOrder(result) && result[one] == spots[other] && result[other] == spots[one] && forall i :: 0 <= i < 10 && i != one && i != other ==> result[i] == spots[i]
    private static Numbers Swapped(Numbers spots, int one, int other)
    {
        var first = spots[one];
        spots[one] = spots[other];
        spots[other] = first;

        return spots;
    }
}
