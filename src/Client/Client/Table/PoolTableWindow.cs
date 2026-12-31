using System;
using System.Collections.Generic;
using YPool.Client.Core.Room;
using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Pool;
using YPool.Client.Room;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Table;

/// <summary>
/// The table window. What happens at the table is <see cref="PoolTableClient"/>'s part; this shows it, and passes on what the player asks.
/// Almost all it shows and offers it works out afresh from the table as the last news had it (<see cref="Refresh"/>), so that it is the
/// same whenever the player came, and only what the server would do is offered (<see cref="MayAsk"/>).
/// </summary>
public sealed class PoolTableWindow : IRoomTableWindow, IGamesTable, IPoolAreaHandler, ITimerHandler,
    ISelectTypeDialogOwner
{
    public static readonly string[] TableColorNames = TablePreferences.ColorNames;

    /// <summary>The cloth colours of <see cref="TableColorNames"/>; the last, Custom, is null.</summary>
    public static readonly RgbColor?[] TableColorValues = TablePreferences.ColorValues;

    /// <summary>How often what is offered is worked out again without news, in milliseconds: some of it begins or ends as time goes by.</summary>
    private const long RefreshTime = 100;

    private readonly PoolTableClient _client;
    private readonly List<Action> _unsubscribe = [];

    // ---- the table ----
    private readonly ITableShell _shell;
    private readonly EndingQuestions _questions;
    private readonly YVector _rollVector = new();

    /// <summary>The seats as they are shown.</summary>
    private readonly ShownSeat?[] _shownSeats;

    /// <summary>The player in each seat, or whoever sat there last.</summary>
    private readonly string[] _names;

    // ---- the games table ----
    private PoolControlContainer? _tableControlContainer;
    private StatusBubble? _statusBubble;
    private string _waitingText = "";
    private bool _isBubbleShown;
    private bool _isEndAloneOffered;
    private TablePrivacy? _privacy;
    private long _refreshTime;

    /// <summary>We pressed Start and the server hasn't answered yet.</summary>
    private bool _startPressed;
    private bool _ready;
    private bool _exitAfterAdvertisement;
    private YahooComponent? _endMessage;
    private bool _endAdvertisementPending;
    private GameOverDialog? _gameOverDialog;

    // ---- the pool table ----
    private PoolArea _poolArea = null!;
    private PoolAimer? _poolAimer;
    private TimerEntry? _poolAimerTimer;
    private TimerEntry? _thisTimer;
    private long _cueTime;

    /// <summary>What we are told to do in our turn.</summary>
    private string _hint = "";
    private bool _isFirstHint = true;

    /// <summary>Who struck last in this game, if their turn didn't run out after that; otherwise -1.</summary>
    private int _lastShooter = -1;
    private SelectTypeDialog? _groupQuestion;

    /// <summary>The turn we have chosen a group in.</summary>
    private int _chosenIn;
    private readonly PoolSoundMixer _sounds = new();
    private TablePreferences _preferences = null!;

    public PoolTableWindow(RoomApplet applet, RoomTable table, PoolTableClient client)
    {
        Applet = applet;
        Table = table;
        _client = client;
        var seats = SeatCount;
        _shownSeats = new ShownSeat?[seats];
        _names = new string[seats];
        Array.Fill(_names, "");
        Sits = new SitContainer?[seats];
        _questions = new EndingQuestions(this);
        _shell = applet.NoPopupTables ? new TableTitle(this) : new TableControler(this);
        CreateControls();
        Advertisement = _tableControlContainer!.Advertisement;
        Subscribe();
        _shell.HandleCreateFrame();
        Refresh();

        // The window itself has no room for what the host wrote.
        if (table.Info.Description.Length > 0)
        {
            LogMessage($"{applet.LookupString(TextId.TableOptionsPrefix)}{table.OptionsText}", RgbColor.Blue);
        }
    }

    /// <summary>What is shown of a seat.</summary>
    private sealed record ShownSeat(string Text, bool IsTaken, int Avatar);

    /// <summary>Plugs table windows into a room.</summary>
    public static void Register(RoomApplet applet) => applet.TableWindowFactory = (roomApplet, roomTable, tableClient) => new PoolTableWindow(roomApplet, roomTable, tableClient);

    public RoomApplet Applet { get; }

    public RoomTable Table { get; }

    public PoolTableClient Client => _client;

    /// <summary>The page shows what is round the game, with buttons for what the texts would have the player click.</summary>
    private static bool IsOnPhone => YahooFrame.WindowSystem is { HasPhoneScreen: true };

    /// <summary>The questions about ending a game before its time.</summary>
    public EndingQuestions Questions => _questions;

    /// <summary>What the table's content is shown in.</summary>
    public ITableShell Shell => _shell;

    /// <summary>The advertisement panel over the game area.</summary>
    public Advertisement Advertisement { get; }

    public PoolArea PoolArea => _poolArea;

    /// <summary>The aim display (null until the pool area is made).</summary>
    internal PoolAimer? Aimer => _poolAimer;

    public PoolControlContainer? Container => _tableControlContainer;

    public bool IsClosed { get; private set; }

    private ShownGame Pool => _client.Pool;

    // ======================= setup =======================

    private void CreateControls()
    {
        // The pool table's part.
        GhostStyleComboBox = new YahooComboBox(Applet.TimerHandler);

        foreach (var style in new[] { "White", "Green", "Red", "Ghost" })
        {
            GhostStyleComboBox.AddItem(style);
        }

        TableColorComboBox = new YahooComboBox(Applet.TimerHandler);

        foreach (var colorName in TableColorNames)
        {
            TableColorComboBox.AddItem(colorName);
        }

        _preferences = new TablePreferences(this);
        CueControlsButton = new YahooButton("Adjust");
        _preferences.Load();

        // The games table's part.
        _tableControlContainer = new PoolControlContainer(this);

        // adv_interval (E / F): only feeds the ad fetch, which is not ported.
        ResignButton = new YahooButton("Resign");
        ChangePrivacyComboBox = new YahooComboBox(Applet.TimerHandler);
        ChangePrivacyComboBox.AddItem(Applet.LookupString(TextId.Public));
        ChangePrivacyComboBox.AddItem(Applet.LookupString(TextId.Protected));

        if (Applet.GetParameter("isladder") is null)
        {
            ChangePrivacyComboBox.AddItem(Applet.LookupString(TextId.Private));
        }

        ChangePrivacyComboBox.SetEnabled(false);
        SoundCheckBox = new YahooCheckBox(Applet.LookupString(TextId.Sound), null, Applet.SoundEnabled());

        if (Applet.GetParameter("intl_host") is not null)
        {
            HelpButton = new YahooButton(Applet.LookupString(TextId.Help));
        }

        StartGameButton = new YahooButton(Applet.LookupString(TextId.StartGame));
        EndAloneButton = new YahooButton(Applet.LookupString(State.Settings.Forfeits ? TextId.ForceForfeit : TextId.CancelGame));
        StandButton = new YahooButton(Applet.NoPopupTables ? Applet.LookupString(TextId.StandUp) : Applet.LookupString(TextId.Swap));
        BootButton = new YahooButton(Applet.LookupString(TextId.Boot));
        QuitButton = new YahooButton(Applet.LookupString(TextId.Quit));

        if (Applet.ShotRecorder is not null)
        {
            OptionsButton = new YahooButton(Applet.UiText("table_options", "Options"));
        }

        InviteButton = new YahooButton(Applet.LookupString(TextId.Invite));
        StandButton.SetEnabled(false);
        InviteButton.SetEnabled(false);
        StartGameButton.SetEnabled(false);
        BootButton.SetEnabled(false);
        TableSideTabColorBackground = Applet.GetYahooColor("yahoo.games.table_side_tabcolor_bg", RoomApplet.TableHeaderColor.Rgb);
        TableSideTabColorForeground = Applet.GetYahooColor("yahoo.games.table_side_tabcolor_fg", 0xffffff);
        CreateArea();

        // Back in the pool table's part.
        GhostStyleComboBox.Select(3);
        _preferences.FinishLoading();
    }

    private void CreateArea()
    {
        _poolArea = new PoolArea(this);
        _poolAimer = _poolArea.PoolAimer;

        if (IsSmallWindows())
        {
            YahooObjects.Add(_poolArea.English);
            _poolArea.English.SetVisible(true);
        }

        var name = Pool.Training ? TextId.TrainingTitle : Pool.IsNineBall ? TextId.NineBallTitle : TextId.EightBallTitle;
        Objects.Add(new YahooLabel(Applet.LookupString(name)));

        // The games table's part.
        GameArea = _poolArea;
        var color = Applet.GetYahooColor("yahoo.games.table_panel_bg", 0xcccc99);
        GameArea.SetColors(RgbColor.Black, color, new RgbColor(0xcccc99), new RgbColor(0x333300), new RgbColor(0xffffcc), new RgbColor(0x999966));
        var container = _tableControlContainer!;
        container.SetColors(RgbColor.Black, new RgbColor(0xffffcc), new RgbColor(0xcccc99), new RgbColor(0x333300), new RgbColor(0xffffcc), new RgbColor(0x999966));
        container.Initialize();

        for (var i = 0; i < YahooObjects.Count; i++)
        {
            if (!Applet.NoPopupTables)
            {
                container.ExtraControls.Add(YahooObjects[i], 10, 2, 2, 1, 1, i, 0, 1, 2, 1, 2);
            }
            else
            {
                container.ExtraControls.Add(YahooObjects[i], 10, 2, 2, 1, 1, 0, i, 1, 0, 1, 0);
            }
        }

        for (var j = 0; j < Objects.Count; j++)
        {
            if (!Applet.NoPopupTables)
            {
                container.OptionsControls.Add(Objects[j], 10, 2, 2, 1, 1, j, 0, 1, 2, 1, 2);
            }
            else
            {
                container.OptionsControls.Add(Objects[j], 10, 2, 2, 1, 1, 0, j, 1, 0, 1, 0);
            }
        }

        _waitingText = $"{Applet.LookupString(TextId.WaitingForOpponent)}.";
        // q = Mp() = the game area: the status bubble lives in it while no game runs.
        _statusBubble = new StatusBubble(false);
        _statusBubble.SetBackColor(RgbColor.White);
        _statusBubble.SetForeColor(RgbColor.Black);

        // Back in the pool table's part.
        _poolArea.SetBackColor();
        _preferences.ApplyCurrentTableColor();
        // The engine's 15 ms timer is the client's (it runs the game); the aimer's and this window's are here.
        _poolAimerTimer = Applet.TimerHandler.Add(_poolAimer!, 200);
        _thisTimer = Applet.TimerHandler.Add(this, 15);
    }

    private void Subscribe()
    {
        var client = _client;

        Action<Player, string> chat = (player, text) => ActionChat(player, text);
        client.Chat += chat;
        _unsubscribe.Add(() => client.Chat -= chat);

        Action<int, int, Player?> sat = DoSit;
        client.Sat += sat;
        _unsubscribe.Add(() => client.Sat -= sat);
        On<int>(ShowSeat, handler => client.Stood += handler, handler => client.Stood -= handler);
        Action<int, int> avatar = (seat, _) => ShowSeat(seat);
        client.SeatAvatarChanged += avatar;
        _unsubscribe.Add(() => client.SeatAvatarChanged -= avatar);
        Action<int, bool> focus = DoFocus;
        client.FocusChanged += focus;
        _unsubscribe.Add(() => client.FocusChanged -= focus);
        On<string>(DoChangeHost, handler => client.HostChanged += handler, handler => client.HostChanged -= handler);
        On<string>(message => LogMessage(message, RgbColor.Blue), handler => client.TableMessage += handler, handler => client.TableMessage -= handler);
        On<int>(HandleStartTick, handler => client.ClockStarted += handler, handler => client.ClockStarted -= handler);
        On<int>(HandleClockTick, handler => client.ClockTick += handler, handler => client.ClockTick -= handler);
        On<int>(_ => LogMessage(Applet.LookupString(TextId.CancelRequested), RgbColor.Blue), handler => client.CancelRequested += handler, handler => client.CancelRequested -= handler);
        On<string>(OnCancelRefused, handler => client.CancelRefused += handler, handler => client.CancelRefused -= handler);
        On(Refresh, handler => client.SitBeginChanged += handler, handler => client.SitBeginChanged -= handler);

        Action<TableCommandKind, Refusal, string> refused = OnRefused;
        client.Refused += refused;
        _unsubscribe.Add(() => client.Refused -= refused);
        On(() => _poolArea.Player.Do(InputKind.Answer), handler => client.StrikeRefused += handler, handler => client.StrikeRefused -= handler);

        // The game.
        Action<int, BallPositionKind, Fixed, Fixed, Vec, int> setPosition = HandleSetPosition;
        client.BallSetPosition += setPosition;
        _unsubscribe.Add(() => client.BallSetPosition -= setPosition);
        On<CollisionKind>(HandleCollision, handler => client.Collision += handler, handler => client.Collision -= handler);
        On(() => _poolAimer?.RequestUpdate(), handler => client.Iterated += handler, handler => client.Iterated -= handler);
        On(() => _poolArea.ShowControls(), handler => client.CueChanged += handler, handler => client.CueChanged -= handler);
        On<PoolBall>(OnBallPlaced, handler => client.BallPlaced += handler, handler => client.BallPlaced -= handler);
        On<int>(OnGameOver, handler => client.GameOver += handler, handler => client.GameOver -= handler);
        On(OnGameCancelled, handler => client.GameCancelled += handler, handler => client.GameCancelled -= handler);
        On<int>(OnStrike, handler => client.ShotStarted += handler, handler => client.ShotStarted -= handler);
        Action<int, bool> turn = (seat, _) => OnTurnChanged(seat);
        client.TurnChanged += turn;
        _unsubscribe.Add(() => client.TurnChanged -= turn);
        On(() => _poolArea.InitializeBalls(), handler => client.StateLoaded += handler, handler => client.StateLoaded -= handler);
        On(OnGameStarted, handler => client.GameStarted += handler, handler => client.GameStarted -= handler);
        On(() => _poolArea.ShowBalls(), handler => client.TableReset += handler, handler => client.TableReset -= handler);
        On(OnTurnTimeElapsed, handler => client.TurnTimeElapsed += handler, handler => client.TurnTimeElapsed -= handler);
        On(OnUpdated, handler => client.Updated += handler, handler => client.Updated -= handler);

        // Display frames and the smooth-motion setting (not in the original).
        Action<double> frame = OnFrame;
        FrameClock.Frame += frame;
        _unsubscribe.Add(() => FrameClock.Frame -= frame);
        Action<bool> smooth = OnSmoothMotionChanged;
        ClientSettings.SmoothMotionChanged += smooth;
        _unsubscribe.Add(() => ClientSettings.SmoothMotionChanged -= smooth);
    }

    private void On(Action handler, Action<Action> add, Action<Action> remove)
    {
        add(handler);
        _unsubscribe.Add(() => remove(handler));
    }

    private void On<T>(Action<T> handler, Action<Action<T>> add, Action<Action<T>> remove)
    {
        add(handler);
        _unsubscribe.Add(() => remove(handler));
    }

    // ======================= the table =======================

    public void ChangeAvatar(int index, bool previous)
    {
        if (MySitIndex >= 0 && MySitIndex == index)
        {
            // The client keeps the avatar counter and sends the change after the 533 ticks.
            _client.CycleAvatar(previous);
            ShowSeat(index);
        }
    }

    private void DoFocus(int seat, bool flag) => Sits[seat]?.NameLabel.SetForeColor(flag ? RgbColor.LightGray : RgbColor.Black);

    private void DoSit(int seat, int avatar, Player? player)
    {
        ShowSeat(seat);

        // Whoever sits down in their own turn goes on with it.
        if (seat == MySitIndex && Pool.Running && IsMyTurn())
        {
            BeginMyTurn();
        }
    }

    /// <summary>News of the table has been shown by the client: the window follows.</summary>
    private void OnUpdated()
    {
        if (IsClosed)
        {
            return;
        }

        if (_privacy != State.Privacy)
        {
            var isChange = _privacy is not null;
            _privacy = State.Privacy;
            ShowPrivacy(isChange);
        }

        _poolArea.Follow();
        Refresh();
    }

    /// <summary>
    /// Shows and offers all that goes by the table as it stands: who sits where, what the buttons may do, the status line, and the questions.
    /// </summary>
    private void Refresh()
    {
        if (IsClosed)
        {
            return;
        }

        _refreshTime = ClientTime.NowMilliseconds;

        for (var seat = 0; seat < SeatCount; seat++)
        {
            ShowSeat(seat);
        }

        // Our own press is answered once it is shown, or once no game can start here.
        _startPressed &= MySitIndex >= 0 && !_client.SitBegin[MySitIndex] && _client.IsReadyToStart;
        ShowOffers();
        ShowBubble();
        ShowStatus();
        _questions.Follow();
        FollowGroupQuestion();
    }

    private void ShowOffers()
    {
        IGamesTable table = this;
        table.Offer(ResignButton, TableCommandKind.Resign);
        table.Offer(StandButton, TableCommandKind.Stand);
        table.Offer(InviteButton, TableCommandKind.Invite);
        table.Offer(BootButton, TableCommandKind.Boot);
        SetEnabled(StartGameButton, MayAsk(TableCommandKind.Start) && Advertisement.Countdown <= 0);

        for (var seat = 0; seat < SeatCount; seat++)
        {
            if (Sits[seat] is { } sit)
            {
                SetEnabled(sit.SitButton, MayAsk(TableCommandKind.Sit, seat));
            }
        }

        if (ChangePrivacyComboBox.Disabled == MayAsk(TableCommandKind.SetPrivacy))
        {
            ChangePrivacyComboBox.SetEnabled(ChangePrivacyComboBox.Disabled);
        }

        if (Pool.Training)
        {
            _poolArea.OfferReset(MayAsk(TableCommandKind.Rerack));
        }

        ShowEndAloneButton(MayAsk(TableCommandKind.CancelAlone));
    }

    private static void SetEnabled(YahooButton button, bool isEnabled)
    {
        if (button.IsEnabled != isEnabled)
        {
            button.SetEnabled(isEnabled);
        }
    }

    /// <summary>The button is in the column of buttons only while it can be used.</summary>
    private void ShowEndAloneButton(bool isOffered)
    {
        if (isOffered == _isEndAloneOffered)
        {
            return;
        }

        _isEndAloneOffered = isOffered;
        var controls = _tableControlContainer!.ExtraControls;

        if (!isOffered)
        {
            controls.Remove(EndAloneButton);
        }
        else if (Applet.NoPopupTables)
        {
            controls.Add(EndAloneButton, 10, 2, 2, 1, 1, 0, YahooObjects.Count, 1, 0, 1, 0);
        }
        else
        {
            controls.Add(EndAloneButton, 10, 2, 2, 1, 1, YahooObjects.Count, 0, 1, 2, 1, 2);
        }

        controls.InvalidateLayout();
        controls.RequestUpdate();
    }

    public TableState State => _client.State;

    public bool MayAsk(TableCommandKind kind, int choice = 0) => _client.MayAsk(kind, choice);

    public bool AsksFirst(TableCommandKind kind) => _client.AsksFirst(kind);

    public string TitleOf(string title)
    {
        if ((_shell as TableTitle)?.Frame is not { IsFocusAlone: true })
        {
            return title;
        }

        var number = $"{Applet.LookupString(TextId.TableColumn)} {Number}";

        return title.Length == 0 ? number : $"{number}: {title}";
    }

    public int SeatCount => Table.SeatCount;

    public RgbColor BackColor => RgbColor.White;

    public int GetAvatarWidth(int seat) => 34;

    public int GetAvatarHeight(int seat) => 23;

    public Font GetSeatFont(int seat) => new(Font.FontList[0], FontStyle.Bold, 14);

    public void HandleInformation(int index)
    {
        if (_client.Seats[index] is { } player)
        {
            Information(player.Name);
        }
    }

    public void Information(string name) => Applet.Information(name);

    public int Number => Table.Number;

    public string? MyId => Applet.MyId;

    public Id? GetId(string name) => Applet.GetId(name);

    public int MySitIndex => _client.MySeat;

    /// <summary>Small windows leave the spin ball out of the game, where it can't be reached if the screen shows that alone.</summary>
    public bool IsSmallWindows() => Applet.IsSmallWindows() && YahooFrame.WindowSystem is not { ShowsGamesAlone: true };

    /// <summary>The client runs the clock; the label shows the new time.</summary>
    /// <remarks>Kept from the original: a time in seconds, formatted as if it were milliseconds. The next tick puts it right.</remarks>
    private void HandleStartTick(int milliseconds) => _poolArea.TimeLabel.SetCaption(Formater.FormatTimer(milliseconds / 1000));

    /// <summary>The shot clock ticked.</summary>
    private void HandleClockTick(int milliseconds)
    {
        if (IsClosed)
        {
            return;
        }

        if (HaveInitialTimePerMove())
        {
            _poolArea.TimeLabel.SetCaption(Formater.FormatTimer(milliseconds + 999));
        }
    }

    public void LogMessage(string text, RgbColor? color) => _tableControlContainer?.ChatList.Append(text, color);

    public void SendChat(string text) => _client.SendChat(text);

    public void SetFocus(bool focused) => _client.SetFocus(focused);

    /// <summary>Who sits there, or in a rated game whom the seat is kept for while they are away.</summary>
    private void ShowSeat(int seat)
    {
        if (IsClosed || Sits[seat] is not { } sit)
        {
            return;
        }

        var player = _client.Seats[seat];
        var owner = _client.Room.NameOf(TableRules.SeatAt(State, seat).Owner);
        var name = player?.Name ?? owner;
        var caption = Applet.GetId(name)?.Caption ?? name;

        if (name.Length > 0)
        {
            _names[seat] = caption;
        }

        var isKept = player is null && State.Settings.Rated;
        var shown = new ShownSeat(player is not null || isKept ? caption : "", player is not null, _client.SeatAvatars[seat]);

        if (shown == _shownSeats[seat])
        {
            return;
        }

        _shownSeats[seat] = shown;
        sit.NameLabel.SetBackColor(shown.IsTaken ? null : BackColor);
        sit.SetText(shown.Text);
        sit.Image.SetImage(shown.IsTaken ? Applet.Avatars.Image[shown.Avatar] : null);
        sit.SitCard.ShowCard(shown.IsTaken ? 1 : 0);
    }

    public string NameInSeat(int seat) => _names[seat];

    /// <summary>The seat panel (asked for by the pool area).</summary>
    public YahooComponent GetSitContainer(int seat)
    {
        var color = RgbColor.Black.Darker();

        return Sits[seat] = new SitContainer(color, RgbColor.Red, 1, 80, this, seat, true);
    }

    // ======================= the games table =======================

    public SitContainer?[] Sits { get; private set; } = [];

    public YahooComboBox ChangePrivacyComboBox { get; private set; } = null!;

    public YahooCheckBox SoundCheckBox { get; private set; } = null!;

    public YahooButton? HelpButton { get; private set; }

    public YahooButton StartGameButton { get; private set; } = null!;

    public YahooButton StandButton { get; private set; } = null!;

    public YahooButton BootButton { get; private set; } = null!;

    public YahooButton InviteButton { get; private set; } = null!;

    public YahooButton QuitButton { get; private set; } = null!;

    /// <summary>Opens the shot recorder (null when this client doesn't record shots).</summary>
    public YahooButton? OptionsButton { get; private set; }

    public YahooButton ResignButton { get; private set; } = null!;

    public YahooButton EndAloneButton { get; private set; } = null!;

    public List<YahooComponent> YahooObjects { get; } = [];

    public List<YahooComponent> Objects { get; } = [];

    public YahooComponent? SecondaryArea => null;

    public YahooControl GameArea { get; private set; } = null!;

    public string? TableAdvertisementUrl => null;

    public RgbColor TableSideTabColorBackground { get; private set; } = null!;

    public RgbColor TableSideTabColorForeground { get; private set; } = null!;

    public YesNoDialog? ResignDialog { get; set; }

    public bool IsHost => _client.IsHost;

    /// <summary>The line under the table, and in the bubble over it between two games.</summary>
    private void ShowStatus()
    {
        var text = StatusText();
        _statusBubble!.SetText(text);
        _tableControlContainer!.StatusLabel.SetCaption(text);
    }

    private string StatusText() => Pool.Running ? GameStatus() : IsStarting() ? Applet.UiText("starting_game", "Starting game...") : WaitingStatus();

    /// <summary>
    /// The last press is in, or the game has started and waits for the tables to confirm it: the server settles what is random about the
    /// game, and tells every table, before it begins.
    /// </summary>
    private bool IsStarting()
    {
        if (TableRules.IsRunning(State))
        {
            return true;
        }

        var pressed = 0;

        for (var seat = 0; seat < SeatCount; seat++)
        {
            pressed += PressedStart(seat) ? 1 : 0;
        }

        return pressed == SeatCount || (pressed > 0 && !State.Settings.Rated);
    }

    private bool PressedStart(int seat) => _client.SitBegin[seat] || (_startPressed && seat == MySitIndex);

    /// <summary>No game is on: what it waits for.</summary>
    private string WaitingStatus()
    {
        if (MySitIndex < 0)
        {
            return MaySit() && !IsOnPhone ? Applet.LookupString(TextId.ClickSitToJoin) : PressedStart(0) ? IsReady(0) : SeatCount > 1 && PressedStart(1) ? IsReady(1) : "";
        }

        if (!_client.IsReadyToStart)
        {
            return _waitingText;
        }

        var click = IsOnPhone ? "" : Applet.LookupString(TextId.ClickStartGameToBegin);

        return PressedStart(MySitIndex) ? Applet.LookupString(TextId.WaitingForOpponentToStart)
            : SeatCount > 1 && PressedStart(PoolRules.OtherSeat(MySitIndex)) ? $"{IsReady(PoolRules.OtherSeat(MySitIndex))} {click}"
            : click;
    }

    private string IsReady(int seat) => Applet.UiText("ready_to_start", "{0} is ready to start.", NameInSeat(seat));

    private bool MaySit() => MayAsk(TableCommandKind.Sit, 0) || (SeatCount > 1 && MayAsk(TableCommandKind.Sit, 1));

    /// <summary>A game is on: what it waits for, and in our own turn what to do.</summary>
    private string GameStatus()
    {
        if (State.Seat0.Request != 0 || State.Seat1.Request != 0)
        {
            return Applet.LookupString(TextId.CancelRequested).TrimStart('*', ' ');
        }

        for (var seat = 0; seat < SeatCount; seat++)
        {
            if (_client.MayEndAlone(seat))
            {
                return Applet.UiText("may_end_alone", "{0} may end the game now.", NameInSeat(seat));
            }
        }

        var turn = Pool.Turn;

        if (Pool.Phase == RulesPhase.ChoosingGroup)
        {
            return IsMyTurn() ? Applet.LookupString(TextId.WhichBallType) : Applet.UiText("is_choosing_group", "{0} is choosing solids or stripes.", NameInSeat(turn));
        }

        if (IsMyTurn())
        {
            return _hint;
        }

        return Pool.IsAiming && Pool.BallInHand && !Pool.Training ? Applet.UiText("has_ball_in_hand", "{0} has ball in hand.", NameInSeat(turn))
            : MySitIndex < 0 && MaySit() && !IsOnPhone ? Applet.LookupString(TextId.ClickSitToJoin)
            : "";
    }

    /// <summary>The bubble lies over the table while no game is on.</summary>
    private void ShowBubble()
    {
        if (IsOnPhone || _isBubbleShown != Pool.Running)
        {
            return;
        }

        _isBubbleShown = !Pool.Running;

        if (_isBubbleShown)
        {
            GameArea.Add(_statusBubble!, 0, 0, true);
        }
        else
        {
            GameArea.Remove(_statusBubble!);
        }
    }

    /// <summary>A player's chat line (the client already dropped ignored players).</summary>
    private void ActionChat(Player player, string message)
    {
        if (Applet.IsKids() || Applet.GetId(player.Name) is not { } id)
        {
            return;
        }

        LogMessage($"{id.Caption}: {message}", null);
    }

    /// <summary>A player joined the table.</summary>
    public void AddId(Id id)
    {
        if (_tableControlContainer is not { } container)
        {
            return;
        }

        container.IdList.Add(id.Caption, id);
        LogMessage($"*** {Applet.UiText("joined_table", "{0} has joined the table.", id.Caption)}", RgbColor.Blue);

        if (id.Name == Applet.MyId)
        {
            _ready = true;
        }
        else if (_ready)
        {
            Beep();
        }

        _shell.HandleAddId(id);
        AddToList(id);
        OnPublicFlagsChanged(id, 0, id.PublicFlags);
    }

    /// <summary>The player's rating column.</summary>
    public void AddToList(Id id)
    {
        if (_tableControlContainer is not { } container || !(Applet.RatingMilestones || Applet.IsLadder))
        {
            return;
        }

        if (container.IdList.Find(id.Caption, 0) is { } item)
        {
            container.IdList.SetCell(id.RatingText, item, 1);
        }
    }

    /// <summary>A player's flags changed (the list's status icons).</summary>
    public void OnPublicFlagsChanged(Id id, int oldFlags, int newFlags)
    {
        if (_tableControlContainer is not { } container || container.IdList.Find(id.Caption, 0) is not { } item)
        {
            return;
        }

        Applet.NotifyChangeFlags(oldFlags, newFlags, container.IdList, item);
    }

    public void Beep()
    {
        if (SoundCheckBox.IsChecked)
        {
            Applet.Beep();
        }
    }

    public void BootAll()
    {
        if (!IsHost)
        {
            return;
        }

        foreach (var player in _client.Seats)
        {
            if (player is not null && player.Name != MyId)
            {
                _client.Boot(player.Name);
            }
        }
    }

    public void CloseWindow()
    {
        if (IsClosed)
        {
            return;
        }

        _preferences.SaveIfChanged();

        if (_poolAimerTimer is not null)
        {
            Applet.TimerHandler.Remove(_poolAimerTimer);
        }

        if (_thisTimer is not null)
        {
            Applet.TimerHandler.Remove(_thisTimer);
        }

        _poolAimerTimer = _thisTimer = null;

        foreach (var unsubscribe in _unsubscribe)
        {
            unsubscribe();
        }

        _unsubscribe.Clear();

        IsClosed = true;
        _shell.HandleClose();

        if (_tableControlContainer is not null)
        {
            _tableControlContainer.Close();
            _tableControlContainer = null;
        }

        foreach (var sit in Sits)
        {
            sit?.Close();
        }

        Sits = [];
    }

    private void DoChangeHost(string name)
    {
        if (IsClosed)
        {
            return;
        }

        _shell.HandleUpdateTitle(name);

        if (IsHost)
        {
            LogMessage(Applet.LookupString(TextId.YouAreHost), RgbColor.Blue);
        }
    }

    /// <summary>
    /// Whether we may leave the room at once. If that would leave a rated game of ours, we are asked first, and <paramref name="leave"/> is
    /// done only if we forfeit it.
    /// </summary>
    public bool MayLeaveRoom(Action leave)
    {
        if (_questions.MayGo(TableCommandKind.LeaveRoom, leave))
        {
            return true;
        }

        (_shell as TableTitle)?.Frame?.ToFront();

        return false;
    }

    public bool AsksBeforeLeavingRoom => _questions.Asks(TableCommandKind.LeaveRoom);

    public void Exit()
    {
        var ok = _questions.MayGo(TableCommandKind.Leave, Hide);

        if (Advertisement.Countdown > 0)
        {
            _exitAfterAdvertisement = true;
            ok = false;
        }

        if (ok)
        {
            Hide();
        }
    }

    public void Hide()
    {
        _shell.HandleHide();
        Applet.LeaveTable(Table.Number);
    }

    /// <summary>A player left the table.</summary>
    public void RemoveId(Id id)
    {
        if (_tableControlContainer is not { } container)
        {
            return;
        }

        if (container.IdList.Find(id.Caption, 0) is { } item)
        {
            container.IdList.Remove(item);
        }

        LogMessage($"*** {Applet.UiText("left_table", "{0} has left the table.", id.Caption)}", RgbColor.Blue);

        if (id.Name != Applet.MyId)
        {
            Beep();
        }
    }

    /// <summary>Who may watch and sit, as the table now has it. The host is told what a change does.</summary>
    private void ShowPrivacy(bool isChange)
    {
        var privacy = State.Privacy;

        if ((int)privacy < ChangePrivacyComboBox.ItemCount && ChangePrivacyComboBox.ItemIndex != (int)privacy)
        {
            ChangePrivacyComboBox.Select((int)privacy);
        }

        if (isChange && IsHost)
        {
            LogMessage(privacy switch
            {
                TablePrivacy.Public => Applet.LookupString(TextId.AnyoneMayJoin),
                TablePrivacy.Protected => Applet.LookupString(TextId.OnlyInvitedMayPlay),
                _ => Applet.UiText("table_is_private", "*** Only people you have invited may come to your table now. Whoever is here already may stay."),
            }, RgbColor.Blue);
        }
    }

    /// <summary>The server refused what we asked.</summary>
    private void OnRefused(TableCommandKind kind, Refusal why, string name)
    {
        switch (kind)
        {
            case TableCommandKind.PlaceBall:
                _poolArea.Player.Do(InputKind.Answer);
                break;
            case TableCommandKind.ChooseGroup:
                _chosenIn = 0;
                break;
            case TableCommandKind.Start:
                _startPressed = false;
                break;
            case TableCommandKind.SetPrivacy:
                ShowPrivacy(isChange: false);
                break;
        }

        if (RefusalTexts.Of(Applet, Number, why, name) is { } text && !Screens.IsMove(kind))
        {
            LogMessage($"*** {text}", RgbColor.Blue);
            ShowAlert(text);
        }

        Refresh();
    }

    private void OnCancelRefused(string name)
    {
        var text = Applet.UiText("wont_cancel", "{0} won't cancel the game.", Applet.GetId(name)?.Caption ?? name);
        LogMessage($"*** {text}", RgbColor.Blue);
        ShowAlert(text);
    }

    private void ShowAlert(string text) => _ = new OkDialog(_tableControlContainer!, text, Applet, TitleOf(Applet.LookupString(TextId.AlertDialogTitle)));

    public YahooControl GetTableControlContainer() => _tableControlContainer!;

    public YahooControl Front => _tableControlContainer!;

    public int GetChatRows() => IsSmallWindows() ? 3 : 4;

    public bool AllowsKidsChat() => false;

    public RgbColor WhiteColor => RgbColor.White;

    public RgbColor BlackColor => RgbColor.Black;

    public bool ShowsStartButton() => true;

    public bool ShowsStandButton() => true;

    public YahooComponent? DefaultButton => QuitButton;

    /// <summary>The game-over message, shown once the END ad is resolved.</summary>
    public void ShowQuickMessage(string message)
    {
        if (_endMessage is not null)
        {
            return;
        }

        // Without an ad server the END ad is queued already processed; the applet resolves it
        // (ResolveEndAdvertisement) on its next pass, which opens the game-over dialog without a sponsor.
        _endMessage = new YahooLabel(message);
        _endAdvertisementPending = true;
    }

    /// <summary>Resolves an END ad that has no image: shows the game-over message without a sponsor.</summary>
    private void ResolveEndAdvertisement()
    {
        _endAdvertisementPending = false;
        var message = _endMessage;
        _endMessage = null;

        if (_tableControlContainer is { } container && message is not null)
        {
            _gameOverDialog?.Close();
            _gameOverDialog = new GameOverDialog(container, Applet, message, null, null, TitleOf(Applet.LookupString(TextId.GameOverTitle)));
        }
    }

    public void ProcessEvent(UiEvent e)
    {
        if (e is ActionEvent)
        {
            if (e.Target == ChangePrivacyComboBox)
            {
                _client.SetPrivacy((TablePrivacy)ChangePrivacyComboBox.ItemIndex);
                return;
            }

            if (e.Target == OptionsButton && OptionsButton is not null)
            {
                ShotRecorderFrame.Open(Applet);
                return;
            }

            if (e.Target == HelpButton && HelpButton is not null)
            {
                ClientPlatform.OpenUrl?.Invoke($"http://{Applet.GetParameter("intl_host")}/games/helphub.html?page={Applet.GetParameter("page_id") ?? "undefined"}");

                return;
            }

            if (e.Target == StartGameButton)
            {
                _client.StartGame();
                _startPressed = true;
                ShowStatus();

                return;
            }

            if (e.Target == StandButton)
            {
                Stand();
                return;
            }

            if (e.Target == InviteButton)
            {
                Applet.OpenInviteFrame(Table);
                return;
            }

            if (e.Target == BootButton)
            {
                Applet.OpenBootFrame(Table);
                return;
            }

            if (e.Target == EndAloneButton)
            {
                _questions.OfferToEndAlone();
            }
        }
    }

    private void ProcessMessages()
    {
        if (Advertisement.Countdown > 0)
        {
            Advertisement.Countdown -= 15;
            Advertisement.UpdateCountdown(Advertisement.Countdown);

            if (Advertisement.Countdown <= 0)
            {
                Advertisement.HideAdvertisement();
                Up();
            }
        }

        if (ClientTime.NowMilliseconds - _refreshTime >= RefreshTime)
        {
            Refresh();
        }

        if (_endAdvertisementPending)
        {
            ResolveEndAdvertisement();
        }
    }

    public void Resign() => _client.Resign();

    public void RequestCancel(bool toLeave) => _client.RequestCancel(toLeave);

    public void AnswerCancel(bool accept) => _client.AnswerCancel(accept);

    public void EndAlone(bool forfeit) => _client.EndAlone(forfeit);

    public void Sit(int seat) => _client.Sit(seat);

    public bool SoundEnabled() => SoundCheckBox is not null && SoundCheckBox.IsChecked;

    public void Stand()
    {
        if (_questions.MayGo(TableCommandKind.Stand, Hide))
        {
            _client.Stand();
        }
    }

    /// <summary>The ad finished.</summary>
    private void Up()
    {
        if (_exitAfterAdvertisement)
        {
            _exitAfterAdvertisement = false;
            Exit();
        }

        Refresh();
    }

    // ---- IYesNoHandler (the games table's forfeit question) ----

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

    // ======================= the pool table =======================

    public YahooComboBox GhostStyleComboBox { get; private set; } = null!;

    public YahooComboBox TableColorComboBox { get; private set; } = null!;

    public YahooButton CueControlsButton { get; private set; } = null!;

    public YahooComponent TableColorEditor => _preferences.ColorEditor;

    public YahooComponent CueControlEditor => _preferences.CueEditor;

    public YahooComponent? CustomTableColorPanel { get; set; }

    public YahooComponent? CueControlPanel { get; set; }

    /// <summary>The shooter ran out of time.</summary>
    private void OnTurnTimeElapsed()
    {
        _lastShooter = -1;
        _poolArea.TimeLabel.SetCaption(Formater.FormatTimer(0));
    }

    public void ShowMessage(string message)
    {
        _hint = message;
        ShowStatus();
    }

    public bool PullHintPending { get; set; } = true;

    public ShownGame GetPool() => Pool;

    public bool ShowsBalls => Screens.ShowsBalls(State);

    public Lineup Lineup => _client.Lineup;

    public CueView WatchedCue => _client.Cue;

    public void TellCue(CueView cue) => _client.SetCue(cue);

    public int SitCount => SeatCount;

    /// <summary>Counts the collision for this tick's sound.</summary>
    private void HandleCollision(CollisionKind kind) => _sounds.Count(kind);

    void IPoolAreaHandler.HandleCollision(CollisionKind kind) => HandleCollision(kind);

    private void HandleSetPosition(int index, BallPositionKind kind, Fixed x, Fixed y, Vec roll, int spin)
    {
        // Reused (this runs for every moving ball on every engine step): the sprite copies what it needs.
        _rollVector.SetCoordinates(Fixed.FromRaw(roll.X).ToFloat(), Fixed.FromRaw(roll.Y).ToFloat());
        _poolArea.SetBallPosition(index, kind, _rollVector, Fixed.FromRaw(spin));
    }

    /// <summary>
    /// A display frame (not in the original): with smooth motion on, the balls that the latest engine step moved are drawn
    /// on their way there, by how far the clock is into the next step (<see cref="PoolEngine.Drawn"/>).
    /// </summary>
    private void OnFrame(double nowMilliseconds)
    {
        if (IsClosed || _poolArea.BallSprites.Length == 0)
        {
            return;
        }

        var part = BallView.Whole;

        if (ClientSettings.SmoothMotion)
        {
            var gone = (nowMilliseconds - _client.LastEngineStepMilliseconds) / PoolTableClient.EngineStepMilliseconds;
            part = (int)Math.Clamp(gone * BallView.Whole, 0, BallView.Whole);
        }

        _poolArea.ShowBalls(part);
        // The surface the diagnostics watch (cheap: the frame is looked up once).
        _probeSurface ??= (_shell as TableTitle)?.Frame?.Surface;

        // While balls move (and a little after), the table is drawn on every display frame.
        if (_probeSurface is not null)
        {
            foreach (var sprite in _poolArea.BallSprites)
            {
                if (_poolArea.MovedInTick(sprite.Index) > 0)
                {
                    FrameClock.KeepRendering(_probeSurface, nowMilliseconds + 250);
                    break;
                }
            }
        }

        MotionProbe.Surface = _probeSurface;

        if (MotionProbe.Enabled)
        {
            Probe(nowMilliseconds);
        }
    }

    private object? _probeSurface;
    private BallSprite? _probeBall;
    private long _probeLastMove;

    /// <summary><c>YPOOL_MOTIONTRACE</c>: follows one moving ball (the fastest when it picks one) until it stops.</summary>
    private void Probe(double nowMilliseconds)
    {
        var step = _client.EngineStep;

        if (_probeBall is not null && _poolArea.MovedInTick(_probeBall.Index) > 0)
        {
            _probeLastMove = step;
        }

        if (_probeBall is null || step - _probeLastMove > 3)
        {
            _probeBall = null;
            var best = 0.5f;

            foreach (var sprite in _poolArea.BallSprites)
            {
                var moved = _poolArea.MovedInTick(sprite.Index);

                if (moved > best)
                {
                    best = moved;
                    _probeBall = sprite;
                }
            }

            _probeLastMove = step;
        }

        MotionProbe.BallId = _probeBall?.Index ?? -1;
        MotionProbe.Ball = _probeBall is null ? null : (_probeBall.Left + _probeBall.Radius, _probeBall.Top + _probeBall.Radius);
        MotionProbe.Idle(nowMilliseconds);
    }

    /// <summary>Smooth motion was switched from the keyboard: say so in the table chat.</summary>
    private void OnSmoothMotionChanged(bool on) =>
        LogMessage(on ? "*** Smooth motion on (Ctrl+M to turn off)." : "*** Smooth motion off (Ctrl+M to turn on).", RgbColor.Blue);

    /// <summary>This window's 15 ms timer, plus the applet's message-processing pass.</summary>
    public void HandleTimer(long time)
    {
        if (IsClosed)
        {
            return;
        }

        var now = ClientTime.NowMilliseconds;

        if (now - _cueTime >= 10)
        {
            _poolArea.Tick();
            _cueTime = now;
        }

        // One sound for this tick's collisions.
        if (_sounds.EndTick() is { } sound && SoundEnabled())
        {
            Applet.PlaySound(sound);
        }

        ProcessMessages();
    }

    public bool HaveInitialTimePerMove() => State.Settings.Timer > 0;

    /// <summary>Shows the hint for our turn.</summary>
    public void ShowTurnHint()
    {
        if (_isFirstHint && IsOnPhone)
        {
            _isFirstHint = false;
            ShowMessage(Applet.UiText("touch_hint", "Slide a finger round the cue ball to aim. Pull the power bar down and let go to shoot."));

            return;
        }

        var hint = _isFirstHint ? TextId.DragCueWithLeftButton
            : Pool.BallInHand ? TextId.MayMoveCueBall
            : _lastShooter == MySitIndex ? TextId.ShootAgain
            : TextId.Shoot;
        _isFirstHint = false;
        ShowMessage(Applet.LookupString(hint));
    }

    public bool IsMyTurn() => _client.IsMyTurn;

    private void BeginMyTurn()
    {
        ShowTurnHint();
        Beep();
    }

    /// <summary>The question which group is ours is open while the game waits for our answer, whenever we came.</summary>
    private void FollowGroupQuestion()
    {
        var isAsked = _chosenIn != State.Turn && MayAsk(TableCommandKind.ChooseGroup, (int)BallGroup.Solids);

        if (!isAsked)
        {
            _groupQuestion?.Close();
            _groupQuestion = null;
        }
        else if (_groupQuestion is null && _poolArea.GetContainer() is { } container)
        {
            _groupQuestion = new SelectTypeDialog(this, container);
        }
    }

    public string LookupString(TextId id) => Applet.LookupString(id);

    /// <summary>The game was won.</summary>
    private void OnGameOver(int seat) => ShowQuickMessage(Applet.WinsTheGame(NameInSeat(seat)));

    /// <summary>The game has ended without a winner. A practice game always does.</summary>
    private void OnGameCancelled()
    {
        if (Pool.Training)
        {
            ShowQuickMessage(Applet.LookupString(TextId.GameOverTitle));
            return;
        }

        var text = Applet.UiText("game_canceled", "Game canceled.");
        LogMessage($"*** {text}", RgbColor.Blue);
        ShowQuickMessage(text);
    }

    /// <summary>The training table's Reset button.</summary>
    public void Reset() => _client.Reset();

    // ---- preferences (TablePreferences) ----

    public void ApplyGhostStyleSelection() => _preferences.ApplyGhostStyleSelection();

    public void ApplyTableColorSelection() => _preferences.ApplyTableColorSelection();

    public void HandleCustomTableColorChange(RgbColor color) => _preferences.HandleCustomTableColorChange(color);

    public void HandleTableColorSliderChange(char channel, int value) => _preferences.HandleTableColorSliderChange(channel, value);

    public void HandleCueControlChange(int tapUnits, int maxUnits, int accelerationDelayMilliseconds, int accelerationRampMilliseconds) =>
        _preferences.HandleCueControlChange(tapUnits, maxUnits, accelerationDelayMilliseconds, accelerationRampMilliseconds);

    public bool IsCueControlPanelVisible => _preferences.IsCueControlPanelVisible;

    public void SetCueControlPanelVisible(bool visible) => _preferences.SetCueControlPanelVisible(visible);

    public bool IsCustomTableColorPanelVisible => _preferences.IsCustomTableColorPanelVisible;

    public void SetCustomTableColorPanelVisible(bool visible) => _preferences.SetCustomTableColorPanelVisible(visible);

    /// <summary>A new game started.</summary>
    private void OnGameStarted()
    {
        _gameOverDialog?.Close();
        _gameOverDialog = null;
        _lastShooter = -1;
        _poolArea.ShowBalls();
    }

    public IStringLookup GetApplet() => Applet;

    /// <summary>Chooses our ball group.</summary>
    public void SelectMyGroup(BallGroup group)
    {
        _chosenIn = State.Turn;
        _groupQuestion = null;
        _client.ChooseMyGroup(group);
    }

    public void CallPocket(int pocket) => _client.CallPocket(pocket);

    public bool Strike(int ball, Vec tip, Vec spin) => _client.Strike(ball, tip, spin);

    public bool PlaceBall(int ball, Vec place) => _client.PlaceBall(ball, place.X, place.Y);

    /// <summary>A ball was put somewhere, by us or by the other player.</summary>
    private void OnBallPlaced(PoolBall ball) => _poolArea.Player.Do(InputKind.Answer);

    /// <summary>A strike started.</summary>
    private void OnStrike(int turn)
    {
        _lastShooter = turn;
        _poolArea.HideNumbers();
        _poolArea.ShowGame();
        _poolArea.ShowControls();
    }

    /// <summary>It's <paramref name="turn"/>'s shot.</summary>
    private void OnTurnChanged(int turn)
    {
        _hint = "";

        if (turn == MySitIndex)
        {
            BeginMyTurn();
        }
    }
}
