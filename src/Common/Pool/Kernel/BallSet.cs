namespace YPool.Common.Pool.Kernel;

/// <summary>Sets of balls, a bit for each ball by its index (0 to 31).</summary>
public static class BallSet
{
    public const uint None = 0u;

    //@ requires 0 <= ball < 32
    //@ opaque
    public static bool Has(uint balls, int ball) => ((balls >> ball) & 1u) != 0u;

    /// <summary>Just <paramref name="ball"/>.</summary>
    //@ requires 0 <= ball < 32
    //@ opaque
    public static uint Only(int ball) => 1u << ball;

    //@ opaque
    public static bool IsEmpty(uint balls) => balls == 0u;

    /// <summary>The balls in both sets.</summary>
    //@ opaque
    public static uint Both(uint first, uint second) => first & second;

    /// <summary>The balls in either set.</summary>
    //@ opaque
    public static uint Either(uint first, uint second) => first | second;

    /// <summary>The balls in the first set and not in the second.</summary>
    //@ opaque
    public static uint Without(uint balls, uint removed) => balls & ~removed;

    /// <summary>The lowest ball of a set, as a set (none of none).</summary>
    //@ opaque
    public static uint Lowest(uint balls) => balls & (~balls + 1u);

    //@ opaque
    public static bool Same(uint first, uint second) => first == second;

    /// <summary>The two sets have a ball in common.</summary>
    public static bool Meet(uint first, uint second) => !IsEmpty(Both(first, second));
}
