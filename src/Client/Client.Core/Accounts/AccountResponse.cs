using YPool.Client.Core.Room;

namespace YPool.Client.Core.Accounts;

/// <summary>Result of an account request: credentials for the game server, or an error message.</summary>
public sealed record AccountResponse(bool Success, GameCredentials? Credentials, string? Message);
