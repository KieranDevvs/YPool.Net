namespace YPool.Data;

/// <summary>What the game server needs about a player when they enter a room (legacy <c>YahooProfileId.updateValues</c>).</summary>
public sealed record PlayerSnapshot(
    string Name,
    byte Avatar,
    long Flags,
    int MoreFlags,
    string Ip,
    int Rating,
    int TotalGames,
    BanSnapshot? Ban);
