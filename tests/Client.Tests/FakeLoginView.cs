using System;
using YPool.Client.Room;

namespace YPool.Client.Tests;

/// <summary>A login dialog that records what the room asked of it.</summary>
internal sealed class FakeLoginView : ILoginView
{
    public event Action<LoginMode, string[]>? Submitted;

    public event Action? Cancelled;

    public string? Message { get; private set; }

    public bool Open { get; private set; }

    public void SetBusy(bool busy)
    {
    }

    public void SetMessage(string? message) => Message = message;

    public void SetUsername(string? name)
    {
    }

    public void ShowSignIn()
    {
    }

    public void ShowRegister()
    {
    }

    public void ShowChangePassword()
    {
    }

    void ILoginView.Open() => Open = true;

    public void HideDialog() => Open = false;

    public void Submit(LoginMode mode, params string[] fields) => Submitted?.Invoke(mode, fields);

    public void Cancel() => Cancelled?.Invoke();
}
