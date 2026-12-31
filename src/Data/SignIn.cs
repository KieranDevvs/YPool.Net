using System;

namespace YPool.Data;

/// <summary>
/// One screen's sign-in: whoever shows its token is the account's player. It runs out <see cref="AccountService.SessionLifetime"/> after
/// it was last used.
/// </summary>
public sealed class SignIn
{
    /// <summary>
    /// The SHA-256 of what the client shows the game server (legacy <c>ycookie</c>), in hex: whoever gets to read the database can't sign in with it.
    /// </summary>
    public string Token { get; set; } = "";

    /// <summary>The account.</summary>
    public string Name { get; set; } = "";

    public DateTime ExpiresAt { get; set; }

    public Account? Account { get; set; }
}
