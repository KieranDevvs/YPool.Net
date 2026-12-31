using System;
using System.Linq;
using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Room;

/// <summary>
/// Sign in, register, change password or reset a forgotten one. The original showed a native dialog; this is a
/// toolkit dialog over the room, styled like the room's other dialogs (Game Options, the yes/no questions): grey,
/// a navy title bar, the toolkit's radio buttons, text boxes and buttons. The fields not used by the chosen form
/// keep their space, as the original's grid did, so the dialog doesn't change size.
/// </summary>
public sealed class LoginDialog : YahooDialog, ILoginView
{
    private const int FieldCount = 4;
    private const int LeastFieldWidth = 150;

    /// <summary>A recovery code of the widest letter there is: the boxes have room for any.</summary>
    private const string WidestCode = "WWWWW-WWWWW-WWWWW-WWWWW";

    private const int MessageWidth = 280;

    /// <summary>The dialog's rows: the welcome line, the four choices and the message come first.</summary>
    private const int FirstFieldRow = 6;

    private readonly UiMessages _text;
    private readonly bool _asciiLabels;
    private readonly YahooLabel _message;
    private readonly YahooLabel _primaryCaption;
    private readonly YahooLabel[] _labels = new YahooLabel[FieldCount];
    private readonly YahooTextBox[] _fields = new YahooTextBox[FieldCount];

    /// <summary>Each field's row: card 0 is empty (the field isn't used by this form), card 1 the label and box.</summary>
    private readonly YahooControl[] _rows = new YahooControl[FieldCount];

    private bool _shown;

    /// <summary>What was in the first box before a recovery code took its place.</summary>
    private string? _userName;

    /// <param name="owner">What the dialog is shown over: the room.</param>
    /// <param name="timers">For the text boxes' carets.</param>
    /// <param name="internationalCode">The language (as the room's <c>intl</c> parameter).</param>
    /// <param name="room">The room's name, for the welcome line (<c>beginner_lounge</c>).</param>
    public LoginDialog(YahooControl owner, TimerEngine timers, string? internationalCode, string? room)
        : base(owner, new UiMessages(internationalCode).Get("dialog_title", "Login"))
    {
        _text = new UiMessages(internationalCode);
        var locale = UiMessages.Normalize(internationalCode);

        // The bundled fonts have no CJK or Hangul glyphs: those languages get English control labels.
        _asciiLabels = locale.StartsWith("ja", StringComparison.Ordinal) || locale.StartsWith("zh_cn", StringComparison.Ordinal)
            || locale.StartsWith("zh_tw", StringComparison.Ordinal) || locale.StartsWith("ko", StringComparison.Ordinal);

        Add(new YahooLabel(WelcomeLine(room)), 17, 0, 0, 2, 1, 0, 0);

        SignInChoice = new YahooCheckBox(ControlText("sign_in", "Sign In"), null, true);
        RegisterChoice = new YahooCheckBox(ControlText("register", "Register"), SignInChoice, false);
        ChangePasswordChoice = new YahooCheckBox(ControlText("change_password", "Change Password"), RegisterChoice, false);
        ResetPasswordChoice = new YahooCheckBox(ControlText("forgot_password", "Forgot Password"), ChangePasswordChoice, false);

        // One choice per line, as Game Options lists its games.
        Add(SignInChoice, 17, 0, 0, 2, 1, 0, 1);
        Add(RegisterChoice, 17, 0, 0, 2, 1, 0, 2);
        Add(ChangePasswordChoice, 17, 0, 0, 2, 1, 0, 3);
        Add(ResetPasswordChoice, 17, 0, 0, 2, 1, 0, 4);

        _message = new YahooLabel("", TextAlignment.Left, MessageWidth);
        _message.SetFont(0, FontStyle.Bold, 12);
        Add(_message, 17, 0, 0, 2, 1, 0, 5);

        // Each label, and the primary button, is as wide as its longest caption in any form, so switching forms
        // doesn't clip a caption (the dialog is laid out once).
        var labelWidth = Widest(
            ControlText("user_name", "User Name"), ControlText("password", "Password"),
            ControlText("confirm_password", "Confirm Password"), ControlText("email", "Email"),
            ControlText("invite_code", "Invite Code"), ControlText("current_password", "Current Password"),
            ControlText("new_password", "New Password"), ControlText("confirm_new_password", "Confirm New Password"),
            ControlText("recovery_code", "Recovery Code"));

        var fieldWidth = Math.Max(LeastFieldWidth, new YahooLabel(WidestCode).GetPreferredWidth());

        for (var i = 0; i < FieldCount; i++)
        {
            _labels[i] = new YahooLabel("", TextAlignment.Left, labelWidth);
            _fields[i] = new YahooTextBox(timers, fieldWidth);
            var row = new YahooControl(0);
            row.Add(_labels[i], 17, 0, 1, 1, 1, 0, 0);
            row.Add(_fields[i], 13, 0, 0, 1, 1, 1, 0);
            _rows[i] = new YahooControl(2);
            _rows[i].Add(new YahooControl(), 0);
            _rows[i].Add(row, 1);
            _rows[i].ShowCard(1);
            Add(_rows[i], 17, 2, 0, 2, 1, 0, FirstFieldRow + i);
        }

        _fields[2].EchoChar = '*';

        var buttonWidth = Widest(
            ControlText("enter_room", "Enter Room"), ControlText("create_account", "Create Account"),
            ControlText("update_password", "Update Password"), ControlText("continue", "Continue"));
        _primaryCaption = new YahooLabel("", TextAlignment.Center, buttonWidth);
        PrimaryButton = new YahooButton(_primaryCaption);
        CancelButton = new YahooButton(ControlText("cancel", "Cancel"));
        var buttons = new YahooControl(1);
        buttons.Add(PrimaryButton, 0, 0, 2);
        buttons.Add(CancelButton, 1, 0, 2);
        Add(buttons, 10, 0, 0, 2, 1, 0, FirstFieldRow + FieldCount);

        ApplyMode(LoginMode.SignIn);
    }

