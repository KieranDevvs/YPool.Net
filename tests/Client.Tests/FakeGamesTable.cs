using System.Collections.Generic;
using System.Linq;
using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Room;
using YPool.Client.Table;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;
using YPool.Common.Games;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Tests;

/// <summary>
/// Stands in for the pool drawing's popups (the table colour and cue control editors): paints nothing while hidden.
/// </summary>
file sealed class EditorPlaceholder : YahooComponent
{
    public EditorPlaceholder(int width, int height)
        : base(true, width, height)
    {
        // As the original editors: hidden and out of hit testing.
        Clipped = false;
        HitTestDisabled = true;
    }

    public override void Paint(YahooGraphics g)
    {
        if (!Clipped)
        {
            return;
        }

        g.SetColor(RgbColor.Yellow);
        g.FillRectangle(0, 0, Width, Height);
    }
}

/// <summary>
/// A test stand-in for the lead's PoolTableWindow: builds the table window content as the original pool table did
/// in its setup (with placeholders for the pool area and its English control) and ports the bits of the original
/// table state logic the scenes need (sitting, host, status line, buttons).
/// Commands sent are recorded in <see cref="Sent"/>.
/// </summary>
internal sealed class FakeGamesTable : IGamesTable, IGameHandler
{
    public sealed record SeatPlace(int X, int Y, RgbColor Background);

    private readonly string[] _statusPerSeat;
    private readonly string[] _statusPerSeatHigh;
    private readonly bool[] _statusLocked;
    private readonly int[] _avatars;
    private int _freeSeats;
    private readonly string _waitingText;

