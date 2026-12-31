using System;
using YPool.Client.Core.Text;
using YPool.Client.Room;

namespace YPool.Client.Phone;

/// <summary>The sign-in form of a phone: the page shows it, in text boxes of its own that a password manager can fill.</summary>
public sealed class PhoneLogin(string? internationalCode) : ILoginView
{
    private readonly UiMessages _text = new(internationalCode);
    private LoginMode _mode = LoginMode.SignIn;
    private string _message = "";
    private string _name = "";
    private string? _code;
    private bool _isBusy;
    private int _clearings;

    public event Action<LoginMode, string[]>? Submitted;

    public event Action? Cancelled;

    public bool IsOpen { get; private set; }

    public PhoneLoginState State => new(_mode, _message, _name, _code, _isBusy, _clearings);

    /// <summary>The player has filled it in, or has the recovery code.</summary>
    /// <param name="fields">The boxes, in the order of <see cref="LoginDialog.Fields"/>.</param>
    public void Submit(string[] fields)
    {
        if (!_isBusy && fields.Length == 4)
        {
            // Should it be refused, the name is still there.
            _name = _mode == LoginMode.RecoveryCode ? _name : fields[0];
            Submitted?.Invoke(_mode, fields);
        }
    }

    public void Choose(LoginMode mode)
    {
        if (!_isBusy && _mode != LoginMode.RecoveryCode && mode != LoginMode.RecoveryCode)
        {
            Show(mode);
        }
    }

    public void Cancel()
    {
        Cancelled?.Invoke();
        HideDialog();
    }

    public void SetBusy(bool busy) => _isBusy = busy;

    public void SetMessage(string? message) => _message = message ?? _text.Get("please_sign_in", "Please sign in");

    public void SetUsername(string? name) => _name = name ?? "";

    public void ClearPasswords() => _clearings++;

    public void ShowSignIn() => Show(LoginMode.SignIn);

    public void ShowRegister() => Show(LoginMode.Register);

    public void ShowChangePassword() => Show(LoginMode.ChangePassword);

    public void ShowResetPassword() => Show(LoginMode.ResetPassword);

    public void ShowRecoveryCode(string code)
    {
        Show(LoginMode.RecoveryCode);
        _code = code;
    }

    public void Open() => IsOpen = true;

    public void HideDialog()
    {
        IsOpen = false;
        _code = null;
        ClearPasswords();
    }

    private void Show(LoginMode mode)
    {
        _mode = mode;
        _code = null;
    }
}
