namespace YPool.Common.Protocol;

/// <summary>
/// The web server's account endpoints, which the client posts its sign-in, registration and password change to.
/// Relative, so they can be resolved against the web server's address.
/// </summary>
public static class AccountRoutes
{
    public const string Login = "applet/login";

    public const string Register = "applet/register";

    public const string ChangePassword = "applet/change-password";
}