    /// <summary>The primary button (or Enter in a field): the form and its four fields.</summary>
    public event Action<LoginMode, string[]>? Submitted;

    public event Action? Cancelled;

    public LoginMode CurrentMode { get; private set; }

    public YahooCheckBox SignInChoice { get; }

    public YahooCheckBox RegisterChoice { get; }

    public YahooCheckBox ChangePasswordChoice { get; }

    public YahooCheckBox ResetPasswordChoice { get; }

    /// <summary>Enter Room, Create Account, Update Password or Continue.</summary>
    public YahooButton PrimaryButton { get; }

    public YahooButton CancelButton { get; }

    /// <summary>The primary button's caption.</summary>
    public string PrimaryCaption => _primaryCaption.Caption;

    /// <summary>The dialog is showing.</summary>
    public bool IsShowing => _shown;

    /// <summary>The message line (a prompt, progress or an error).</summary>
    public string Message => _message.Caption;

    /// <summary>The caption of each field (an unused field's is kept, but not shown).</summary>
    public string[] FieldLabels => [.. _labels.Select(label => label.Caption)];

    /// <summary>Which fields the current form shows.</summary>
    public bool[] FieldsShown => [.. _rows.Select(row => row.Card == 1)];

    /// <summary>The text boxes: user name, then the form's password fields (some hidden; see <see cref="FieldsShown"/>).</summary>
    public YahooTextBox[] Fields => _fields;

    public void ShowSignIn()
    {
        ApplyMode(LoginMode.SignIn);
        Focus(_fields[0].GetText().Length > 0 ? 1 : 0);
    }

    public void ShowRegister()
    {
        ApplyMode(LoginMode.Register);
        Focus(0);
    }

    public void ShowChangePassword()
    {
        ApplyMode(LoginMode.ChangePassword);
        Focus(0);
    }

    public void ShowResetPassword()
    {
        ApplyMode(LoginMode.ResetPassword);
        Focus(0);
    }

    public void ShowRecoveryCode(string code)
    {
        _userName ??= _fields[0].GetText();
        ApplyMode(LoginMode.RecoveryCode);
        _fields[0].SetText(code);
        Focus(0);
    }

    public void SetBusy(bool busy)
    {
        foreach (var field in _fields)
        {
            field.SetEnabled(!busy);
        }

        PrimaryButton.SetEnabled(!busy);
        SignInChoice.SetEnabled(!busy);
        RegisterChoice.SetEnabled(!busy);
        ChangePasswordChoice.SetEnabled(!busy);
        ResetPasswordChoice.SetEnabled(!busy);
    }

    public void SetMessage(string? message)
    {
        _message.SetCaption(message ?? ControlText("please_sign_in", "Please sign in"));
        Invalidate();
    }

    public void SetUsername(string? name)
    {
        _userName = null;
        _fields[0].SetText(name ?? "");
    }

    /// <summary>Whoever sits down here next must not find them filled in.</summary>
    public void ClearPasswords()
    {
        foreach (var field in _fields.Skip(1))
        {
            field.SetText("");
        }
    }

    public void Open()
    {
        if (!_shown)
        {
            Recentre();
            Show();
            _shown = true;
        }

        Owner.RequestUpdate();
        Focus(CurrentMode == LoginMode.SignIn && _fields[0].GetText().Length > 0 ? 1 : 0);
    }

    public void HideDialog()
    {
        if (_shown)
        {
            _shown = false;
            ClearPasswords();
            Close();
            Owner.RequestUpdate();
        }
    }