    public FakeGamesTable(RoomApplet applet, int number, IReadOnlyDictionary<string, string> properties,
        (int Width, int Height, RgbColor Background) area, (int X, int Y) areaOrigin, SeatPlace[] seats,
        (int Width, int Height)? english = null)
    {
        Applet = applet;
        Number = number;
        Properties = properties;

        SeatCount = applet.TableSettings.IsTraining(properties);
        Game = new TestGame();
        Game.Initialize(properties, this, SeatCount);

        Sits = new SitContainer?[SeatCount];
        SitId = new Id?[SeatCount];
        _avatars = new int[SeatCount];
        Listeners.Add(new SaveCancel(this));

        // ---- the pool table's controls ----
        GhostStyleComboBox = new YahooComboBox(applet.TimerHandler);

        foreach (var ghostStyle in new[] { "White", "Green", "Red", "Ghost" })
        {
            GhostStyleComboBox.AddItem(ghostStyle);
        }

        TableColorComboBox = new YahooComboBox(applet.TimerHandler);

        foreach (var colorName in TableColorNames)
        {
            TableColorComboBox.AddItem(colorName);
        }

        TableColorEditor = new EditorPlaceholder(236, 128);
        CueControlsButton = new YahooButton("Adjust");
        CueControlEditor = new EditorPlaceholder(252, 150);

        // ---- the game table's controls ----
        if (applet.NoPopupTables)
        {
            Listeners.Add(new TableTitle(this));
        }
        else
        {
            Listeners.Add(new TableControler(this));
        }

        foreach (var listener in Listeners)
        {
            listener.Initialize();
        }

        Container = new PoolControlContainer(this);
        _freeSeats = SeatCount;
        _statusPerSeat = new string[SeatCount + 1];
        _statusPerSeatHigh = new string[SeatCount + 1];
        _statusLocked = new bool[SeatCount + 1];
        SitBegin = new bool[SeatCount];

        for (var j = 0; j < SeatCount + 1; j++)
        {
            _statusPerSeat[j] = _statusPerSeatHigh[j] = "";
        }

        ResignButton = new YahooButton("Resign");
        ChangePrivacyComboBox = new YahooComboBox(applet.TimerHandler);
        ChangePrivacyComboBox.AddItem(applet.LookupString(TextId.Public));
        ChangePrivacyComboBox.AddItem(applet.LookupString(TextId.Protected));

        if (applet.GetParameter("isladder") is null)
        {
            ChangePrivacyComboBox.AddItem(applet.LookupString(TextId.Private));
        }

        ChangePrivacyComboBox.SetEnabled(false);

        SoundCheckBox = new YahooCheckBox(applet.LookupString(TextId.Sound), null, applet.SoundEnabled());
        HelpButton = new YahooButton(applet.LookupString(TextId.Help));
        StartGameButton = new YahooButton(applet.LookupString(TextId.StartGame));
        AutoButton = new YahooButton(applet.LookupString(TextId.PlayRobot));
        StandButton = new YahooButton(applet.NoPopupTables ? applet.LookupString(TextId.StandUp) : applet.LookupString(TextId.Swap));
        BootButton = new YahooButton(applet.LookupString(TextId.Boot));
        QuitButton = new YahooButton(applet.LookupString(TextId.Quit));
        InviteButton = new YahooButton(applet.LookupString(TextId.Invite));

        StandButton.SetEnabled(false);
        InviteButton.SetEnabled(false);
        StartGameButton.SetEnabled(false);
        AutoButton.SetEnabled(false);
        BootButton.SetEnabled(false);

        TableSideTabColorBackground = applet.GetYahooColor("yahoo.games.table_side_tabcolor_bg", 0x006699);
        TableSideTabColorForeground = applet.GetYahooColor("yahoo.games.table_side_tabcolor_fg", 0xffffff);

        // ---- the pool area (a placeholder holding the seats) ----
        var poolArea = new YahooControl(area.Width, area.Height);
        poolArea.SetBackColor(area.Background);
        GameArea = poolArea;

        for (var i = 0; i < SeatCount; i++)
        {
            var seat = CreateSeat(i);
            var holder = new YahooControl();
            holder.SetBackColor(seats[i].Background);
            holder.Add(seat, 1, 1, 0, 0);
            poolArea.Add(holder, seats[i].X - areaOrigin.X, seats[i].Y - areaOrigin.Y, false);
        }

        if (IsSmallWindows() && english is { } englishSize)
        {
            English = new YahooComponent(englishSize.Width, englishSize.Height);
            YahooObjects.Add(English);
        }

        Objects.Add(new YahooLabel(applet.LookupString(SeatCount == 1 ? TextId.TrainingTitle : TextId.EightBallTitle)));
        // ---- the game table's area ----
        var color = applet.GetYahooColor("yahoo.games.table_panel_bg", 0xcccc99);
        GameArea.SetColors(RgbColor.Black, color, new RgbColor(0xcccc99), new RgbColor(0x333300), new RgbColor(0xffffcc), new RgbColor(0x999966));
        GameArea.SetBackColor(area.Background);
        Container.SetColors(RgbColor.Black, new RgbColor(0xffffcc), new RgbColor(0xcccc99), new RgbColor(0x333300), new RgbColor(0xffffcc), new RgbColor(0x999966));
        Container.Initialize();

        for (var i = 0; i < YahooObjects.Count; i++)
        {
            if (!applet.NoPopupTables)
            {
                Container.ExtraControls.Add(YahooObjects[i], 10, 2, 2, 1, 1, i, 0, 1, 2, 1, 2);
            }
            else
            {
                Container.ExtraControls.Add(YahooObjects[i], 10, 2, 2, 1, 1, 0, i, 1, 0, 1, 0);
            }
        }

        for (var i = 0; i < Objects.Count; i++)
        {
            if (!applet.NoPopupTables)
            {
                Container.OptionsControls.Add(Objects[i], 10, 2, 2, 1, 1, i, 0, 1, 2, 1, 2);
            }
            else
            {
                Container.OptionsControls.Add(Objects[i], 10, 2, 2, 1, 1, 0, i, 1, 0, 1, 0);
            }
        }

        _waitingText = $"{applet.LookupString(TextId.WaitingForOpponent)}{(SeatCount <= 2 ? "." : applet.LookupString(TextId.PluralEnding))}";
        UpdateStatus();
        UpdateWaitingStatus();
        Bubble = new StatusBubble(false);
        Bubble.SetBackColor(RgbColor.White);
        Bubble.SetForeColor(RgbColor.Black);
        GameArea.Add(Bubble, 0, 0, true);
        // ---- back to the pool table's controls ----
        GhostStyleComboBox.Select(3);

        // ---- table setup ----
        foreach (var listener in Listeners)
        {
            listener.HandleCreateFrame();
        }
    }

