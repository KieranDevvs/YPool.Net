using System;
using YPool.Client.Core.Room;

namespace YPool.Client.Room;

/// <summary>What <see cref="AppletLogin"/> needs from the room applet it signs in for.</summary>
internal interface IAppletLoginHost
{
    /// <summary>The language the dialog is in.</summary>
    string InternationalCode { get; }

    /// <summary>An applet parameter (null if not set).</summary>
    string? GetParameter(string name);

    /// <summary>A text in the player's language, with <paramref name="arguments"/> for <c>{0}</c>, <c>{1}</c> and so on.</summary>
    string UiText(string key, string fallback, params ReadOnlySpan<string> arguments);

    /// <summary>The name to fill in on the dialog: the one in the current cookie (empty if none).</summary>
    string CookieName { get; }

    /// <summary>The applet's own login dialog, over the room (used when no factory is set).</summary>
    ILoginView CreateLoginDialog();

    /// <summary>The account server accepted the player: the credentials to enter the room with.</summary>
    void UseCredentials(GameCredentials credentials);

    /// <summary>The player closed the dialog without signing in.</summary>
    void SignInCancelled();

    /// <summary>Enters the room with the credentials.</summary>
    void ConnectToServer();
}