    public override bool OnActionEvent(ActionEvent uiEvent)
    {
        var argument = uiEvent.Argument;

        if (uiEvent.Target == PrimaryButton || _fields.Any(field => field == uiEvent.Target))
        {
            if (PrimaryButton.IsEnabled)
            {
                Submitted?.Invoke(CurrentMode, [.. _fields.Select(field => field.GetText())]);
            }

            return true;
        }

        if (uiEvent.Target == CancelButton)
        {
            Cancelled?.Invoke();
            HideDialog();

            return true;
        }

        if (uiEvent.Target == SignInChoice)
        {
            ShowSignIn();

            return true;
        }

        if (uiEvent.Target == RegisterChoice)
        {
            ShowRegister();

            return true;
        }

        if (uiEvent.Target == ChangePasswordChoice)
        {
            ShowChangePassword();

            return true;
        }

        if (uiEvent.Target == ResetPasswordChoice)
        {
            ShowResetPassword();

            return true;
        }

        return base.OnActionEvent(uiEvent);
    }

    /// <summary>The preferred width of a label showing the longest of <paramref name="captions"/>.</summary>
    private static int Widest(params string[] captions) => captions.Max(caption => new YahooLabel(caption).GetPreferredWidth());

    private string ControlText(string key, string fallback) => _asciiLabels ? fallback : _text.Get(key, fallback);

    /// <summary>"Welcome back. Enter Beginner Lounge.": the room's name with its words capitalised.</summary>
    private string WelcomeLine(string? room)
    {
        if (string.IsNullOrEmpty(room) || room == "undefined")
        {
            room = "the game room";
        }

        var words = room.Replace('_', ' ').Split(' ');
        var title = string.Join(" ", words.Select(word => word.Length == 0 ? word : $"{char.ToUpperInvariant(word[0])}{word[1..]}"));

        return _text.Get("welcome_back_enter_room", "Welcome back. Enter {0}.", title);
    }

    private void ApplyMode(LoginMode mode)
    {
        CurrentMode = mode;

        if (mode != LoginMode.RecoveryCode && _userName is { } name)
        {
            _fields[0].SetText(name);
            _userName = null;
        }

        SignInChoice.SetChecked(mode == LoginMode.SignIn);
        RegisterChoice.SetChecked(mode == LoginMode.Register);
        ChangePasswordChoice.SetChecked(mode == LoginMode.ChangePassword);
        ResetPasswordChoice.SetChecked(mode == LoginMode.ResetPassword);

        // A new recovery code has to be seen before anything else.
        foreach (var choice in new[] { SignInChoice, RegisterChoice, ChangePasswordChoice, ResetPasswordChoice })
        {
            choice.SetEnabled(mode != LoginMode.RecoveryCode);
        }

        _labels[0].SetCaption(ControlText("user_name", "User Name"));

        switch (mode)
        {
            case LoginMode.SignIn:
                _labels[1].SetCaption(ControlText("password", "Password"));
                _labels[2].SetCaption(ControlText("confirm_password", "Confirm Password"));
                _labels[3].SetCaption(ControlText("email", "Email"));
                PrimaryButton.SetCaption(ControlText("enter_room", "Enter Room"));
                ShowFields(2);
                break;
            case LoginMode.Register:
                _labels[1].SetCaption(ControlText("password", "Password"));
                _labels[2].SetCaption(ControlText("confirm_password", "Confirm Password"));
                _labels[3].SetCaption(ControlText("invite_code", "Invite Code"));
                PrimaryButton.SetCaption(ControlText("create_account", "Create Account"));
                _fields[2].SetText("");
                _fields[3].SetText("");
                ShowFields(3);
                break;
            case LoginMode.RecoveryCode:
                _labels[0].SetCaption(ControlText("recovery_code", "Recovery Code"));
                PrimaryButton.SetCaption(ControlText("continue", "Continue"));
                ShowFields(1);
                break;
            default:
                _labels[1].SetCaption(mode == LoginMode.ResetPassword
                    ? ControlText("recovery_code", "Recovery Code") : ControlText("current_password", "Current Password"));
                _labels[2].SetCaption(ControlText("new_password", "New Password"));
                _labels[3].SetCaption(ControlText("confirm_new_password", "Confirm New Password"));
                PrimaryButton.SetCaption(ControlText("update_password", "Update Password"));
                ShowFields(4);
                break;
        }

        // The last field is a password only when it confirms the new one. A recovery code is copied from paper: the player has to see it.
        var echo = mode == LoginMode.ResetPassword ? '\0' : '*';

        if (_fields[1].EchoChar != echo)
        {
            // What was typed as a password must not show now, nor a code pass for one.
            _fields[1].SetText("");
            _fields[1].EchoChar = echo;
        }

        _fields[3].EchoChar = mode is LoginMode.ChangePassword or LoginMode.ResetPassword ? '*' : '\0';
        Invalidate();
    }

    /// <summary>Shows the first <paramref name="count"/> fields (the rest keep their space), and Tab goes round them.</summary>
    private void ShowFields(int count)
    {
        for (var i = 0; i < FieldCount; i++)
        {
            _rows[i].ShowCard(i < count ? 1 : 0);
            _fields[i].TabTarget = _fields[(i + 1) % count];
        }
    }

    private void Focus(int field)
    {
        if (_shown)
        {
            _fields[field].RequestFocus(true);
        }
    }
}
