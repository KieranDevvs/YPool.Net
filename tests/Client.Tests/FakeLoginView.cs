using System;
using System.Collections.Generic;
using YPool.Client.Room;

namespace YPool.Client.Tests;

/// <summary>A login dialog that records what the room asked of it.</summary>
internal sealed class FakeLoginView : ILoginView
{
    public event Action<LoginMode, string[]>? Submitted;

    public event Action? Cancelled;

    public string? Message { get; private set; }

    public bool Open { get; private set; }

    public bool Busy { get; private set; }

    /// <summary>Every call the room made, in order (e.g. <c>SetMessage Signing in...</c>, <c>ShowSignIn</c>).</summary>
    public List<string> Calls { get; } = [];

    public void SetBusy(bool busy)
    {
        Busy = busy;
        Calls.Add($"SetBusy {busy}");
    }

    public void SetMessage(string? message)
    {
        Message = message;
        Calls.Add($"SetMessage {message}");
    }

    public void SetUsername(string? name) => Calls.Add($"SetUsername {name}");

    public void ClearPasswords() => Calls.Add("ClearPasswords");

    public void ShowSignIn() => Calls.Add("ShowSignIn");

    public void ShowRegister() => Calls.Add("ShowRegister");

    public void ShowChangePassword() => Calls.Add("ShowChangePassword");

    public void ShowResetPassword() => Calls.Add("ShowResetPassword");

    public void ShowRecoveryCode(string code) => Calls.Add($"ShowRecoveryCode {code}");

    void ILoginView.Open()
    {
        Open = true;
        Calls.Add("Open");
    }

    public void HideDialog()
    {
        Open = false;
        Calls.Add("HideDialog");
    }

    public void Submit(LoginMode mode, params string[] fields) => Submitted?.Invoke(mode, fields);

    public void Cancel() => Cancelled?.Invoke();
}
