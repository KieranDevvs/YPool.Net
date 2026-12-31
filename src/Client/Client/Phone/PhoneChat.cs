using System.Collections.Generic;

namespace YPool.Client.Phone;

/// <summary>A chat.</summary>
/// <param name="Lines">The latest lines.</param>
/// <param name="Count">How many there have been, with those that are gone.</param>
public sealed record PhoneChat(IReadOnlyList<PhoneLine> Lines, int Count);
