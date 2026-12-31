namespace YPool.Common.Pool.Kernel;

/// <summary>A command, as it was sent. What it doesn't need is 0.</summary>
/// <param name="Kind">What is asked.</param>
/// <param name="Player">Who sent it.</param>
/// <param name="Opening">The opening of the table it is for.</param>
/// <param name="Game">The game it is for.</param>
/// <param name="Turn">The turn a move is for.</param>
/// <param name="Other">The player it is about: pressed against, forfeited, invited or booted.</param>
/// <param name="Choice">The seat, ball, pocket, group, privacy or request it names.</param>
/// <param name="ToLeave">Asking to cancel: so that they can leave.</param>
public readonly record struct TableCommand(TableCommandKind Kind, int Player, int Opening, int Game, int Turn, int Other, int Choice, bool ToLeave);
