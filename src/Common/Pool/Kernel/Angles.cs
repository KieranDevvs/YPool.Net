namespace YPool.Common.Pool.Kernel;

/// <summary>
/// The game's trigonometry: angles in 16.16 radians, turned into table units (128 to a half turn) to look up. Only a cushion
/// bounce uses it, and it is part of how the game feels, so it is exactly what <c>PoolMath</c> does, rounding and all.
/// </summary>
public static class Angles
{
    public const int Pi = 0x3243f;
    public const int HalfPi = 0x19220;

    private const int UnitsPerPi = 0x800000;
    private const int QuarterTurn = 0x400000;

    /// <summary>The cosine of an angle of up to four turns.</summary>
    //@ requires Within(angle, 8 * Pi)
    //@ ensures Within(result, Unit)
    public static int Cos(int angle) => AngleTables.Cosines[TableIndex(ToUnits(angle) + 16384)];

    //@ requires Within(angle, 8 * Pi)
    //@ ensures Within(result, Unit)
    public static int Sin(int angle) => AngleTables.Cosines[TableIndex(ToUnits(angle) - QuarterTurn + 16384)];

    /// <summary>Which 512th of a turn, however many turns.</summary>
    //@ ensures 0 <= result < 512
    private static int TableIndex(int units)
    {
        var place = (units >> 15) % 512;

        return place < 0 ? place + 512 : place;
    }

    //@ requires Within(angle, 8 * Pi)
    //@ ensures Within(result, 0x3000_0000)
    //@ ensures Within(angle, HalfPi + 1) ==> Within(result, 0x40_0100)
    //@ reveal Fix.Times(), Fix.Over()
    //@ by ScaledWithin(angle, UnitsPerPi, Pi, HalfPi + 1, 0x40_0100)
    private static int ToUnits(int angle) => Fix.Over(Fix.Times(angle, UnitsPerPi), Pi);

    //@ requires Within(units, 0x100_0000)
    //@ ensures Within(result, 2 * Pi)
    //@ ensures Within(units, QuarterTurn) ==> Within(result, HalfPi + 1)
    //@ reveal Fix.Times(), Fix.Over()
    //@ by CutThenTimesWithin(units, UnitsPerPi, Pi, 0x100_0000, 2 * Unit, 2 * Pi)
    //@ by CutThenTimesWithin(units, UnitsPerPi, Pi, QuarterTurn, Unit / 2, HalfPi)
    private static int FromUnits(int units) => Fix.Times(Fix.Over(units, UnitsPerPi), Pi);

    /// <summary>The angle of (<paramref name="x"/>, <paramref name="y"/>), as the game has it.</summary>
    //@ requires Within(x, 0x4000_0000) && Within(y, 0x4000_0000)
    //@ ensures Within(result, 2 * Pi)
    public static int Of(int y, int x)
    {
        if (x == 0)
        {
            return y == 0 ? 0 : FromUnits(y > 0 ? QuarterTurn : -QuarterTurn);
        }

        var slope = ToUnits(OfSlope(Fix.Over(y, x)));
        var angle = (slope > 0 && y < 0) || (slope < 0 && y > 0) ? -slope : slope;

        if (x > 0)
        {
            return FromUnits(angle);
        }

        var turned = FromUnits(y >= 0 ? angle + UnitsPerPi : angle - UnitsPerPi);

        return turned >= 0 ? 2 * Pi - turned : -2 * Pi - turned;
    }

    /// <summary>The angle whose tangent is <paramref name="slope"/>, to the nearest table entry the search ends on.</summary>
    //@ ensures Within(result, HalfPi + 1)
    private static int OfSlope(int slope)
    {
        var low = slope >= 0 ? 0 : 128;
        var high = slope >= 0 ? 127 : 255;
        var middle = (low + high) / 2;

        //@ invariant 0 <= low <= middle <= high <= 255 && middle == (low + high) / 2
        //@ invariant if slope >= 0 then high <= 127 else low >= 128
        //@ ensures Within(result, HalfPi + 1)
        //@ decreases high - low
        while ((slope > AngleTables.Tangents[middle] && middle < high) || (slope < AngleTables.Tangents[middle] && middle > low))
        {
            if (slope > AngleTables.Tangents[middle])
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }

            middle = (low + high) / 2;
        }

        return FromUnits(slope >= 0 ? middle << 15 : (middle << 15) - UnitsPerPi);
    }

    /// <summary>The angle from <paramref name="vector"/> to <paramref name="other"/>, the short way round.</summary>
    //@ requires Within(vector.X, 0x4000_0000) && Within(vector.Y, 0x4000_0000) && Within(other.X, 0x4000_0000) && Within(other.Y, 0x4000_0000)
    //@ ensures Within(result, 2 * Pi)
    public static int Between(Vec vector, Vec other)
    {
        var difference = Of(other.Y, other.X) - Of(vector.Y, vector.X);

        return difference > Pi ? difference - 2 * Pi : difference < -Pi ? 2 * Pi + difference : difference;
    }

    /// <summary><paramref name="vector"/> turned by <paramref name="angle"/>.</summary>
    //@ requires Within(vector.X, 0x1000_0000) && Within(vector.Y, 0x1000_0000) && Within(angle, 8 * Pi)
    //@ ensures Within(result.X, Size(vector.X) + Size(vector.Y)) && Within(result.Y, Size(vector.X) + Size(vector.Y))
    public static Vec Turned(Vec vector, int angle)
    {
        var cos = Cos(angle);
        var sin = Sin(angle);

        return new Vec(Fix.Times(vector.X, cos) - Fix.Times(vector.Y, sin), Fix.Times(vector.X, sin) + Fix.Times(vector.Y, cos));
    }
}