    public static readonly string[] TableColorNames =
    [
        "Classic", "Aqua", "Apricot", "Azure", "Berry", "Black", "Blush", "Bronze", "Cerise", "Charcoal", "Cherry", "Copper",
        "Coral", "Crimson", "Denim", "Emerald", "Forest", "Fuchsia", "Gold", "Indigo", "Ivory", "Jade", "Lagoon", "Lavender",
        "Lemon", "Lilac", "Lime", "Magenta", "Maroon", "Mauve", "Mint", "Mocha", "Navy", "Olive", "Orange", "Orchid", "Peach",
        "Peri", "Pine", "Plum", "Purple", "Rose", "Rosewd", "Ruby", "Salmon", "Sand", "Seafoam", "Sienna", "Silver", "Sky",
        "Slate", "Sun", "Tan", "Teal", "Tomato", "Turq", "Violet", "Wheat", "Custom",
    ];

    // ---- test state ----

    public List<string> Sent { get; } = [];

    public List<string> Calls { get; } = [];

    public List<UiEvent> HubEvents { get; } = [];

    public List<IYahooTableListener> Listeners { get; } = [];

    public PoolControlContainer Container { get; }

    public StatusBubble Bubble { get; }

    public YahooComponent? English { get; }

    public TestGame Game { get; }

    public Id?[] SitId { get; }

    public bool[] SitBegin { get; }

    public int Number { get; }

    public int SeatCount { get; }

    public IReadOnlyDictionary<string, string> Properties { get; }

    public bool IsHost { get; private set; }

    public int MySitIndex { get; set; } = -1;

    public bool Ticking { get; set; }

    public int FinishedGameCount { get; set; }

    public bool Saveable { get; set; }

    public bool Left { get; private set; }

    public T? Listener<T>() where T : class => Listeners.OfType<T>().FirstOrDefault();

    // ---- IGamesTable ----

    public RoomApplet Applet { get; }

    public SitContainer?[] Sits { get; }

    public YahooComboBox ChangePrivacyComboBox { get; }
    public YahooCheckBox SoundCheckBox { get; }
    public YahooButton HelpButton { get; }
    public YahooButton AutoButton { get; }
    public YahooButton StartGameButton { get; }
    public YahooButton StandButton { get; }
    public YahooButton BootButton { get; }
    public YahooButton InviteButton { get; }
    public YahooButton QuitButton { get; }
    public YahooButton ResignButton { get; }
    public List<YahooComponent> YahooObjects { get; } = [];
    public List<YahooComponent> Objects { get; } = [];

    public YahooComponent? SecondaryArea => null;

    public YahooControl GameArea { get; }
    public string? TableAdvertisementUrl { get; set; }
    public RgbColor TableSideTabColorBackground { get; }
    public RgbColor TableSideTabColorForeground { get; }
    public YesNoDialog? ResignDialog { get; set; }
    public YahooComboBox GhostStyleComboBox { get; }
    public YahooComboBox TableColorComboBox { get; }
    public YahooButton CueControlsButton { get; }
    public YahooComponent TableColorEditor { get; }
    public YahooComponent CueControlEditor { get; }
    public YahooComponent? CustomTableColorPanel { get; set; }
    public YahooComponent? CueControlPanel { get; set; }

