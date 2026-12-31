namespace YPool.Data;

/// <summary>A screen has signed in.</summary>
/// <param name="Name">The account.</param>
/// <param name="SessionToken">What the screen shows the game server.</param>
/// <param name="RecoveryCode">A new <see cref="Data.RecoveryCode"/>, which nobody will ever see again; null if there is none to show.</param>
public sealed record SessionTicket(string Name, string SessionToken, string? RecoveryCode = null);
