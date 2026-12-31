using YPool.Client.Core.Room;

namespace YPool.Client.Core.Accounts;

/// <summary>Result of an account request: credentials for the game server, or an error message.</summary>
/// <param name="Success">It went well.</param>
/// <param name="Credentials">What the game server lets the player in with.</param>
/// <param name="Message">What there is to say about it.</param>
/// <param name="RecoveryCode">The account's new recovery code, to be shown to the player, as nobody can ever show it again.</param>
public sealed record AccountResponse(bool Success, GameCredentials? Credentials, string? Message, string? RecoveryCode = null);