    public RgbColor BackColor => RgbColor.White;

    public int GetAvatarWidth(int seat) => 34;

    public int GetAvatarHeight(int seat) => 23;

    public Font GetSeatFont(int seat) => new(Font.FontList[0], FontStyle.Bold, 14);

    public void ChangeAvatar(int index, bool previous) => Calls.Add($"ChangeAvatar {index} {previous}");

    public void HandleInformation(int index) => Calls.Add($"HandleInformation {index}");

    public void Information(string name) => Calls.Add($"Information {name}");

    public string? MyId => Applet.MyId ?? "me";

    public Id? GetId(string name) => Applet.GetId(name);

    public Game GetGame() => Game;

    public bool IsTicking => Ticking;

    public bool IsSmallWindows() => Applet.IsSmallWindows();

    public void LogMessage(string text, RgbColor? color) => Container.ChatList.Append(text, color);

    public void Send(char command) => Sent.Add($"{command}");

    public void Send(char command, byte arg) => Sent.Add($"{command} {arg}");

    public void Send(char command, byte arg0, byte arg1) => Sent.Add($"{command} {arg0} {arg1}");

    public void Send(char command, string arg) => Sent.Add($"{command} {arg}");

    public YahooControl GetTableControlContainer() => Container;

    public int GetChatRows() => IsSmallWindows() ? 3 : 4;

    public bool AllowsKidsChat() => false;

    public RgbColor WhiteColor => RgbColor.White;

    public RgbColor BlackColor => RgbColor.Black;

    public bool IsRobot => false;

    public bool ShowsStartButton() => true;

    public bool ShowsStandButton() => true;

    public YahooComponent? DefaultButton => QuitButton;

    public void Sit(int seat) => Send('T', (byte)seat);

    public void Resign() => Send('{', (byte)MySitIndex);

    public void Resign(int seat) => Send('{', (byte)seat);

    public void BootAll() => Calls.Add("BootAll");

    public bool CanSave() => Saveable;

    public void Exit()
    {
        var ok = true;

        foreach (var listener in Listeners)
        {
            if (listener is IYahooGamesTableListener gamesListener && !gamesListener.CanExit())
            {
                ok = false;
            }
        }

        if (ok)
        {
            Hide();
        }
    }

    public void Hide()
    {
        foreach (var listener in Listeners)
        {
            (listener as IYahooGamesTableListener)?.HandleHide();
        }

        Left = true;
    }

    public void ProcessEvent(UiEvent e)
    {
        HubEvents.Add(e);

        if (e is ActionEvent)
        {
            if (e.Target == ChangePrivacyComboBox)
            {
                Send('%', (byte)ChangePrivacyComboBox.ItemIndex);
                return;
            }

            if (e.Target == StartGameButton)
            {
                Send('B');
                return;
            }

            if (e.Target == StandButton)
            {
                var ok = true;

                foreach (var listener in Listeners)
                {
                    if (listener is IYahooGamesTableListener gamesListener && !gamesListener.CanStand())
                    {
                        ok = false;
                    }
                }

                if (ok)
                {
                    Send('D');
                }

                return;
            }

            if (e.Target == InviteButton || e.Target == BootButton || e.Target == HelpButton)
            {
                Calls.Add(e.Target == InviteButton ? "Hub Invite" : e.Target == BootButton ? "Hub Boot" : "Hub Help");
                return;
            }

            if (e.Target == AutoButton)
            {
                Send('A');
                return;
            }
        }

        foreach (var listener in Listeners)
        {
            if (listener.HandleEvent(e))
            {
                return;
            }
        }
    }

    public void ApplyGhostStyleSelection() => Calls.Add($"ApplyGhostStyleSelection {GhostStyleComboBox.ItemIndex}");

