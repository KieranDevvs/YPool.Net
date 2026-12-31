namespace YPool.Common.Pool.Kernel;

/// <summary>What a table was opened with. It never changes.</summary>
/// <param name="Kind">Which rules its games go by.</param>
/// <param name="Training">It has one seat, to practise at.</param>
/// <param name="Rated">Its games count towards the players' ratings.</param>
/// <param name="Timer">The seconds for a shot, or 0 for an untimed table.</param>
/// <param name="Forfeits">A player who keeps the other waiting can be made to forfeit.</param>
public readonly record struct TableSettings(GameKind Kind, bool Training, bool Rated, int Timer, bool Forfeits);
