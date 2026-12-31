using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using YPool.Client.Core.Text;
using YPool.Client.Room;
using YPool.Client.Table;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Phone;

/// <summary>
/// The client on a phone. The page (<see cref="IPhonePage"/>) shows the sign-in form, the room, what is round a table's game and every
/// question, in a size for fingers. This tells it what there is to show, and does what the player does there, through the same buttons,
/// boxes and controls that the windows on a computer have: the phone has no rules of its own.
/// </summary>
public sealed class PhoneScreen
{
    /// <summary>How often the page hears what is new, in milliseconds. Of what the player does it hears at once.</summary>
    private const int Pace = 100;

    private readonly RoomApplet _applet;
    private readonly IPhonePage _page;
    private readonly Func<IEnumerable<YahooFrame>> _windows;
    private readonly PhoneItems _items = new();
    private PhoneLogin? _login;
    private bool _hasStarted;
    private long _next;
    private string _shown = "";
    private (int Pull, Vec Mark) _shownCue = (-1, default);
    private PoolTableWindow? _table;

    /// <param name="applet">The room.</param>
    /// <param name="page">The page.</param>
    /// <param name="windows">The windows that are open, the front one first.</param>
    public PhoneScreen(RoomApplet applet, IPhonePage page, Func<IEnumerable<YahooFrame>> windows)
    {
        _applet = applet;
        _page = page;
        _windows = windows;
        applet.LoginViewFactory = (internationalCode, _) => _login = new PhoneLogin(internationalCode);
    }

    /// <summary>The client's clock ticks.</summary>
    public void Tick(long nowMilliseconds)
    {
        if (nowMilliseconds >= _next)
        {
            _next = nowMilliseconds + Pace;
            Show();
        }

        ShowCue();
    }

    /// <summary>Tells the page what there is to show, if that has changed.</summary>
    public void Show()
    {
        if (!_hasStarted)
        {
            _hasStarted = true;
            _page.Start(Words(), Pictures());
        }

        var state = JsonSerializer.Serialize(Describe(), PhoneJson.Default.PhoneState);

        if (state != _shown)
        {
            _shown = state;
            _page.Show(state);
        }
    }

    private void ShowCue()
    {
        if (_table is not { IsClosed: false, PoolArea: { Ready: true } area })
        {
            return;
        }

        var isOurs = _table.IsMyTurn();
        var view = isOurs ? Controls.ViewOf(area.Player.State) : _table.Client.Cue;
        var isShown = isOurs ? area.Player.IsAiming : _table.GetPool().IsAiming;
        var cue = (isShown ? view.Pull >> 16 : 0, view.Mark);

        if (cue != _shownCue)
        {
            _shownCue = cue;
            _page.ShowCue(cue.Item1, cue.Mark.X, cue.Mark.Y);
        }
    }

    /// <summary>The words that are on the page whatever goes on.</summary>
    private Dictionary<string, string> Words() => new()
    {
        ["language"] = _applet.InternationalCode,
        ["signIn"] = _applet.UiText("sign_in", "Sign In"),
        ["register"] = _applet.UiText("register", "Register"),
        ["changePassword"] = _applet.UiText("change_password", "Change Password"),
        ["forgotPassword"] = _applet.UiText("forgot_password", "Forgot Password"),
        ["userName"] = _applet.UiText("user_name", "User Name"),
        ["password"] = _applet.UiText("password", "Password"),
        ["confirmPassword"] = _applet.UiText("confirm_password", "Confirm Password"),
        ["currentPassword"] = _applet.UiText("current_password", "Current Password"),
        ["newPassword"] = _applet.UiText("new_password", "New Password"),
        ["confirmNewPassword"] = _applet.UiText("confirm_new_password", "Confirm New Password"),
        ["recoveryCode"] = _applet.UiText("recovery_code", "Recovery Code"),
        ["enterRoom"] = _applet.UiText("enter_room", "Enter Room"),
        ["createAccount"] = _applet.UiText("create_account", "Create Account"),
        ["updatePassword"] = _applet.UiText("update_password", "Update Password"),
        ["continue"] = _applet.UiText("continue", "Continue"),
        ["cancel"] = _applet.UiText("cancel", "Cancel"),
        ["showPassword"] = _applet.UiText("show_password", "Show password"),
        ["copy"] = _applet.UiText("copy", "Copy"),
        ["tables"] = _applet.UiText("tables", "Tables"),
        ["players"] = _applet.UiText("players", "Players"),
        ["chat"] = _applet.UiText("chat", "Chat"),
        ["room"] = _applet.UiText("back_to_room", "Back to the room"),
        ["yourTurn"] = _applet.UiText("your_turn", "Your turn"),
        ["noTables"] = _applet.UiText("no_tables", "There are no tables yet. Create the first."),
        ["fullScreen"] = _applet.UiText("full_screen", "Full screen"),
        ["leaveFullScreen"] = _applet.UiText("leave_full_screen", "Leave full screen"),
        ["send"] = _applet.LookupString(TextId.PrivateChatSend),
        ["table"] = _applet.LookupString(TextId.TableColumn),
        ["watch"] = _applet.LookupString(TextId.Watch),
        ["join"] = _applet.LookupString(TextId.Join),
        ["done"] = _applet.LookupString(TextId.Done),
        ["reset"] = _applet.LookupString(TextId.Reset),
        ["english"] = _applet.LookupString(TextId.English),
        ["power"] = _applet.LookupString(TextId.Power),
        ["loginTitle"] = _applet.UiText("dialog_title", "Login"),
        ["name"] = _applet.LookupString(TextId.NameColumn),
        ["rating"] = _applet.LookupString(TextId.RatingColumn),
        ["tablesColumn"] = _applet.LookupString(TextId.TableNumberColumn),
        ["say"] = _applet.LookupString(TextId.Say),
        ["disconnected"] = _applet.LookupString(TextId.Disconnected),
        ["whoIsWatching"] = _applet.LookupString(TextId.WhoIsWatching),
    };

