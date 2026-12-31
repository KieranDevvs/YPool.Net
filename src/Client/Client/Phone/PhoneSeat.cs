namespace YPool.Client.Phone;

/// <summary>A seat at a table.</summary>
/// <param name="Player">Who sits there, or whom it is kept for.</param>
/// <param name="IsAway">They aren't there.</param>
/// <param name="HasTurn">The game waits for them.</param>
/// <param name="IsReady">They have pressed Start Game.</param>
/// <param name="Playing">What they play for: <c>solids</c>, <c>stripes</c>, the number of a ball, or null.</param>
/// <param name="Sit">The button that takes the seat, while we may.</param>
public sealed record PhoneSeat(PhonePlayer? Player, bool IsAway, bool HasTurn, bool IsReady, string? Playing, PhoneItem? Sit);
