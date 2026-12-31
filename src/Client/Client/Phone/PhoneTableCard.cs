using System.Collections.Generic;

namespace YPool.Client.Phone;

/// <summary>A table in the room's list.</summary>
/// <param name="Number">Its number.</param>
/// <param name="Options">What is played there, and how.</param>
/// <param name="Seats">Who sits there.</param>
/// <param name="Watching">Who is there without a seat.</param>
/// <param name="Join">The seat that we may take, or null.</param>
/// <param name="MayWatch">We may come and watch.</param>
/// <param name="IsOurs">We are there already.</param>
public sealed record PhoneTableCard(int Number, string Options, IReadOnlyList<PhonePlayer?> Seats, string Watching, int? Join, bool MayWatch, bool IsOurs);