    /// <summary>The table's pictures that the page shows larger, by their names.</summary>
    private static Dictionary<string, string> Pictures() =>
        new[] { "english", "englishaim", "englishaimcenter", "typerb", "typerbs", "n1", "n2", "n3", "n4", "n5", "n6", "n7", "n8", "n9" }
            .ToDictionary(name => name, name => PhonePictures.AddressOf(ImageAssets.Load($"Pool/{name}")) ?? "");

    // ---- what there is ----

    /// <summary>What the page is to show now.</summary>
    public PhoneState Describe()
    {
        _items.Begin();
        _table = null;

        if (_applet.Closed)
        {
            _items.End();

            return new PhoneState(PhoneScreenKind.Left, null, null, null, []);
        }

        var windows = _windows().ToList();
        var front = windows.Find(window => window is RoomFrame or YahooTableFrame or ShotRecorderFrame) ?? _applet.Frame;
        _table = front is YahooTableFrame ? _applet.VisibleTables.OfType<PoolTableWindow>().FirstOrDefault(table => (table.Shell as TableTitle)?.Frame == front) : null;
        var login = front is RoomFrame && _login is { IsOpen: true } ? _login.State : null;
        var kind = login is not null ? PhoneScreenKind.Login : _table is not null ? PhoneScreenKind.Table
            : front is ShotRecorderFrame ? PhoneScreenKind.Window : PhoneScreenKind.Room;
        var state = new PhoneState(kind, login, kind == PhoneScreenKind.Room ? DescribeRoom() : null, _table is { } table ? DescribeTable(table) : null, DescribeSheets(windows, front));
        _items.End();

        return state;
    }

    private List<PhoneSheet> DescribeSheets(List<YahooFrame> windows, YahooFrame front)
    {
        var sheets = new List<PhoneSheet>();
        AddDialogs(sheets, front);

        // The front window is the last to be shown, over the others.
        foreach (var window in Enumerable.Reverse(windows).Where(window => window is not (RoomFrame or YahooTableFrame or ShotRecorderFrame) && window.Container is not null))
        {
            sheets.Add(new PhoneSheet(_items.NumberOf(window.Container!), window.Title, true, _items.Describe(window.Container!)));
            AddDialogs(sheets, window);
        }

        return sheets;
    }

    private void AddDialogs(List<PhoneSheet> sheets, YahooFrame window)
    {
        if (window.Container is { } container)
        {
            sheets.AddRange(PhoneItems.DialogsIn(container).Select(dialog => new PhoneSheet(_items.NumberOf(dialog), dialog.Title, false, _items.Describe(dialog.Body))));
        }
    }

