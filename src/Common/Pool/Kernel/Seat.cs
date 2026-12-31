namespace YPool.Common.Pool.Kernel;

/// <summary>One of a table's two seats. Times are in milliseconds.</summary>
/// <param name="Sitter">Who is sitting in it, or <see cref="TableRules.Nobody"/>.</param>
/// <param name="Owner">Whose it is in the game that is running: whoever last sat there since it started. Nobody when none is.</param>
/// <param name="Pressed">When its sitter pressed start against the player opposite, or -1.</param>
/// <param name="Confirmed">Its owner's table has confirmed the start of the game.</param>
/// <param name="Kept">How long its owner has kept the other player waiting.</param>
/// <param name="Request">The number of its owner's open request to cancel, or 0.</param>
/// <param name="ToLeave">They asked so that they could leave.</param>
/// <param name="Refused">They were refused, and can't ask again until another shot has been struck.</param>
public readonly record struct Seat(int Sitter, int Owner, long Pressed, bool Confirmed, long Kept, int Request, bool ToLeave, bool Refused);
