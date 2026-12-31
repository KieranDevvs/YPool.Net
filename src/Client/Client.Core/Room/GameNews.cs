namespace YPool.Client.Core.Room;

/// <summary>How a game of ours, or one we watched, ended. It may have ended while we were away.</summary>
/// <param name="Table">The number of its table.</param>
/// <param name="Player0">Who last sat in seat 0 before it ended.</param>
/// <param name="Player1">The same for seat 1.</param>
/// <param name="Winner">The seat that won, or -1 if the game was cancelled.</param>
/// <param name="Rated">It counts towards both players' ratings.</param>
public sealed record GameNews(int Table, string Player0, string Player1, int Winner, bool Rated)
{
    /// <summary>Who won, or null.</summary>
    public string? WinnerName => Winner switch
    {
        0 => Player0,
        1 => Player1,
        _ => null,
    };
}