    private PhoneRoom DescribeRoom() => new(
        _applet.Frame.Title,
        _applet.ConnectionStatusLabel.Caption,
        _applet.IsConnected,
        [.. _applet.TableList.Tables.Select(DescribeCard)],
        [.. _applet.IdList.Items.Select(item => item.Data).OfType<Id>().Select(id => Player(id, withTables: true))],
        Chat(_applet.ChatListBox),
        _items.Button(_applet.PlayNowButton),
        _items.Button(_applet.CreateTableButton),
        _applet.ReconnectButton is { } reconnect ? _items.Button(reconnect) : null,
        [.. new[] { _applet.OptionsButton, _applet.ExitButton }.OfType<YahooButton>().Select(_items.Button)]);

    private PhoneTableCard DescribeCard(RoomTable table)
    {
        int? free = null;

        for (var seat = table.SeatCount - 1; seat >= 0; seat--)
        {
            free = table.Sit[seat] is null && _applet.MayPlay(table, seat) ? seat : free;
        }

        return new PhoneTableCard(table.Number, table.OptionsText, [.. table.Sit.Take(table.SeatCount).Select(id => id is null ? null : Player(id))],
            string.Join(",", table.Ids.Where(id => !table.Sit.Contains(id)).Select(id => id.Caption)), free, _applet.MayWatch(table), table.Window is not null);
    }

    private PhonePlayer Player(Id id, bool withTables = false) => new(id.Name, id.Caption, id.RatingText, PictureOf(id.Avatar), PhoneItems.ColorOf(id.Color), PhoneItems.ColorOf(id.IdListItem?.Color),
        withTables ? string.Join(", ", id.Tables.OfType<RoomTable>().Select(table => $"{table.Number}")) : "", id.Name == _applet.MyId);

    private string? PictureOf(int avatar) =>
        avatar >= 0 && avatar < _applet.Avatars.Image.Length ? PhonePictures.AddressOf(_applet.Avatars.Image[avatar]) : null;

    private PhoneChat Chat(YahooListBox list) => new([.. list.Said.Select(line => PhoneItems.Line(line, PictureOf(line.Avatar)))], list.SaidCount);

    private PhoneTable DescribeTable(PoolTableWindow table)
    {
        var game = table.GetPool();
        var isMyTurn = game.Running && table.IsMyTurn();
        YahooButton?[] menu = [table.StandButton, table.InviteButton, table.BootButton, table.OptionsButton, table.HelpButton];
        YahooButton[] ways = table.MayAsk(TableCommandKind.CancelAlone) ? [table.EndAloneButton, table.ResignButton, table.QuitButton] : [table.ResignButton, table.QuitButton];
        var isTraining = game.Training;
        var items = new List<PhoneItem>(menu.OfType<YahooButton>().Where(button => !isTraining || button != table.InviteButton).Select(_items.Button));

        if (!table.ChangePrivacyComboBox.Disabled)
        {
            items.Add(new PhoneItem(PhoneItemKind.Tab, Text: _applet.LookupString(TextId.TableTypePanelTitle)));
            items.AddRange(_items.Describe(Wrap(table.ChangePrivacyComboBox)));
        }

        items.AddRange(_items.Describe(Wrap(table.SoundCheckBox)));

        return new PhoneTable(
            table.Number,
            (table.Shell as TableTitle)?.Frame?.Title ?? "",
            [.. Enumerable.Range(0, table.SeatCount).Select(seat => DescribeSeat(table, seat))],
            table.Container?.StatusLabel.Caption ?? "",
            game.Running,
            game.Running && table.MySitIndex >= 0,
            isMyTurn,
            isMyTurn && table.PoolArea.Player.IsAiming,
            table.HaveInitialTimePerMove() && game.Running && table.Client.ClockRunning ? (table.Client.ClockRemainingMilliseconds + 999) / 1000 : null,
            table.State.Settings.Timer,
            table.StartGameButton.IsEnabled ? _items.Button(table.StartGameButton) : null,
            isTraining && table.MayAsk(TableCommandKind.Rerack) && table.PoolArea.ResetButton is YahooButton reset ? _items.Button(reset) : null,
            items,
            [.. ways.Where(button => !isTraining || button != table.ResignButton).Select(_items.Button)],
            [.. table.Table.Ids.Select(id => Player(id))],
            Chat(table.Container!.ChatList));
    }