    public void ApplyTableColorSelection()
    {
        Calls.Add($"ApplyTableColorSelection {TableColorComboBox.ItemIndex}");
        // refreshTableColorUi: the custom colour popup is shown only for "Custom".
        SetCustomTableColorPanelVisible(TableColorComboBox.ItemIndex == TableColorNames.Length - 1);
    }

    public bool IsCueControlPanelVisible => CueControlPanel is not null && CueControlPanel.Clipped && !CueControlPanel.HitTestDisabled;

    public void SetCueControlPanelVisible(bool visible) => SetPanelVisible(CueControlPanel, visible);

    public bool IsCustomTableColorPanelVisible => CustomTableColorPanel is not null && CustomTableColorPanel.Clipped && !CustomTableColorPanel.HitTestDisabled;

    public void SetCustomTableColorPanelVisible(bool visible) => SetPanelVisible(CustomTableColorPanel, visible);

    private static void SetPanelVisible(YahooComponent? panel, bool visible)
    {
        if (panel is null)
        {
            return;
        }

        panel.Clipped = visible;
        panel.HitTestDisabled = !visible;

        if (!visible)
        {
            panel.SetLocation(-1000, -1000, true);
        }

        panel.Invalidate();
        panel.Parent?.Invalidate();
    }

    // ---- IYesNoHandler (as the game table) ----

    public void HandleNo(YesNoDialog dialog)
    {
        if (dialog == ResignDialog)
        {
            ResignDialog = null;
        }
    }

    public void HandleYes(YesNoDialog dialog)
    {
        if (dialog == ResignDialog)
        {
            ResignDialog = null;
            Resign();
        }
    }

    // ---- IGameHandler ----

    public void HandleStart()
    {
    }

    public void HandleStartTick(int time)
    {
    }

    public void HandleStop(IWireSerializable? data)
    {
    }

    public void HandleStopTick()
    {
    }

    public void HandleUpdateStatus(bool allSeatsStarted)
    {
        UpdateStatus();
        UpdateStartButton();
        UpdateBootButton();
    }

    // ---- ported table state logic ----

    /// <summary>Creates a seat's control, as the pool area does.</summary>
    private SitContainer CreateSeat(int seat)
    {
        var color = RgbColor.Black;
        var pressedColor = color.Equals(RgbColor.Black) ? RgbColor.Red : color.Brighter().Brighter();
        color = color.Darker();

        return Sits[seat] = new SitContainer(color, pressedColor, 1, 80, this, seat, true);
    }

    public void DoSit(int seat, int avatar, Id id)
    {
        SitId[seat] = id;
        DoChangeAvatar(seat, avatar);
        Game.SetSeatStarted(seat, true);

        if (id.Name == MyId)
        {
            MySitIndex = seat;
            // Enable the controls of a seated player.
            AutoButton.SetEnabled(true);
            StandButton.SetEnabled(true);
            UpdateBootButton();
            UpdateSitButtons();

            for (var i = 0; i < SeatCount; i++)
            {
                SetSit(i);
            }

            Game.Refresh();
        }

        // Refresh the seat.
        SetSit(seat);
        UpdateSitButton(seat);
        SetSit(seat);
        _freeSeats--;
        UpdateStatus();

        if (_freeSeats == 0)
        {
            UpdateWaitingStatus();
            AutoButton.SetEnabled(false);
        }

        ShowStatus();
        UpdateStartButton();
    }

    private void DoChangeAvatar(int seat, int avatar)
    {
        _avatars[seat] = avatar;
        Sits[seat]!.Image.SetImage(Applet.Avatars.Image[avatar]);
    }

