namespace YPool.Common.Pool.Kernel;

/// <summary>How a game is racked, and how its break's power varies.</summary>
/// <param name="Spots">9-ball: the spot of each ball.</param>
/// <param name="Right">How far right of its spot each ball starts.</param>
/// <param name="Down">How far below it.</param>
/// <param name="Power">How the break's power varies: 1 to 65536.</param>
public readonly record struct Deal(Numbers Spots, Numbers Right, Numbers Down, int Power);
