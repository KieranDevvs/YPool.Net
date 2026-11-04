using System.Collections.Generic;
using System.Linq;
using YPool.Client.Drawing;
using YPool.Client.Room;
using YPool.Client.Table;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;
using YPool.Common.Games;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Tests;

/// <summary>Stands in for the unported pool drawing classes' popups (y.po.TableColorEditor / CueControlEditor): paints nothing while hidden.</summary>
file sealed class EditorPlaceholder : YahooComponent
{
    public EditorPlaceholder(int width, int height)
        : base(true, width, height)
    {
        // As the Java editors: hidden (Java visible = false) and out of hit testing (Java c = true).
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
/// A test stand-in for the lead's PoolTableWindow: builds the table window content as Java's <c>YahooPoolTable</c>
/// does in <c>setup</c> (with placeholders for the pool area and its English control) and ports the bits of
/// <c>YahooTable</c> / <c>YahooGamesTable</c> state logic the scenes need (sitting, host, status line, buttons).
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

        // ---- YahooPoolTable.rq ----
        GhostStyleComboBox = new YahooComboBox(applet.GetTimerHandler());

        foreach (var ghostStyle in new[] { "White", "Green", "Red", "Ghost" })
        {
            GhostStyleComboBox.AddItem(ghostStyle);
        }

        TableColorComboBox = new YahooComboBox(applet.GetTimerHandler());

        foreach (var colorName in TableColorNames)
        {
            TableColorComboBox.AddItem(colorName);
        }

        TableColorEditor = new EditorPlaceholder(236, 128);
        CueControlsButton = new YahooButton("Adjust");
        CueControlEditor = new EditorPlaceholder(252, 150);

        // ---- YahooGamesTable.rq ----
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
        ChangePrivacyComboBox = new YahooComboBox(applet.GetTimerHandler());
        ChangePrivacyComboBox.AddItem(applet.LookupString(0x665000a7));
        ChangePrivacyComboBox.AddItem(applet.LookupString(0x66500090));

        if (applet.GetParameter("isladder") is null)
        {
            ChangePrivacyComboBox.AddItem(applet.LookupString(0x66500092));
        }

        ChangePrivacyComboBox.SetEnabled(false);

        SoundCheckBox = new YahooCheckBox(applet.LookupString(0x665000b9), null, applet.SoundEnabled());
        HelpButton = new YahooButton(applet.LookupString(0x665000a1));
        StartGameButton = new YahooButton(applet.LookupString(0x665000a4));
        AutoButton = new YahooButton(applet.LookupString(0x665000a8));
        StandButton = new YahooButton(applet.NoPopupTables ? applet.LookupString(0x66500097) : applet.LookupString(0x665018cd));
        BootButton = new YahooButton(applet.LookupString(0x665000aa));
        QuitButton = new YahooButton(applet.LookupString(0x6650009e));
        InviteButton = new YahooButton(applet.LookupString(0x665000b7));

        StandButton.SetEnabled(false);
        InviteButton.SetEnabled(false);
        StartGameButton.SetEnabled(false);
        AutoButton.SetEnabled(false);
        BootButton.SetEnabled(false);

        TableSideTabColorBackground = applet.GetYahooColor("yahoo.games.table_side_tabcolor_bg", 0x006699);
        TableSideTabColorForeground = applet.GetYahooColor("yahoo.games.table_side_tabcolor_fg", 0xffffff);

        // ---- YahooPoolTable.createArea: the pool area (a placeholder holding the seats) ----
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

        Objects.Add(new YahooLabel(applet.LookupString(SeatCount == 1 ? 0x665016b7 : 0x665016b5)));
        // ---- YahooGamesTable.createArea ----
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

        _waitingText = $"{applet.LookupString(0x6650009d)}{(SeatCount <= 2 ? "." : applet.LookupString(0x6650009c))}";
        UpdateStatus();
        UpdateWaitingStatus();
        Bubble = new StatusBubble(false);
        Bubble.SetBackColor(RgbColor.White);
        Bubble.SetForeColor(RgbColor.Black);
        GameArea.Add(Bubble, 0, 0, true);
        // ---- back in YahooPoolTable.rq ----
        GhostStyleComboBox.Select(3);

        // ---- YahooTable.setup: oA ----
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

    public int GetSeatCount() => SeatCount;

    public RgbColor GetBackColor() => RgbColor.White;

    public int GetAvatarWidth(int seat) => 34;

    public int GetAvatarHeight(int seat) => 23;

    public Font GetSeatFont(int seat) => new(Font.FontList[0], Font.Bold, 14);

    public void ChangeAvatar(int index, bool previous) => Calls.Add($"ChangeAvatar {index} {previous}");

    public void HandleInformation(int index) => Calls.Add($"HandleInformation {index}");

    public void Information(string name) => Calls.Add($"Information {name}");

    public int GetNumber() => Number;

    public string? GetMyId() => Applet.MyId ?? "me";

    public Id? GetId(string name) => Applet.GetId(name);

    public int GetMySitIndex() => MySitIndex;

    public Game GetGame() => Game;

    public IReadOnlyDictionary<string, string> GetProperties() => Properties;

    public bool IsTicking() => Ticking;

    public int GetFinishedGameCount() => FinishedGameCount;

    public bool IsSmallWindows() => Applet.IsSmallWindows();

    public void LogMessage(string text, RgbColor? color) => Container.ChatList.Append(text, color);

    public void Send(char command) => Sent.Add($"{command}");

    public void Send(char command, byte arg) => Sent.Add($"{command} {arg}");

    public void Send(char command, byte arg0, byte arg1) => Sent.Add($"{command} {arg0} {arg1}");

    public void Send(char command, string arg) => Sent.Add($"{command} {arg}");

    public YahooControl GetTableControlContainer() => Container;

    public int GetChatRows() => IsSmallWindows() ? 3 : 4;

    public bool AllowsKidsChat() => false;

    public RgbColor GetWhiteColor() => RgbColor.White;

    public RgbColor GetBlackColor() => RgbColor.Black;

    public bool IsRobot() => false;

    public bool ShowsStartButton() => true;

    public bool ShowsStandButton() => true;

    public YahooComponent? GetDefaultButton() => QuitButton;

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

    /// <summary>Java <c>YahooGamesTable.processEvent</c>.</summary>
    public void ProcessEvent(UiEvent e)
    {
        HubEvents.Add(e);

        if (e is ActionEvent)
        {
            if (e.Target == ChangePrivacyComboBox)
            {
                Send('%', (byte)ChangePrivacyComboBox.GetItemIndex());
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

    public void ApplyGhostStyleSelection() => Calls.Add($"ApplyGhostStyleSelection {GhostStyleComboBox.GetItemIndex()}");

    public void ApplyTableColorSelection()
    {
        Calls.Add($"ApplyTableColorSelection {TableColorComboBox.GetItemIndex()}");
        // refreshTableColorUi: the custom colour popup is shown only for "Custom".
        SetCustomTableColorPanelVisible(TableColorComboBox.GetItemIndex() == TableColorNames.Length - 1);
    }

    public bool IsCueControlPanelVisible() => CueControlPanel is not null && CueControlPanel.Clipped && !CueControlPanel.HitTestDisabled;

    public void SetCueControlPanelVisible(bool visible) => SetPanelVisible(CueControlPanel, visible);

    public bool IsCustomTableColorPanelVisible() => CustomTableColorPanel is not null && CustomTableColorPanel.Clipped && !CustomTableColorPanel.HitTestDisabled;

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
        panel.GetParent()?.Invalidate();
    }

    // ---- IYesNoHandler (YahooGamesTable) ----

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

    /// <summary>Java <c>YahooGamesTable.handleUpdateStatus</c>.</summary>
    public void HandleUpdateStatus(bool allSeatsStarted)
    {
        UpdateStatus();
        UpdateStartButton();
        UpdateBootButton();
    }

    // ---- ported YahooTable / YahooGamesTable state logic ----

    /// <summary>Java <c>Sz</c> (from the pool area).</summary>
    private SitContainer CreateSeat(int seat)
    {
        var color = RgbColor.Black;
        var pressedColor = color.Equals(RgbColor.Black) ? RgbColor.Red : color.Brighter().Brighter();
        color = color.Darker();

        return Sits[seat] = new SitContainer(color, pressedColor, 1, 80, this, seat, true);
    }

    /// <summary>Java <c>doSit</c>.</summary>
    public void DoSit(int seat, int avatar, Id id)
    {
        SitId[seat] = id;
        DoChangeAvatar(seat, avatar);
        Game.SetSeatStarted(seat, true);

        if (id.Name == GetMyId())
        {
            MySitIndex = seat;
            // deactivateControls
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

        // Rq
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

    /// <summary>Java <c>setSit</c> (YahooTable + YahooGamesTable).</summary>
    private void SetSit(int seatIndex)
    {
        var seat = Sits[seatIndex]!;

        if (SitId[seatIndex] is null)
        {
            seat.NameLabel.SetBackColor(GetBackColor());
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

    /// <summary>Java <c>doChangeHost</c>.</summary>
    public void DoChangeHost(string name)
    {
        foreach (var listener in Listeners)
        {
            (listener as IYahooGamesTableListener)?.HandleUpdateTitle(name);
        }

        IsHost = name == GetMyId();

        if (IsHost)
        {
            LogMessage(Applet.LookupString(0x665000af), RgbColor.Blue);
        }

        ChangePrivacyComboBox.SetEnabled(IsHost);
        InviteButton.SetEnabled(IsHost);
        UpdateBootButton();
        UpdateWaitingStatus();
        UpdateSitButtons();
    }

    private void UpdateSitButton(int seat) =>
        Sits[seat]!.SitButton.SetEnabled((ChangePrivacyComboBox.GetItemIndex() == 0 || IsHost) && MySitIndex == -1
            && (SitId[seat] is null || IsRobotName(SitId[seat]!.Name)));

    private void UpdateSitButtons()
    {
        for (var i = 0; i < SeatCount; i++)
        {
            UpdateSitButton(i);
        }
    }

    private void UpdateBootButton() => BootButton.SetEnabled(IsHost && !(Game.Running && YPool.Common.Games.Game.IsRated(Properties)));

    /// <summary>Java <c>hq</c> (the table has no start time).</summary>
    private void UpdateStartButton() => StartGameButton.SetEnabled(Game.AllSeatsStarted() && MySitIndex >= 0);

    /// <summary>Java <c>Kq</c> (the table has no start time).</summary>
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
                SetStatus(i, SitBegin[i] ? Applet.LookupString(0x665000b2) : Applet.LookupString(0x665000a0));
            }
        }
    }

    /// <summary>Java <c>Jq</c>.</summary>
    private void UpdateWaitingStatus()
    {
        var flag = _freeSeats > 0 && (ChangePrivacyComboBox.GetItemIndex() == 0 || IsHost);
        SetStatus(-1, flag ? Applet.LookupString(0x66500094) : "");
    }

    /// <summary>Java <c>Mq(i, s, false, false)</c>.</summary>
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

    /// <summary>Java <c>_r</c> (with its <c>v[sitId.length]</c> quirk).</summary>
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
