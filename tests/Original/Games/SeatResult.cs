namespace YPool.Original.Games;

/// <summary>A seat's result in a finished game (the game-over message's bytes, and the game log's numbers).</summary>
public enum SeatResult : sbyte
{
    /// <summary>No result: a draw, or nobody in the seat.</summary>
    None = 0,
    Won = 1,
    Lost = 2,
}
