namespace YPool.Common.Pool.Kernel;

/// <summary>Where a ball's centre may be: inside the long cushions, or in a pocket's mouth, between its jaws.</summary>
public static class TableArea
{
    public const int Left = 45 << 16;
    public const int Top = 45 << 16;
    public const int Right = 503 << 16;
    public const int Bottom = 253 << 16;

    /// <summary>
    /// What a ball may be behind a long cushion by: 1/8 px. Rounding alone never puts it there, but one that slips by the tip of a
    /// jaw, all but along the cushion beside it, can get 1/16 px behind that before it meets it.
    /// </summary>
    public const int Slack = 8192;

    /// <summary>Inside the long cushions, by <paramref name="slack"/> at most over them.</summary>
    //@ requires 0 <= slack <= 0x1_0000
    public static bool Inside(Vec place, int slack) =>
        place.X >= Left - slack && place.X <= Right + slack && place.Y >= Top - slack && place.Y <= Bottom + slack;

    /// <summary>On the table: inside the long cushions or in a pocket's mouth, and not where a pocket takes a ball.</summary>
    //@ ensures result ==> Cushions.Placed(place) && Pockets.Clear(place)
    public static bool Lies(Vec place) =>
        place.X >= 19 << 16 && place.X <= 529 << 16 && place.Y >= 19 << 16 && place.Y <= 279 << 16
        && (Inside(place, Slack) || InMouth(place)) && Pockets.Clear(place);

    //@ requires Cushions.Placed(place)
    private static bool InMouth(Vec place) =>
        place.X <= 54 << 16 ? InCorner(place)
        : place.X >= 494 << 16 ? InCorner(place)
        : place.Y < Top ? (place.Y >= 37 << 16 ? Between(place, 20, 21) : Between(place, 16, 17))
        : (place.Y <= 261 << 16 ? Between(place, 18, 19) : Between(place, 10, 11));

    //@ requires Cushions.Placed(place)
    private static bool InCorner(Vec place) =>
        place.X <= 54 << 16
            ? (place.Y <= 54 << 16 ? Between(place, 6, 7) : place.Y >= 244 << 16 && Between(place, 8, 9))
            : (place.Y <= 54 << 16 ? Between(place, 14, 15) : place.Y >= 244 << 16 && Between(place, 12, 13));

    /// <summary>In front of both jaws, or no further behind than a ball still meets them from.</summary>
    //@ requires Cushions.Placed(place) && 0 <= first < CushionTables.Count && 0 <= second < CushionTables.Count
    private static bool Between(Vec place, int first, int second) =>
        Cushions.InFront(place, first) >= -CushionTables.Behind[first] && Cushions.InFront(place, second) >= -CushionTables.Behind[second];
}
