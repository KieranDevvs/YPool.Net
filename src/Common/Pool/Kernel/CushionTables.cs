namespace YPool.Common.Pool.Kernel;

/// <summary>
/// The 22 cushions, as lines the centre of a ball can't cross: today's table (<c>PoolLayout.Obstacles</c>, in the same order),
/// worked out as whole numbers so that which side of a cushion a ball is on, and where it crosses, has no rounding in it.
/// </summary>
public static class CushionTables
{
    public const int Count = 22;

    /// <summary>Where each cushion starts, in pixels.</summary>
    public static System.ReadOnlySpan<int> FromX => [45, 52, 291, 503, 291, 52, 35, 43, 35, 43, 263, 280, 495, 503, 503, 495, 280, 263, 263, 280, 280, 263];

    public static System.ReadOnlySpan<int> FromY => [52, 253, 253, 52, 45, 45, 43, 35, 255, 263, 261, 261, 253, 245, 53, 45, 37, 37, 261, 261, 37, 37];

    /// <summary>The way it runs, in the smallest whole steps.</summary>
    public static System.ReadOnlySpan<int> AlongX => [0, 1, 1, 0, 1, 1, 1, 1, 1, 1, 2, -2, 1, 1, 1, 1, -2, 2, -11, 11, 11, -11];

    public static System.ReadOnlySpan<int> AlongY => [1, 0, 0, 1, 0, 0, 1, 1, -1, -1, 13, 13, 1, 1, -1, -1, -13, -13, -8, -8, 8, 8];

    /// <summary>The way it faces, square to that, in the same steps.</summary>
    public static System.ReadOnlySpan<int> FacingX => [1, 0, 0, -1, 0, 0, 1, -1, 1, -1, 13, -13, 1, -1, -1, 1, -13, 13, 8, -8, -8, 8];

    public static System.ReadOnlySpan<int> FacingY => [0, -1, -1, 0, 1, 1, -1, 1, 1, -1, -2, -2, -1, 1, -1, 1, 2, 2, -11, -11, 11, 11];

    /// <summary>How far along it ends, in its own steps.</summary>
    public static System.ReadOnlySpan<int> Length => [194, 200, 205, 194, 205, 200, 20, 20, 20, 20, 173, 173, 20, 20, 20, 20, 173, 173, 185, 185, 185, 185];

    /// <summary>The unit normal of the game, by which a ball bounces off.</summary>
    public static System.ReadOnlySpan<int> NormalX => [65536, 0, 0, -65536, 0, 0, 46345, -46345, 46345, -46345, 64776, -64776, 46345, -46345, -46345, 46345, -64776, 64776, 38557, -38557, -38557, 38557];

    public static System.ReadOnlySpan<int> NormalY => [0, -65536, -65536, 0, 65536, 65536, -46345, 46345, 46345, -46345, -9965, -9965, -46345, 46345, -46345, 46345, 9965, 9965, -53016, -53016, 53016, 53016];

    /// <summary>1/64 of a pixel along it: how far past an end a ball still hits it.</summary>
    public static System.ReadOnlySpan<int> Slack => [1024, 1024, 1024, 1024, 1024, 1024, 1448, 1448, 1448, 1448, 13469, 13469, 1448, 1448, 1448, 1448, 13469, 13469, 13928, 13928, 13928, 13928];

    /// <summary>How far behind its line a ball still meets it: 1/8 px, along the table for a side pocket's.</summary>
    public static System.ReadOnlySpan<int> Behind => [8192, 8192, 8192, 8192, 8192, 8192, 8192, 8192, 8192, 8192, 106496, 106496, 8192, 8192, 8192, 8192, 106496, 106496, 65536, 65536, 65536, 65536];

    /// <summary>Which end of a jaw lies on a long cushion's line: 0 the start, 1 the end, -1 neither.</summary>
    public static System.ReadOnlySpan<int> TipAt => [-1, -1, -1, -1, -1, -1, 1, 1, 1, 1, -1, -1, 0, 0, 0, 0, -1, -1, 1, 1, 1, 1];

    /// <summary>The way that long cushion faces.</summary>
    public static System.ReadOnlySpan<int> PastX => [0, 0, 0, 0, 0, 0, 1, 0, 1, 0, 0, 0, 0, -1, -1, 0, 0, 0, 0, 0, 0, 0];

    public static System.ReadOnlySpan<int> PastY => [0, 0, 0, 0, 0, 0, 0, 1, 0, -1, 0, 0, -1, 0, 0, 1, 0, 0, -1, -1, 1, 1];
}
