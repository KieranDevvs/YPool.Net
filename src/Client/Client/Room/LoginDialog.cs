using System;
using System.Linq;
using YPool.Client.Drawing;
using YPool.Client.Core.Text;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Room;

/// <summary>
/// Java <c>AppletLoginDialog</c>: sign in, register or change password. Java showed a native AWT dialog; this is a
/// toolkit dialog over the room, styled like the room's other dialogs (Game Options, the yes/no questions): grey,
/// a navy title bar, the toolkit's radio buttons, text boxes and buttons. The fields not used by the chosen form
/// keep their space, as Java's grid did, so the dialog doesn't change size.
/// </summary>
public sealed class LoginDialog : YahooDialog, ILoginView
{
    private const int FieldCount = 4;
    private const int FieldWidth = 150;
    private const int MessageWidth = 280;

    /// <summary>The dialog's rows: the welcome line, the three choices and the message come first.</summary>
    private const int FirstFieldRow = 5;

    private readonly UiMessages _text;
    private readonly bool _asciiLabels;
    private readonly YahooLabel _message;
    private readonly YahooLabel _primaryCaption;
    private readonly YahooLabel[] _labels = new YahooLabel[FieldCount];
    private readonly YahooTextBox[] _fields = new YahooTextBox[FieldCount];

    /// <summary>Each field's row: card 0 is empty (the field isn't used by this form), card 1 the label and box.</summary>
    private readonly YahooControl[] _rows = new YahooControl[FieldCount];

    private bool _shown;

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

        // One choice per line, as Game Options lists its games.
        Add(SignInChoice, 17, 0, 0, 2, 1, 0, 1);
        Add(RegisterChoice, 17, 0, 0, 2, 1, 0, 2);
        Add(ChangePasswordChoice, 17, 0, 0, 2, 1, 0, 3);

        _message = new YahooLabel("", YahooLabel.AlignLeft, MessageWidth);
        _message.SetFont(0, Font.Bold, 12);
        Add(_message, 17, 0, 0, 2, 1, 0, 4);

        // Each label, and the primary button, is as wide as its longest caption in any form, so switching forms
        // doesn't clip a caption (the dialog is laid out once).
        var labelWidth = Widest(
            ControlText("user_name", "User Name"), ControlText("password", "Password"),
            ControlText("confirm_password", "Confirm Password"), ControlText("email", "Email"),
            ControlText("invite_code", "Invite Code"), ControlText("current_password", "Current Password"),
            ControlText("new_password", "New Password"), ControlText("confirm_new_password", "Confirm New Password"));

        for (var i = 0; i < FieldCount; i++)
        {
            _labels[i] = new YahooLabel("", YahooLabel.AlignLeft, labelWidth);
            _fields[i] = new YahooTextBox(timers, FieldWidth);
            var row = new YahooControl(0);
            row.Add(_labels[i], 17, 0, 1, 1, 1, 0, 0);
            row.Add(_fields[i], 13, 0, 0, 1, 1, 1, 0);
            _rows[i] = new YahooControl(2);
            _rows[i].Add(new YahooControl(), 0);
            _rows[i].Add(row, 1);
            _rows[i].ShowCard(1);
            Add(_rows[i], 17, 2, 0, 2, 1, 0, FirstFieldRow + i);
        }

        _fields[1].EchoChar = '*';
        _fields[2].EchoChar = '*';

        var buttonWidth = Widest(
            ControlText("enter_room", "Enter Room"), ControlText("create_account", "Create Account"),
            ControlText("update_password", "Update Password"));
        _primaryCaption = new YahooLabel("", YahooLabel.AlignCenter, buttonWidth);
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

    /// <summary>Enter Room, Create Account or Update Password.</summary>
    public YahooButton PrimaryButton { get; }

    public YahooButton CancelButton { get; }

    /// <summary>The title bar's text.</summary>
    public string Title => TitleLabel.Caption;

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
    }

    public void SetMessage(string? message)
    {
        _message.SetCaption(message ?? ControlText("please_sign_in", "Please sign in"));
        Invalidate();
    }

    public void SetUsername(string? name) => _fields[0].SetText(name ?? "");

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
        SignInChoice.SetChecked(mode == LoginMode.SignIn);
        RegisterChoice.SetChecked(mode == LoginMode.Register);
        ChangePasswordChoice.SetChecked(mode == LoginMode.ChangePassword);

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
            default:
                _labels[1].SetCaption(ControlText("current_password", "Current Password"));
                _labels[2].SetCaption(ControlText("new_password", "New Password"));
                _labels[3].SetCaption(ControlText("confirm_new_password", "Confirm New Password"));
                PrimaryButton.SetCaption(ControlText("update_password", "Update Password"));
                ShowFields(4);
                break;
        }

        // The last field is a password only when it confirms the new one.
        _fields[3].EchoChar = mode == LoginMode.ChangePassword ? '*' : '\0';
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
