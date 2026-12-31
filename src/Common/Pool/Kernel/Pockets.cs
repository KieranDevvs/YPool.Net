using System;

namespace YPool.Common.Pool.Kernel;

/// <summary>The six pockets. A ball drops into one when its path comes within 14 px of the pocket's centre, exactly.</summary>
public static class Pockets
{
    public const int Count = 6;

    /// <summary>No pocket.</summary>
    public const int None = -1;

    /// <summary>The capture distance, in 16.16, squared.</summary>
    private const long CaptureSquared = (14L << 16) * (14L << 16);

    /// <summary>Each pocket's centre, in pixels (<c>PoolLayout.Slots</c>, in the same order).</summary>
    public static ReadOnlySpan<int> CentreX => [33, 272, 515, 515, 272, 33];

    public static ReadOnlySpan<int> CentreY => [33, 20, 33, 265, 278, 265];

    //@ requires 0 <= pocket < Count
    //@ ensures Cushions.Placed(result)
    public static Vec Centre(int pocket) => new(CentreX[pocket] << 16, CentreY[pocket] << 16);

    /// <summary>A place within the capture distance of this pocket's centre.</summary>
    //@ requires Cushions.Placed(place) && 0 <= pocket < Count
    public static bool Takes(int pocket, Vec place) => LengthSquared(Vectors.Less(Centre(pocket), place)) < CaptureSquared;

    /// <summary>A place no pocket takes a ball at.</summary>
    //@ requires Cushions.Placed(place)
    //@ ensures result <==> forall pocket :: 0 <= pocket < Count ==> !Takes(pocket, place)
    public static bool Clear(Vec place) =>
        !Takes(0, place) && !Takes(1, place) && !Takes(2, place) && !Takes(3, place) && !Takes(4, place) && !Takes(5, place);

    /// <summary>
    /// The straight path from <paramref name="from"/> to <paramref name="to"/> comes within the capture distance of this
    /// pocket's centre: at its start, at its end, or, if the centre is beside it, between them.
    /// </summary>
    //@ requires Cushions.Placed(from) && Cushions.Placed(to) && 0 <= pocket < Count
    public static bool Catches(int pocket, Vec from, Vec to)
    {
        var way = Vectors.Less(to, from);
        var centre = Vectors.Less(Centre(pocket), from);
        var along = Product(centre, way);
        var length = LengthSquared(way);

        if (along <= 0)
        {
            return LengthSquared(centre) < CaptureSquared;
        }

        if (along >= length)
        {
            return Takes(pocket, to);
        }

        var beside = Product(centre, new Vec(way.Y, -way.X));

        //@ by ProductWithin(beside, beside, 0x20_0000_0000_0000, 0x20_0000_0000_0000)
        //@ by ProductWithin(CaptureSquared, length, 0x1_0000_0000_0000, 0x20_0000_0000_0000)
        return (Int128)beside * beside < (Int128)CaptureSquared * length;
    }

    /// <summary>The first pocket that catches a ball on this path, or <see cref="None"/>.</summary>
    //@ requires Cushions.Placed(from) && Cushions.Placed(to)
    //@ ensures result == None || 0 <= result < Count
    //@ ensures result == None <==> forall pocket :: 0 <= pocket < Count ==> !Catches(pocket, from, to)
    //@ ensures result != None ==> Catches(result, from, to)
    public static int Catching(Vec from, Vec to) =>
        Catches(0, from, to) ? 0 : Catches(1, from, to) ? 1 : Catches(2, from, to) ? 2 : Catches(3, from, to) ? 3 : Catches(4, from, to) ? 4 : Catches(5, from, to) ? 5 : None;

    /// <summary>A vector's length squared, exactly.</summary>
    //@ requires Within(vector.X, 0x400_0000) && Within(vector.Y, 0x400_0000)
    //@ ensures 0 <= result <= 0x20_0000_0000_0000
    public static long LengthSquared(Vec vector) => Product(vector, vector);

    /// <summary>The product of two vectors, exactly.</summary>
    //@ requires Within(vector.X, 0x400_0000) && Within(vector.Y, 0x400_0000) && Within(other.X, 0x400_0000) && Within(other.Y, 0x400_0000)
    //@ ensures result == vector.X * other.X + vector.Y * other.Y
    //@ ensures Within(result, 0x20_0000_0000_0000)
    //@ by ProductWithin(vector.X, other.X, 0x400_0000, 0x400_0000)
    //@ by ProductWithin(vector.Y, other.Y, 0x400_0000, 0x400_0000)
    public static long Product(Vec vector, Vec other) => (long)vector.X * other.X + (long)vector.Y * other.Y;
}