    private PhoneSeat DescribeSeat(PoolTableWindow table, int seat)
    {
        var game = table.GetPool();
        var sitter = table.Client.Seats[seat];
        var owner = table.Client.Room.NameOf(TableRules.SeatAt(table.State, seat).Owner);
        var name = sitter?.Name ?? (table.State.Settings.Rated ? owner : "");
        var player = name.Length == 0 ? null
            : _applet.GetId(name) is { } id ? Player(id) with { Picture = PictureOf(sitter is null ? id.Avatar : table.Client.SeatAvatars[seat]) }
            : new PhonePlayer(name, name, "", null, null, null, "", false);
        var sit = table.Sits[seat]?.SitButton;
        string? playing = null;

        if (game.Running && !game.Training)
        {
            playing = game.IsNineBall ? game.Turn == seat && game.TargetBall != Controls.NoBall ? $"{game.TargetBall}" : null
                : game.Turn == seat && game.TargetBall != Controls.NoBall ? $"{game.TargetBall}"
                : game.Group0 == BallGroup.None ? null
                : (game.Group0 == BallGroup.Solids) == (seat == 0) ? "solids" : "stripes";
        }

        return new PhoneSeat(player, player is not null && sitter is null, game.Running && game.Turn == seat, !game.Running && table.Client.SitBegin[seat], playing,
            sitter is null && sit is { IsEnabled: true } ? _items.Button(sit) : null);
    }

    /// <summary>What <paramref name="component"/> is in, without what else is there.</summary>
    private static YahooControl Wrap(YahooComponent component)
    {
        var alone = new YahooControl();
        alone.Children.Add(component);

        return alone;
    }

    // ---- what the player does ----

    /// <summary>The player has done something on the page.</summary>
    /// <param name="action">What they did.</param>
    /// <param name="target">What they did it to: a number that the page was given, or a name.</param>
    /// <param name="value">What they typed, or where a finger is.</param>
    public void Do(string action, string target, string value)
    {
        try
        {
            Act(action, target, value);
        }
        catch (Exception exception)
        {
            _applet.HandleError(exception);
        }

        if (action is not ("power" or "spin" or "key"))
        {
            Show();
        }

        ShowCue();
    }

    private void Act(string action, string target, string value)
    {
        var number = int.TryParse(target, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;

        switch (action)
        {
            case "submit":
                _login?.Submit(JsonSerializer.Deserialize(value, PhoneJson.Default.StringArray) ?? []);
                break;
            case "form":
                _login?.Choose(Enum.Parse<LoginMode>(value));
                break;
            case "cancel":
                _login?.Cancel();
                break;
            case "use":
                _items.Use(number, value);
                break;
            case "enter":
                _items.Enter(number);
                break;
            case "close":
                _items.Close(number);
                break;
            case "join":
                _applet.RoomClient?.JoinAndSit(number, int.Parse(value, CultureInfo.InvariantCulture));
                break;
            case "watch":
                _applet.JoinTable(number);
                break;
            case "open":
                ((_applet.Tables[number]?.Window as PoolTableWindow)?.Shell as TableTitle)?.Frame?.ToFront();
                break;
            case "room":
                _applet.Frame.ToFront();
                break;
            case "player":
                _applet.Information(target);
                break;
            case "say":
                Say(value);
                break;
            case "power":
                Hand(Spot.PowerBar, target, value);
                break;
            case "spin":
                Hand(Spot.SpinBall, target, value);
                break;
            case "key":
                _table?.PoolArea.Hands.OnKey(new KeyEvent(null, 0, value == "down" ? KeyEventKind.ActionPress : KeyEventKind.ActionRelease,
                    target == "left" ? KeyCode.Left : KeyCode.Right));
                break;
        }
    }

    /// <summary>In the chat of the table in front, or of the room.</summary>
    private void Say(string text)
    {
        if (text.Length > 0 && (_table is { } table ? table.Container?.ChatTextBox : _applet.ChatTextBox) is { } box)
        {
            box.SetText(text);
            box.DoEvent(new ActionEvent(box, text));
        }
    }

    /// <param name="on">The power bar or the spin ball.</param>
    /// <param name="target">Which finger.</param>
    /// <param name="value">What it does and where: <c>Press 0 0</c>, <c>Drag -3 12</c>, <c>Release 0 0</c>, <c>TakeAway 0 0</c>.</param>
    private void Hand(Spot on, string target, string value)
    {
        var parts = value.Split(' ');
        _table?.PoolArea.Hands.OnPhone(on, Enum.Parse<InputKind>(parts[0]), int.Parse(target, CultureInfo.InvariantCulture),
            int.Parse(parts[1], CultureInfo.InvariantCulture), int.Parse(parts[2], CultureInfo.InvariantCulture));
    }
}
