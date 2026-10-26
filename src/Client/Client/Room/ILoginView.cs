using System;

namespace YPool.Client.Room;

/// <summary>The login dialog as the room drives it (Java <c>AppletLoginDialog</c>'s public methods).</summary>
public interface ILoginView
{
    event Action<LoginMode, string[]>? Submitted;

    event Action? Cancelled;

    void SetBusy(bool busy);

    void SetMessage(string? message);

    void SetUsername(string? name);

    void ShowSignIn();

    void ShowRegister();

    void ShowChangePassword();

    /// <summary>Shows the dialog (over the room).</summary>
    void Open();

    void HideDialog();
}
