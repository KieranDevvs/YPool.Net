namespace YPool.Common.Pool.Kernel;

/// <summary>The random numbers for a rack, drawn afresh each time one may be needed. (Few are used.)</summary>
/// <param name="Order">For <see cref="Racks.Shuffled"/>: ball i's is one of 9 - i numbers from 0.</param>
/// <param name="Right">How far right of its spot each ball starts: less than <see cref="Racks.OffSpot"/>.</param>
/// <param name="Down">How far below it.</param>
/// <param name="Power">How the break's power varies: 1 to 65536.</param>
public readonly record struct Draws(Numbers Order, Numbers Right, Numbers Down, int Power);
