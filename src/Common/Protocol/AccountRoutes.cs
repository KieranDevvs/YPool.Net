namespace YPool.Common.Protocol;

/// <summary>
/// The web server's account endpoints, which the client posts its sign-in, registration, password change and password reset to.
/// Relative, so they can be resolved against the web server's address.
/// </summary>
public static class AccountRoutes
{
    public const string Login = "applet/login";

    public const string Register = "applet/register";

    public const string ChangePassword = "applet/change-password";

    /// <summary>Another password for a player who has forgotten theirs, with the account's recovery code.</summary>
    public const string ResetPassword = "applet/reset-password";

    /// <summary>
    /// A field that says that the client can show a recovery code (<c>1</c>): then the answer has one, <c>recovery=…</c>, when there is a new one.
    /// </summary>
    public const string WantsRecoveryCode = "recovery";
}
