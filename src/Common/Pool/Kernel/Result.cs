namespace YPool.Common.Pool.Kernel;

/// <summary>What a game came to.</summary>
/// <param name="Table">The number of the table it was played at.</param>
/// <param name="Opening">Which opening of that table.</param>
/// <param name="Game">The number of the game there.</param>
/// <param name="Player0">Who last sat in seat 0 before it ended.</param>
/// <param name="Player1">The same for seat 1.</param>
/// <param name="Winner">The seat that won, or -1 when nobody did.</param>
/// <param name="Rated">It counts towards both players' ratings.</param>
public readonly record struct Result(int Table, int Opening, int Game, int Player0, int Player1, int Winner, bool Rated);
