using System;

namespace YPool.Client.Room;

/// <summary>The login dialog as the room drives it.</summary>
public interface ILoginView
{
    event Action<LoginMode, string[]>? Submitted;

    event Action? Cancelled;

    void SetBusy(bool busy);

    void SetMessage(string? message);

    void SetUsername(string? name);

    /// <summary>Empties the password boxes.</summary>
    void ClearPasswords();

    void ShowSignIn();

    void ShowRegister();

    void ShowChangePassword();

    void ShowResetPassword();

    /// <summary>Shows a new recovery code until the player goes on (<see cref="Submitted"/>).</summary>
    void ShowRecoveryCode(string code);

    /// <summary>Shows the dialog (over the room).</summary>
    void Open();

    void HideDialog();
}
