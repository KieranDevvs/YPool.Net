using System.Collections.Generic;

namespace YPool.Client.Phone;

/// <summary>What a phone's screen shows.</summary>
/// <param name="Screen">Which screen it is.</param>
/// <param name="Login">The sign-in form, while it is open.</param>
/// <param name="Room">The room, unless a table is in front of it.</param>
/// <param name="Table">The table in front, if there is one.</param>
/// <param name="Sheets">The questions and small windows over it, the last one on top.</param>
public sealed record PhoneState(PhoneScreenKind Screen, PhoneLoginState? Login, PhoneRoom? Room, PhoneTable? Table, IReadOnlyList<PhoneSheet> Sheets);