    private void SetSit(int seatIndex)
    {
        var seat = Sits[seatIndex]!;

        if (SitId[seatIndex] is null)
        {
            seat.NameLabel.SetBackColor(BackColor);
            seat.SetText("");
            seat.Image.SetImage(null);
        }
        else
        {
            seat.NameLabel.SetBackColor(null);
            seat.SetText(SitId[seatIndex]!.Caption);
            DoChangeAvatar(seatIndex, _avatars[seatIndex]);
        }

        var free = SitId[seatIndex] is null;
        seat.SitCard.ShowCard(!free && (!IsRobotName(SitId[seatIndex]!.Name) || MySitIndex != -1) ? 1 : 0);
    }

    private static bool IsRobotName(string name) => name.Length > 0 && name[0] == '~';

    public void DoChangeHost(string name)
    {
        foreach (var listener in Listeners)
        {
            (listener as IYahooGamesTableListener)?.HandleUpdateTitle(name);
        }

        IsHost = name == MyId;

        if (IsHost)
        {
            LogMessage(Applet.LookupString(TextId.YouAreHost), RgbColor.Blue);
        }

        ChangePrivacyComboBox.SetEnabled(IsHost);
        InviteButton.SetEnabled(IsHost);
        UpdateBootButton();
        UpdateWaitingStatus();
        UpdateSitButtons();
    }

    private void UpdateSitButton(int seat) =>
        Sits[seat]!.SitButton.SetEnabled((ChangePrivacyComboBox.ItemIndex == 0 || IsHost) && MySitIndex == -1
            && (SitId[seat] is null || IsRobotName(SitId[seat]!.Name)));

    private void UpdateSitButtons()
    {
        for (var i = 0; i < SeatCount; i++)
        {
            UpdateSitButton(i);
        }
    }

    private void UpdateBootButton() => BootButton.SetEnabled(IsHost && !(Game.Running && YPool.Common.Games.Game.IsRated(Properties)));

    /// <summary>Enables Start once every seat has started and we are seated (the table has no start time).</summary>
    private void UpdateStartButton() => StartGameButton.SetEnabled(Game.AllSeatsStarted() && MySitIndex >= 0);

    /// <summary>
    /// Sets each seat's status: empty while the game runs, the waiting text until every seat has started, then
    /// whether each seat pressed Start (the table has no start time).
    /// </summary>
    public void UpdateStatus()
    {
        if (Game.Running)
        {
            SetStatus(-2, "");
        }
        else if (!Game.AllSeatsStarted())
        {
            SetStatus(-2, _waitingText);
        }
        else
        {
            for (var i = 0; i < SeatCount; i++)
            {
                SetStatus(i, SitBegin[i] ? Applet.LookupString(TextId.WaitingForOpponentToStart) : Applet.LookupString(TextId.ClickStartGameToBegin));
            }
        }
    }

    private void UpdateWaitingStatus()
    {
        var flag = _freeSeats > 0 && (ChangePrivacyComboBox.ItemIndex == 0 || IsHost);
        SetStatus(-1, flag ? Applet.LookupString(TextId.ClickSitToJoin) : "");
    }

    private void SetStatus(int seat, string status)
    {
        if (seat is -1 or -3)
        {
            _statusPerSeat[SeatCount] = status;
        }

        if (seat is -2 or -3)
        {
            for (var j = 0; j < SeatCount; j++)
            {
                SetStatus(j, status);
            }
        }

        if (seat >= 0)
        {
            _statusPerSeat[seat] = status;
        }

        ShowStatus();
    }

    /// <summary>
    /// Shows our seat's status (the watchers' one if we aren't seated) in the bubble and the status line. The lock
    /// checked is always the watchers' one, a quirk kept from the original.
    /// </summary>
    private void ShowStatus()
    {
        var seatIndex = MySitIndex == -1 ? SeatCount : MySitIndex;
        var status = _statusPerSeat[seatIndex] != "" && !_statusLocked[SeatCount] ? _statusPerSeat[seatIndex] : _statusPerSeatHigh[seatIndex];

        if (Bubble is not null && !Game.Running)
        {
            Bubble.SetText(status);
        }

        Container.StatusLabel.SetCaption(status);
    }
}
