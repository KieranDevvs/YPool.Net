using System;
using System.Collections.Generic;
using YPool.Client.Drawing;
using YPool.Client.Core.Room;
using YPool.Client.Pool;
using YPool.Client.Room;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;
using YPool.Common.Games;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Table;

/// <summary>
/// The table window: the UI side of Java <c>y.yutils.YahooTable</c> + <c>YahooGamesTable</c> +
/// <c>y.po.YahooPoolTable</c>. The protocol, the game, the engine, the shot clock, the avatar debounce and the aim
/// throttle live in <see cref="PoolTableClient"/>; this class runs the Java UI logic as handlers of its events
/// (one per Java <c>doXxx</c> / <c>handleXxx</c> / <c>PoolHandler</c> callback) and sends through it.
/// </summary>
/// <remarks>
/// Java names are given on each member. Where Java parsed a message itself, the client parses it and raises the
/// matching event; the handler here does what the Java method did after reading its arguments.
/// </remarks>
public sealed class PoolTableWindow : IRoomTableWindow, IGamesTable, IPoolAreaHandler, ITimerHandler,
    ISelectTypeDialogOwner
{
    /// <summary>Java <c>TABLE_COLOR_NAMES</c>.</summary>
    public static readonly string[] TableColorNames = TablePreferences.ColorNames;

    /// <summary>Java <c>TABLE_COLOR_VALUES</c> (the last, Custom, is null).</summary>
    public static readonly RgbColor?[] TableColorValues = TablePreferences.ColorValues;


    private readonly PoolTableClient _client;
    private readonly List<Action> _unsubscribe = [];

    // ---- YahooTable ----
    private Id?[]? _sitId;
    private int[]? _avatars;
    private int _mySitIndex = -1;
    private readonly List<IYahooTableListener> _sitParsers = new(1);

    // The listeners as an array, replaced (not changed) when one is added: notifications iterate it instead of
    // copying the list each time (several times per 15 ms tick). A listener added during a notification isn't
    // notified until the next one, as with the copy.
    private IYahooTableListener[] _sitParserSnapshot = [];

    private readonly YVector _rollVector = new();

    // ---- YahooGamesTable ----
    private PoolControlContainer? _tableControlContainer;
    private StatusBubble? _statusBubble;
    private string?[] _secondLines = [];
    private string[] _statusText = [];
    private string[] _statusHint = [];
    private bool[] _statusLocked = [];
    private int _freeSeats;
    private string _waitingText = "";
    private bool _isHost;
    private bool[] _sitBegin = [];
    private bool _ready;
    private bool _exitAfterAdvertisement;
    private YahooComponent? _endMessage;
    private bool _endAdvertisementPending;

    // ---- YahooPoolTable ----
    private PoolArea _poolArea = null!;
    private PoolAimer? _poolAimer;
    private TimerEntry? _poolAimerTimer;
    private TimerEntry? _thisTimer;
    private long _cueTime;
    private bool _firstTurnHint = true;     // Java k
    private bool _placeHintPending;         // Java ypt_o
    private bool _chooseHintPending;        // Java m
    private bool _pullHintPending = true;   // Java n
    private bool _aimHintShown;             // Java p
    private readonly PoolSoundMixer _sounds = new();
    private bool _clockCaptionDone;
    private bool _pendingCueSnapshotRestore;
    private bool _pendingEnglishSnapshotRestore;
    private bool _preserveCueSnapshotOnRestore;
    private TablePreferences _preferences = null!;

    /// <summary>Java <c>tableSettings.newTable()</c> + <c>setup(table, applet, connection)</c>.</summary>
    public PoolTableWindow(RoomApplet applet, RoomTable table, PoolTableClient client)
    {
        Applet = applet;
        Table = table;
        _client = client;
        client.LeaveOnCancel = false;
        // YahooPoolTable(): the SaveCancel listener comes first.
        SaveCancel = new SaveCancel(this);
        AddSitParser(SaveCancel);
        // YahooTable.setup
        var seats = GetSeatCount();
        Sits = new SitContainer?[seats];
        _sitId = new Id?[seats];
        _avatars = new int[seats];
        CreateControls();
        Advertisement = _tableControlContainer!.Advertisement;
        Subscribe();

        // oA: the listeners show the window.
        foreach (var listener in _sitParserSnapshot)
        {
            listener.HandleCreateFrame();
        }
    }

    /// <summary>Plugs table windows into a room (Java <c>tableSettings.newTable</c>).</summary>
    public static void Register(RoomApplet applet) => applet.TableWindowFactory = (roomApplet, roomTable, tableClient) => new PoolTableWindow(roomApplet, roomTable, tableClient);

    public RoomApplet Applet { get; }

    public RoomTable Table { get; }

    public PoolTableClient Client => _client;

    public SaveCancel SaveCancel { get; }

    /// <summary>Java <c>r</c>: the advertisement panel over the game area.</summary>
    public Advertisement Advertisement { get; }

    public PoolArea PoolArea => _poolArea;

    /// <summary>The aim display (null until the pool area is made).</summary>
    internal PoolAimer? Aimer => _poolAimer;

    public PoolControlContainer? Container => _tableControlContainer;

    public IReadOnlyList<IYahooTableListener> Listeners => _sitParsers;

    public bool IsClosed => _sitId is null;

    private PoolGame Pool => _client.Pool;

    // ======================= setup =======================

    /// <summary>Java <c>YahooPoolTable.rq</c> → <c>YahooGamesTable.rq</c> → <c>YahooTable.rq</c>.</summary>
    private void CreateControls()
    {
        // YahooPoolTable.rq
        GhostStyleComboBox = new YahooComboBox(Applet.GetTimerHandler());

        foreach (var style in new[] { "White", "Green", "Red", "Ghost" })
        {
            GhostStyleComboBox.AddItem(style);
        }

        TableColorComboBox = new YahooComboBox(Applet.GetTimerHandler());

        foreach (var colorName in TableColorNames)
        {
            TableColorComboBox.AddItem(colorName);
        }

        _preferences = new TablePreferences(this);
        CueControlsButton = new YahooButton("Adjust");
        _preferences.Load();

        // YahooGamesTable.rq
        if (Applet.NoPopupTables)
        {
            AddSitParser(new TableTitle(this));
        }
        else
        {
            AddSitParser(new TableControler(this));
        }

        foreach (var listener in _sitParserSnapshot)
        {
            listener.Initialize();
        }

        _tableControlContainer = new PoolControlContainer(this);
        var seatCount = GetSeatCount();
        _freeSeats = seatCount;
        _secondLines = new string?[seatCount];
        _statusText = new string[seatCount + 1];
        _statusHint = new string[seatCount + 1];
        _statusLocked = new bool[seatCount + 1];
        _sitBegin = new bool[seatCount];

        for (var j = 0; j < seatCount + 1; j++)
        {
            _statusText[j] = _statusHint[j] = "";
        }

        // adv_interval (E / F): only feeds the ad fetch, which is not ported.
        ResignButton = new YahooButton("Resign");
        ChangePrivacyComboBox = new YahooComboBox(Applet.GetTimerHandler());
        ChangePrivacyComboBox.AddItem(Applet.LookupString(0x665000a7));
        ChangePrivacyComboBox.AddItem(Applet.LookupString(0x66500090));

        if (Applet.GetParameter("isladder") is null)
        {
            ChangePrivacyComboBox.AddItem(Applet.LookupString(0x66500092));
        }

        ChangePrivacyComboBox.SetEnabled(false);
        SoundCheckBox = new YahooCheckBox(Applet.LookupString(0x665000b9), null, Applet.SoundEnabled());
        HelpButton = new YahooButton(Applet.LookupString(0x665000a1));
        StartGameButton = new YahooButton(Applet.LookupString(0x665000a4));
        AutoButton = new YahooButton(Applet.LookupString(0x665000a8));
        StandButton = new YahooButton(Applet.NoPopupTables ? Applet.LookupString(0x66500097) : Applet.LookupString(0x665018cd));
        BootButton = new YahooButton(Applet.LookupString(0x665000aa));
        QuitButton = new YahooButton(Applet.LookupString(0x6650009e));

        if (Applet.ShotRecorder is not null)
        {
            OptionsButton = new YahooButton(Applet.UiText("table_options", "Options"));
        }

        InviteButton = new YahooButton(Applet.LookupString(0x665000b7));
        StandButton.SetEnabled(false);
        InviteButton.SetEnabled(false);
        StartGameButton.SetEnabled(false);
        AutoButton.SetEnabled(false);
        BootButton.SetEnabled(false);
        TableSideTabColorBackground = Applet.GetYahooColor("yahoo.games.table_side_tabcolor_bg", RoomApplet.TableHeaderColor.Rgb);
        TableSideTabColorForeground = Applet.GetYahooColor("yahoo.games.table_side_tabcolor_fg", 0xffffff);
        CreateArea();

        // back in YahooPoolTable.rq
        GhostStyleComboBox.Select(3);
        _preferences.FinishLoading();
    }

    /// <summary>Java <c>YahooPoolTable.createArea</c> → <c>YahooGamesTable.createArea</c>.</summary>
    private void CreateArea()
    {
        _poolArea = new PoolArea(this);
        _poolAimer = _poolArea.GetPoolAimer();

        if (IsSmallWindows())
        {
            YahooObjects.Add(_poolArea.English);
            _poolArea.English.SetVisible(true);
        }

        var name = Pool.Rules switch
        {
            EightBallSetup => 0x665016b5,
            NineBallSetup => 0x665016b6,
            _ => 0x665016b7,
        };
        Objects.Add(new YahooLabel(Applet.LookupString(name)));

        // YahooGamesTable.createArea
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

        _waitingText = $"{Applet.LookupString(0x6650009d)}{(GetSeatCount() <= 2 ? "." : Applet.LookupString(0x6650009c))}"
            + $"{(IsRobot() ? Applet.LookupString(0x6650008b) : "")}";
        UpdateTableStatus();
        UpdateWaitingStatus();
        // q = Mp() = the game area: the status bubble lives in it while no game runs.
        _statusBubble = new StatusBubble(false);
        _statusBubble.SetBackColor(RgbColor.White);
        _statusBubble.SetForeColor(RgbColor.Black);
        GameArea.Add(_statusBubble, 0, 0, true);

        // back in YahooPoolTable.createArea
        _poolArea.SetBackColor();
        _preferences.ApplyCurrentTableColor();
        // The engine's 15 ms timer is the client's (it runs the game); the aimer's and this window's are here.
        _poolAimerTimer = Applet.GetTimerHandler().Add(_poolAimer!, 200);
        _thisTimer = Applet.GetTimerHandler().Add(this, 15);
        // The numeric self-test ('ﾟ') is sent by the client when it is created.
    }

    private void Subscribe()
    {
        var client = _client;

        void On<T>(Action<T> handler, Action<Action<T>> add, Action<Action<T>> remove)
        {
            add(handler);
            _unsubscribe.Add(() => remove(handler));
        }

        Action<Player, string> chat = (player, text) => ActionChat(player, text);
        client.Chat += chat;
        _unsubscribe.Add(() => client.Chat -= chat);

        Action<int, int, Player?> sat = DoSit;
        client.Sat += sat;
        _unsubscribe.Add(() => client.Sat -= sat);
        On<int>(DoStand, handler => client.Stood += handler, handler => client.Stood -= handler);

        Action<int, int> avatar = DoChangeAvatar;
        client.SeatAvatarChanged += avatar;
        _unsubscribe.Add(() => client.SeatAvatarChanged -= avatar);
        Action<int, bool> focus = DoFocus;
        client.FocusChanged += focus;
        _unsubscribe.Add(() => client.FocusChanged -= focus);

        Action<string, bool> voice = DoVoice;
        client.Voice += voice;
        _unsubscribe.Add(() => client.Voice -= voice);

        On<string>(DoChangeHost, handler => client.HostChanged += handler, handler => client.HostChanged -= handler);
        On<string>(message => LogMessage(message, RgbColor.Blue), handler => client.TableMessage += handler, handler => client.TableMessage -= handler);

        On<IWireSerializable?>(HandleStop, handler => client.Stopped += handler, handler => client.Stopped -= handler);
        On<bool>(HandleUpdateStatus, handler => client.StatusUpdated += handler, handler => client.StatusUpdated -= handler);
        On<int>(HandleStartTick, handler => client.ClockStarted += handler, handler => client.ClockStarted -= handler);
        On<int>(HandleClockTick, handler => client.ClockTick += handler, handler => client.ClockTick -= handler);

        Action<int, bool> cancelRequest = (seat, save) => SaveCancel.HandleCancelRequest(seat, save);
        client.CancelRequestReceived += cancelRequest;
        _unsubscribe.Add(() => client.CancelRequestReceived -= cancelRequest);
        Action<bool, string> cancelled = OnGameCancelled;
        client.GameCancelled += cancelled;
        _unsubscribe.Add(() => client.GameCancelled -= cancelled);

        Action sitBegin = OnSitBegin;
        client.SitBeginChanged += sitBegin;
        _unsubscribe.Add(() => client.SitBeginChanged -= sitBegin);
        Action started = HandleStart;
        client.Started += started;
        _unsubscribe.Add(() => client.Started -= started);
        Action updated = DoUpdate;
        client.StateUpdated += updated;
        _unsubscribe.Add(() => client.StateUpdated -= updated);

        // PoolHandler (YahooPoolTable)
        Action<int, int, Fixed, Fixed, YIVector?, Vel?> setPosition = HandleSetPosition;
        client.BallSetPosition += setPosition;
        _unsubscribe.Add(() => client.BallSetPosition -= setPosition);
        On<int>(HandleCollision, handler => client.Collision += handler, handler => client.Collision -= handler);

        Action iterate = HandleIterate;
        client.Iterated += iterate;
        _unsubscribe.Add(() => client.Iterated -= iterate);

        On<int>(HandleUpdateCue, handler => client.CueChanged += handler, handler => client.CueChanged -= handler);
        On<int>(HandleUpdateEnglish, handler => client.EnglishChanged += handler, handler => client.EnglishChanged -= handler);

        On<int>(OnChooseGroup, handler => client.ChooseGroup += handler, handler => client.ChooseGroup -= handler);
        On<int>(groups => _poolArea.ShowGroups(groups), handler => client.GroupsAssigned += handler, handler => client.GroupsAssigned -= handler);
        On<int>(pocket => _poolArea.SelectSlot(pocket), handler => client.PocketCalled += handler, handler => client.PocketCalled -= handler);
        On<PoolBall>(ball => _poolArea.BallPlaced(ball), handler => client.BallPlaced += handler, handler => client.BallPlaced -= handler);

        On<ByteArrayData>(OnGameOver, handler => client.GameOver += handler, handler => client.GameOver -= handler);
        On<int>(OnStrike, handler => client.ShotStarted += handler, handler => client.ShotStarted -= handler);
        Action<int, bool> turn = OnTurnChanged;
        client.TurnChanged += turn;
        _unsubscribe.Add(() => client.TurnChanged -= turn);

        Action loaded = () => _poolArea.InitializeBalls();
        client.StateLoaded += loaded;
        _unsubscribe.Add(() => client.StateLoaded -= loaded);
        Action gameStarted = OnGameStarted;
        client.GameStarted += gameStarted;
        _unsubscribe.Add(() => client.GameStarted -= gameStarted);
        Action reset = () => _poolArea.ActivateBalls();
        client.TableReset += reset;
        _unsubscribe.Add(() => client.TableReset -= reset);
        Action timeElapsed = OnTurnTimeElapsed;
        client.TurnTimeElapsed += timeElapsed;
        _unsubscribe.Add(() => client.TurnTimeElapsed -= timeElapsed);

        // Display frames and the smooth-motion setting (not in Java).
        Action<double> frame = OnFrame;
        FrameClock.Frame += frame;
        _unsubscribe.Add(() => FrameClock.Frame -= frame);
        Action<bool> smooth = OnSmoothMotionChanged;
        ClientSettings.SmoothMotionChanged += smooth;
        _unsubscribe.Add(() => ClientSettings.SmoothMotionChanged -= smooth);
    }

    // ======================= YahooTable =======================

    /// <summary>Java <c>addSitParser</c>.</summary>
    public void AddSitParser(IYahooTableListener listener)
    {
        _sitParsers.Add(listener);
        _sitParserSnapshot = [.. _sitParsers];
    }

    /// <summary>Java <c>getRealIndex</c> / <c>getRealSitIndex</c>: the pool table doesn't rotate seats (<c>Kc</c> false).</summary>
    private static int GetRealSitIndex(int seat) => seat;

    public void ChangeAvatar(int index, bool previous)
    {
        if (_mySitIndex >= 0 && GetRealSitIndex(_mySitIndex) == index && Sits[index] is { } seat)
        {
            // The client keeps the avatar counter and sends the change after the 533 ticks.
            _client.CycleAvatar(previous);
            seat.Image.SetImage(Applet.Avatars.Image[_client.SeatAvatars[_mySitIndex]]);
        }
    }

    /// <summary>Java <c>doChangeAvatar</c>.</summary>
    private void DoChangeAvatar(int seat, int avatar)
    {
        if (_avatars is null || seat < 0 || seat >= _avatars.Length)
        {
            return;
        }

        _avatars[seat] = avatar;
        Sits[GetRealSitIndex(seat)]?.Image.SetImage(Applet.Avatars.Image[avatar]);
    }

    /// <summary>Java <c>doFocus</c>.</summary>
    private void DoFocus(int seat, bool flag) => Sits[GetRealSitIndex(seat)]?.NameLabel.SetForeColor(flag ? RgbColor.LightGray : RgbColor.Black);

    /// <summary>Java <c>doSit</c> (+ <c>YahooGamesTable.Rq</c>).</summary>
    private void DoSit(int seat, int avatar, Player? player)
    {
        if (_sitId is null)
        {
            return;
        }

        // Java looked the player up in the room; one the room doesn't know would have thrown.
        var id = player is null ? null : Applet.GetId(player.Name);

        if (id is null)
        {
            return;
        }

        _sitId[seat] = id;
        DoChangeAvatar(seat, avatar);

        // game.setSitState: the client already did.
        if (id.Name == GetMyId())
        {
            _mySitIndex = seat;
            DeactivateControls(seat);
        }

        HandleSeatTaken(seat);
    }

    /// <summary>Java <c>doStand</c>.</summary>
    private void DoStand(int seat)
    {
        if (_sitId is null)
        {
            return;
        }

        _sitId[seat] = null;

        if (seat == _mySitIndex)
        {
            _mySitIndex = -1;
            ActivateControls(seat);
        }

        SetSit1(seat);
    }

    /// <summary>Java <c>doUpdate</c> (after the client read the state; YahooPoolTable's snapshot flags).</summary>
    private void DoUpdate()
    {
        if (Pool.Running && Pool.CurrentState == 0)
        {
            _pendingCueSnapshotRestore = true;
            _pendingEnglishSnapshotRestore = true;
        }
        else
        {
            _pendingCueSnapshotRestore = false;
            _pendingEnglishSnapshotRestore = false;
        }

        _preserveCueSnapshotOnRestore = false;
    }

    public int GetSeatCount() => Table.SeatCount;

    public RgbColor GetBackColor() => RgbColor.White;

    public int GetAvatarWidth(int seat) => 34;

    public int GetAvatarHeight(int seat) => 23;

    public Font GetSeatFont(int seat) => new(Font.FontList[0], Font.Bold, 14);

    public void HandleInformation(int index)
    {
        if (_sitId?[index] is { } id)
        {
            Information(id.Name);
        }
    }

    public void Information(string name) => Applet.Information(name);

    public int GetNumber() => Table.Number;

    public string? GetMyId() => Applet.MyId;

    public Id? GetId(string name) => Applet.GetId(name);

    public int GetMySitIndex() => _mySitIndex;

    public Game GetGame() => Pool;

    public IReadOnlyDictionary<string, string> GetProperties() => Table.Properties;

    public bool IsTicking() => _client.ClockRunning;

    public int GetFinishedGameCount() => _client.FinishedGameCount;

    public bool IsSmallWindows() => Applet.IsSmallWindows();

    /// <summary>Java <c>handleStart</c> (YahooTable → YahooGamesTable → YahooPoolTable).</summary>
    private void HandleStart()
    {
        if (IsClosed)
        {
            return;
        }

        foreach (var listener in _sitParserSnapshot)
        {
            listener.HandleStart();
        }

        // YahooGamesTable
        GameArea.Remove(_statusBubble!);
        UpdateTableStatus();

        if (GetMySitIndex() != -1)
        {
            ResignButton.SetEnabled(true);
        }

        // YahooPoolTable
        _poolArea.ActivateBalls();
        _poolArea.ShowCue();

        if (IsMyTurn())
        {
            RestoreMyTurnViewWithBeep();

            if (_firstTurnHint)
            {
                ShowSeatHint(GetMySitIndex(), Applet.LookupString(0x66501217));
                _firstTurnHint = false;
            }
        }
        else
        {
            Id();
        }

        _poolArea.SwapArrow(Pool.Turn);
        _poolArea.ShowGroups(Pool.GetType0());
        int target;

        if ((target = Pool.Rules.GetTargetBall()) != -1)
        {
            _poolArea.ShowGroups(-1);
            _poolArea.ShowTargetBall(Pool.Turn, target);
        }
    }

    /// <summary>Java <c>handleStartTick</c>: the client runs the clock; the label shows the new time (Java <c>0x97</c>).</summary>
    private void HandleStartTick(int milliseconds)
    {
        if (_clockCaptionDone)
        {
            // zd already set the label.
            _clockCaptionDone = false;
            return;
        }

        // Java: lblTime.setCaption(Formater.formatTimer(l1 / 1000)) (a time in seconds formatted as milliseconds).
        _poolArea.TimeLabel.SetCaption(Formater.FormatTimer(milliseconds / 1000));
    }

    /// <summary>Java <c>handleStop</c> (YahooTable → YahooGamesTable).</summary>
    private void HandleStop(IWireSerializable? data)
    {
        if (IsClosed)
        {
            return;
        }

        foreach (var listener in _sitParserSnapshot)
        {
            listener.HandleStop(data);
        }

        GameArea.Add(_statusBubble!, 0, 0, true);
        UpdateTableStatus();
    }

    /// <summary>Java <c>Kd</c> (YahooTable → YahooPoolTable): the shot clock ticked.</summary>
    private void HandleClockTick(int milliseconds)
    {
        if (IsClosed)
        {
            return;
        }

        foreach (var listener in _sitParserSnapshot)
        {
            listener.HandleTick(milliseconds);
        }

        // The 'ﾑ' at 0 is sent by the client.
        if (milliseconds >= 0 && Pool.CurrentState == 0 && Pool.UseInitialTimePerMove())
        {
            _poolArea.TimeLabel.SetCaption(Formater.FormatTimer(milliseconds + 999));
        }
    }

    public void LogMessage(string text, RgbColor? color) => _tableControlContainer?.ChatList.Append(text, color);

    public void Send(char command) => _client.SendCommand(command);

    public void Send(char command, byte arg) => _client.SendCommand(command, arg);

    public void Send(char command, byte arg0, byte arg1) => _client.SendCommand(command, arg0, arg1);

    public void Send(char command, string arg) => _client.SendCommand(command, arg);

    /// <summary>Java <c>setSit</c> (YahooTable + YahooGamesTable).</summary>
    private void SetSit(int seatIndex)
    {
        if (_sitId is null || Sits[GetRealSitIndex(seatIndex)] is not { } seat)
        {
            return;
        }

        if (_sitId[seatIndex] is not { } id)
        {
            seat.NameLabel.SetBackColor(GetBackColor());
            seat.SetText("");
            seat.Image.SetImage(null);
        }
        else
        {
            seat.NameLabel.SetBackColor(null);
            seat.SetText(id.Caption);
            DoChangeAvatar(seatIndex, _avatars![seatIndex]);
        }

        var free = _sitId[seatIndex] is null;
        seat.SitCard.ShowCard(!free && (!IsRobotName(_sitId[seatIndex]!.Name) || GetMySitIndex() != -1) ? 1 : 0);

        if (!free && IsRobotName(_sitId[seatIndex]!.Name))
        {
            seat.Image.SetImage(Applet.CygaA);
        }
    }

    /// <summary>Java <c>sq</c>: robot players' names start with '~'.</summary>
    private static bool IsRobotName(string name) => name.Length > 0 && name[0] == '~';

    /// <summary>Java <c>Sz</c>: the seat panel (asked for by the pool area).</summary>
    public YahooComponent GetSitContainer(int seat)
    {
        var color = GetSeatColor(seat);
        var color1 = color.Equals(RgbColor.Black) ? RgbColor.Red : color.Brighter().Brighter();
        color = color.Darker();

        return Sits[seat] = new SitContainer(color, color1, 1, 80, this, seat, true);
    }

    /// <summary>Java <c>Wp</c> (YahooGamesTable).</summary>
    private RgbColor GetSeatColor(int seat) => Pool.HasPartner() ? seat % 2 != 0 ? RgbColor.Blue.Darker() : RgbColor.Red.Darker() : RgbColor.Black;

    // ======================= YahooGamesTable =======================

    public SitContainer?[] Sits { get; private set; } = [];

    public YahooComboBox ChangePrivacyComboBox { get; private set; } = null!;

    public YahooCheckBox SoundCheckBox { get; private set; } = null!;

    public YahooButton HelpButton { get; private set; } = null!;

    public YahooButton AutoButton { get; private set; } = null!;

    public YahooButton StartGameButton { get; private set; } = null!;

    public YahooButton StandButton { get; private set; } = null!;

    public YahooButton BootButton { get; private set; } = null!;

    public YahooButton InviteButton { get; private set; } = null!;

    public YahooButton QuitButton { get; private set; } = null!;

    /// <summary>Opens the shot recorder (null when this client doesn't record shots).</summary>
    public YahooButton? OptionsButton { get; private set; }

    public YahooButton ResignButton { get; private set; } = null!;

    public List<YahooComponent> YahooObjects { get; } = [];

    public List<YahooComponent> Objects { get; } = [];

    public YahooComponent? SecondaryArea => null;

    public YahooControl GameArea { get; private set; } = null!;

    public string? TableAdvertisementUrl => null;

    public RgbColor TableSideTabColorBackground { get; private set; } = null!;

    public RgbColor TableSideTabColorForeground { get; private set; } = null!;

    public YesNoDialog? ResignDialog { get; set; }

    /// <summary>Java <c>imHost</c>.</summary>
    public bool IsHost => _isHost;

    /// <summary>Java <c>_r</c>: shows the status line for our seat (with its <c>v[sitId.length]</c> quirk).</summary>
    private void ShowStatus()
    {
        var seatCount = _sitId!.Length;
        var statusIndex = _mySitIndex == -1 ? seatCount : _mySitIndex;
        SetStatusLine(_statusText[statusIndex] != "" && !_statusLocked[seatCount] ? _statusText[statusIndex] : _statusHint[statusIndex]);
    }

    /// <summary>Java <c>actionChat</c> (the client already dropped ignored players).</summary>
    private void ActionChat(Player player, string message)
    {
        if (Applet.IsKids() || Applet.GetId(player.Name) is not { } id)
        {
            return;
        }

        LogMessage($"{id.Caption}: {message}", null);
    }

    /// <summary>Java <c>activateControls</c> (YahooGamesTable + YahooPoolTable): we stood up.</summary>
    private void ActivateControls(int seat)
    {
        ResignButton.SetEnabled(false);
        AutoButton.SetEnabled(false);
        UpdateSitButtons();
        RefreshSeats();
        ShowStatus();
        StandButton.SetEnabled(false);

        // refreshGame: the client's game already has the seats.
        if (Pool.Training)
        {
            _poolArea.HideResetButton();
        }

        if (Pool.Running)
        {
            _poolArea.HideCue();
            _poolArea.Deactivate();
        }
    }

    /// <summary>Java <c>deactivateControls</c> (YahooGamesTable + YahooPoolTable): we sat down.</summary>
    private void DeactivateControls(int seat)
    {
        AutoButton.SetEnabled(true);
        StandButton.SetEnabled(true);
        UpdateBootButton();
        UpdateSitButtons();
        RefreshSeats();

        if (Pool.Training)
        {
            _poolArea.ShowResetButton();
        }

        if (Pool.Running && IsMyTurn())
        {
            RestoreMyTurnViewWithBeep();
        }
    }

    /// <summary>Java <c>addId</c>: a player joined the table.</summary>
    public void AddId(Id id)
    {
        if (_tableControlContainer is not { } container)
        {
            return;
        }

        container.IdList.Add(id.Caption, id);
        LogMessage($"*** {id.Caption}{Applet.LookupString(0x6650009f)}", RgbColor.Blue);

        if (id.Name == Applet.MyId)
        {
            _ready = true;
        }
        else if (_ready)
        {
            Beep();
        }

        foreach (var listener in _sitParserSnapshot)
        {
            (listener as IYahooGamesTableListener)?.HandleAddId(id);
        }

        AddToList(id);
        OnPublicFlagsChanged(id, 0, id.PublicFlags);
    }

    /// <summary>Java <c>addToList</c>: the player's rating column.</summary>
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

    /// <summary>Java <c>ar</c>: a player's flags changed (the list's status icons).</summary>
    public void OnPublicFlagsChanged(Id id, int oldFlags, int newFlags)
    {
        if (_tableControlContainer is not { } container || container.IdList.Find(id.Caption, 0) is not { } item)
        {
            return;
        }

        Applet.NotifyChangeFlags(oldFlags, newFlags, container.IdList, item);
    }

    /// <summary>Java <c>beep</c>.</summary>
    public void Beep()
    {
        if (SoundCheckBox.IsChecked())
        {
            Applet.Beep();
        }
    }

    public void BootAll()
    {
        if (!_isHost)
        {
            return;
        }

        foreach (var id in Table.Sit)
        {
            if (id is not null && id.Name != Applet.MyId)
            {
                Applet.Boot(Table.Number, id.Name);
            }
        }
    }

    public bool CanSave() => false;

    /// <summary>Java <c>close</c> (YahooPoolTable → YahooGamesTable → YahooTable).</summary>
    public void CloseWindow()
    {
        if (IsClosed)
        {
            return;
        }

        _preferences.SaveIfChanged();

        if (_poolAimerTimer is not null)
        {
            Applet.GetTimerHandler().Remove(_poolAimerTimer);
        }

        if (_thisTimer is not null)
        {
            Applet.GetTimerHandler().Remove(_thisTimer);
        }

        _poolAimerTimer = _thisTimer = null;

        foreach (var unsubscribe in _unsubscribe)
        {
            unsubscribe();
        }

        _unsubscribe.Clear();

        foreach (var listener in _sitParserSnapshot)
        {
            listener.HandleClose();
        }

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
        _sitId = null;
        _avatars = null;
    }

    /// <summary>Java <c>doChangeHost</c>.</summary>
    private void DoChangeHost(string name)
    {
        if (IsClosed)
        {
            return;
        }

        foreach (var listener in _sitParserSnapshot)
        {
            (listener as IYahooGamesTableListener)?.HandleUpdateTitle(name);
        }

        _isHost = name == GetMyId();

        if (_isHost)
        {
            LogMessage(Applet.LookupString(0x665000af), RgbColor.Blue);
        }

        ChangePrivacyComboBox.SetEnabled(_isHost);
        InviteButton.SetEnabled(_isHost);
        UpdateBootButton();
        UpdateWaitingStatus();
        UpdateSitButtons();
    }

    /// <summary>Java <c>doVoice</c>.</summary>
    private void DoVoice(string name, bool on)
    {
        if (_tableControlContainer is not { } container || GetId(name) is not { } id || container.IdList.Find(id.Caption, 0) is not { } item)
        {
            return;
        }

        if (on)
        {
            container.IdList.PutComponent(new YahooImage(Applet.VoiceImage), item, 0, 0);
        }
        else
        {
            container.IdList.RemoveComponent(item, 0, 0);
        }
    }

    /// <summary>Java <c>Eq</c>: refreshes every seat.</summary>
    private void RefreshSeats()
    {
        for (var i = 0; i < GetSeatCount(); i++)
        {
            SetSit(i);

            if (Sits[i] is { } seat && Pool.HasPartner())
            {
                seat.NameLabel.SetForeColor(GetSeatColor(i));
            }
        }
    }

    public void Exit()
    {
        var ok = true;

        foreach (var listener in _sitParserSnapshot)
        {
            if (listener is IYahooGamesTableListener gamesListener && !gamesListener.CanExit())
            {
                ok = false;
            }
        }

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
        foreach (var listener in _sitParserSnapshot)
        {
            (listener as IYahooGamesTableListener)?.HandleHide();
        }

        Applet.LeaveTable(Table.Number);
    }

    /// <summary>Java <c>hq</c>: Start Game is enabled once everyone may start.</summary>
    private void UpdateStartButton()
    {
        StartGameButton.SetEnabled(_client.Room.NowMilliseconds >= GetTime() && Pool.AllSeatsStarted() && GetMySitIndex() >= 0
            && Advertisement.Countdown <= 0);
    }

    private void UpdateBootButton() => BootButton.SetEnabled(_isHost && !(Pool.Running && Game.IsRated(GetProperties())));

    private long GetTime() => _client.Info.StartTimeMilliseconds;

    /// <summary>Java <c>jq</c>: a player left the table.</summary>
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

        LogMessage($"*** {id.Caption}{Applet.LookupString(0x665000a2)}", RgbColor.Blue);

        if (id.Name != Applet.MyId)
        {
            Beep();
        }
    }

    /// <summary>Java <c>Jq</c>: "waiting for players" while seats are free and we may sit.</summary>
    private void UpdateWaitingStatus()
    {
        var flag = _freeSeats > 0 && (ChangePrivacyComboBox.GetItemIndex() == 0 || Table.Invited || _isHost);
        SetSeatStatus(-1, flag ? Applet.LookupString(0x66500094) : "", false, false);
    }

    /// <summary>Java <c>Kq</c>: the status line for the table's state.</summary>
    private void UpdateTableStatus()
    {
        if (Pool.Running)
        {
            SetSeatStatus(-2, "", false, false);
        }
        else if (GetTime() >= 0 && GetFinishedGameCount() == 0)
        {
            var left = GetTime() - _client.Room.NowMilliseconds;

            if (left < 0)
            {
                left = 0;
            }

            SetSeatStatus(-2, $"{Applet.LookupString(0x66501605)}{Formater.FormatTimer(left + 999)}", false, false);
        }
        else if (!Pool.AllSeatsStarted())
        {
            SetSeatStatus(-2, _waitingText, false, false);
        }
        else
        {
            for (var i = 0; i < GetSeatCount(); i++)
            {
                SetSeatStatus(i, _sitBegin[i] ? Applet.LookupString(0x665000b2) : Applet.LookupString(0x665000a0), false, false);
            }
        }
    }

    /// <summary>Java <c>Lq</c>: a hint for one seat (-3: all, and the watchers).</summary>
    public void ShowSeatHint(int seat, string text) => SetSeatStatus(seat, text, true, false);

    /// <summary>Java <c>Mq</c>.</summary>
    private void SetSeatStatus(int seat, string text, bool hint, bool lockIt)
    {
        if (_sitId is null)
        {
            return;
        }

        var texts = hint ? _statusHint : _statusText;
        var seatCount = _sitId.Length;

        if (seat is -1 or -3)
        {
            texts[seatCount] = text;

            if (lockIt)
            {
                _statusLocked[seatCount] = text != "";
            }
        }

        if (seat is -2 or -3)
        {
            for (var j = 0; j < seatCount; j++)
            {
                SetSeatStatus(j, text, hint, lockIt);
            }
        }

        if (seat >= 0)
        {
            texts[seat] = text;

            if (lockIt)
            {
                _statusLocked[seat] = text != "";
            }
        }

        ShowStatus();
    }

    /// <summary>Java <c>notifyChangePrivacy</c>.</summary>
    public void NotifyChangePrivacy(int privacy)
    {
        if (IsClosed)
        {
            return;
        }

        if (privacy < ChangePrivacyComboBox.GetItemCount())
        {
            ChangePrivacyComboBox.Select(privacy);
        }

        if (_isHost)
        {
            if (privacy == 0)
            {
                LogMessage(Applet.LookupString(0x6650009b), RgbColor.Blue);
            }
            else if (privacy == 1)
            {
                LogMessage(Applet.LookupString(0x665000ac), RgbColor.Blue);
            }
            else if (privacy == 2)
            {
                LogMessage(Applet.LookupString(0x665000a3), RgbColor.Blue);
            }
        }

        UpdateWaitingStatus();
        UpdateSitButtons();
    }

    /// <summary>Java <c>notifyChangeProperties</c>.</summary>
    public void NotifyChangeProperties(IReadOnlyDictionary<string, string> properties)
    {
        foreach (var listener in _sitParserSnapshot)
        {
            listener.HandleSetProperties(properties);
        }
    }

    public void NotifyInvited()
    {
        if (IsClosed)
        {
            return;
        }

        UpdateWaitingStatus();
        UpdateSitButtons();
    }

    /// <summary>Java <c>Nq</c>: sets the status line (and the bubble while no game runs).</summary>
    private void SetStatusLine(string text)
    {
        if (_statusBubble is not null && !Pool.Running)
        {
            _statusBubble.SetText(text);
        }

        _tableControlContainer?.StatusLabel.SetCaption(text);
    }

    /// <summary>Java <c>'9'</c>: who pressed Start.</summary>
    private void OnSitBegin()
    {
        if (IsClosed)
        {
            return;
        }

        Array.Copy(_client.SitBegin, _sitBegin, Math.Min(_sitBegin.Length, _client.SitBegin.Length));
        UpdateTableStatus();
    }

    /// <summary>Java <c>'x'</c>: a cancel went through.</summary>
    private void OnGameCancelled(bool saved, string name)
    {
        if (IsClosed)
        {
            return;
        }

        if (name.Length > 0)
        {
            LogMessage($"{Applet.LookupString(0x665000b5)}{(saved ? Applet.LookupString(0x665000b6) : Applet.LookupString(0x66500096))}", RgbColor.Blue);
        }

        if (name == GetMyId())
        {
            Exit();
        }
    }

    public YahooControl GetTableControlContainer() => _tableControlContainer!;

    public int GetChatRows() => IsSmallWindows() ? 3 : 4;

    public bool AllowsKidsChat() => false;

    public RgbColor GetWhiteColor() => RgbColor.White;

    public RgbColor GetBlackColor() => RgbColor.Black;

    public bool IsRobot() => false;

    public bool ShowsStartButton() => true;

    public bool ShowsStandButton() => true;

    public YahooComponent? GetDefaultButton() => QuitButton;

    /// <summary>Java <c>Pq</c>: the game-over message, shown once the END ad is resolved.</summary>
    public void ShowQuickMessage(string message)
    {
        if (_endMessage is not null)
        {
            return;
        }

        // Java Wh: without an ad server the END ad is queued already processed; the applet resolves it (Uq) on
        // its next pass, which opens the game-over dialog without a sponsor.
        _endMessage = new YahooLabel(message);
        _endAdvertisementPending = true;
    }

    /// <summary>Java <c>Uq</c> for an END ad without an image.</summary>
    private void ResolveEndAdvertisement()
    {
        _endAdvertisementPending = false;
        var message = _endMessage;
        _endMessage = null;

        if (_tableControlContainer is { } container && message is not null)
        {
            _ = new GameOverDialog(container, Applet, message, null, null);
        }
    }

    public void ProcessEvent(UiEvent e)
    {
        if (e is ActionEvent)
        {
            if (e.Target == ChangePrivacyComboBox)
            {
                Send('%', (byte)ChangePrivacyComboBox.GetItemIndex());
                return;
            }

            if (e.Target == OptionsButton && OptionsButton is not null)
            {
                ShotRecorderFrame.Open(Applet);
                return;
            }

            if (e.Target == HelpButton)
            {
                var host = Applet.GetParameter("intl_host") ?? "saddam.virtuaserver.com.br";
                var page = Applet.GetParameter("page_id") ?? "undefined";
                ClientPlatform.OpenUrl?.Invoke(Applet.IsKids()
                    ? "http://saddam.virtuaserver.com.br/help/us/yahooligans/games/"
                    : $"http://{host}/games/helphub.html?page={page}");

                return;
            }

            if (e.Target == StartGameButton)
            {
                Send('B');
                return;
            }

            if (e.Target == StandButton)
            {
                Stand();
                return;
            }

            if (e.Target == InviteButton)
            {
                Applet.InviteFrame.Open(Table.Number);
                return;
            }

            if (e.Target == BootButton)
            {
                Applet.OpenBootFrame(Table);
                return;
            }

            if (e.Target == AutoButton)
            {
                Send('A');
                return;
            }
        }

        foreach (var listener in _sitParserSnapshot)
        {
            if (listener.HandleEvent(e))
            {
                return;
            }
        }
    }

    /// <summary>Java <c>processMessages</c> (YahooTable + YahooGamesTable; the clock and avatar parts run in the client).</summary>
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

        foreach (var listener in _sitParserSnapshot)
        {
            listener.HandleIterate();
        }

        if (IsClosed)
        {
            return;
        }

        if (GetTime() > 0 && !Pool.Running)
        {
            UpdateTableStatus();
        }

        if (_endAdvertisementPending)
        {
            ResolveEndAdvertisement();
        }
    }

    public void Resign() => Send('{', (byte)GetMySitIndex());

    public void Resign(int seat) => Send('{', (byte)seat);

    /// <summary>Java <c>Rq</c> (YahooTable + YahooGamesTable): someone sat down.</summary>
    private void HandleSeatTaken(int seat)
    {
        SetSit(seat);
        UpdateSitButton(seat);
        SetSit(seat);
        _freeSeats--;
        UpdateTableStatus();

        if (_freeSeats == 0)
        {
            UpdateWaitingStatus();
            AutoButton.SetEnabled(false);
        }

        ShowStatus();
        UpdateStartButton();
    }

    /// <summary>Java <c>setSit1</c> (YahooGamesTable): someone stood up.</summary>
    private void SetSit1(int index)
    {
        SetSit(index);

        if (_mySitIndex != -1)
        {
            AutoButton.SetEnabled(true);
        }

        foreach (var listener in _sitParserSnapshot)
        {
            (listener as IYahooGamesTableListener)?.HandleStand(index);
        }

        if (IsClosed)
        {
            return;
        }

        UpdateSitButton(index);
        SetSit(index);
        _freeSeats++;
        UpdateWaitingStatus();
        UpdateStartButton();
        UpdateTableStatus();
    }

    public void Sit(int seat) => Send('T', (byte)seat);

    public bool SoundEnabled() => SoundCheckBox is not null && SoundCheckBox.IsChecked();

    /// <summary>Java <c>stand</c>.</summary>
    public void Stand()
    {
        var ok = true;

        foreach (var listener in _sitParserSnapshot)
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
    }

    /// <summary>Java <c>Up</c>: the ad finished.</summary>
    private void Up()
    {
        if (_exitAfterAdvertisement)
        {
            _exitAfterAdvertisement = false;
            Exit();
        }

        UpdateStartButton();
    }

    private void UpdateSitButton(int seat)
    {
        if (Sits[GetRealSitIndex(seat)] is not { } sit)
        {
            return;
        }

        sit.SitButton.SetEnabled((ChangePrivacyComboBox.GetItemIndex() == 0 || Table.Invited || _isHost) && _mySitIndex == -1
            && (_sitId![seat] is null || IsRobotName(_sitId[seat]!.Name)));
    }

    private void UpdateSitButtons()
    {
        for (var i = 0; i < GetSeatCount(); i++)
        {
            UpdateSitButton(i);
        }
    }

    /// <summary>Java <c>handleUpdateStatus</c>.</summary>
    private void HandleUpdateStatus(bool allSeatsStarted)
    {
        if (IsClosed)
        {
            return;
        }

        UpdateTableStatus();
        UpdateStartButton();
        UpdateBootButton();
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

    // ======================= YahooPoolTable =======================

    public YahooComboBox GhostStyleComboBox { get; private set; } = null!;

    public YahooComboBox TableColorComboBox { get; private set; } = null!;

    public YahooButton CueControlsButton { get; private set; } = null!;

    public YahooComponent TableColorEditor => _preferences.ColorEditor;

    public YahooComponent CueControlEditor => _preferences.CueEditor;

    public YahooComponent? CustomTableColorPanel { get; set; }

    public YahooComponent? CueControlPanel { get; set; }

    /// <summary>Java <c>Ad</c>: the shooter ran out of time.</summary>
    private void OnTurnTimeElapsed()
    {
        ShowSeatHint(-3, "");
        _poolAimer?.HideArrow();
        _poolArea.TimeLabel.SetCaption(Formater.FormatTimer(0));
        _poolArea.HideCue();
        _poolArea.Deactivate();
        _poolAimer?.RequestUpdate();
        _poolArea.ReleasePowerBar();
        _poolAimer?.RequestUpdate();
    }

    public bool CueActive() => _poolArea?.CueSprite is { } cue && cue.IsAiming();

    /// <summary>Java <c>Fd</c>.</summary>
    public void ShowMessage(string s) => ShowSeatHint(GetMySitIndex(), s);

    public bool GetPullHintPending() => _pullHintPending;

    public void SetPullHintPending(bool value) => _pullHintPending = value;

    public List<PoolBall> GetBallInPlayArea() => Pool.GetBallsInPlayArea();

    public YRectangle? GetBounceArea() => Pool.GetProperty("OUT_OF_BOUNCE_AREA") as YRectangle;

    public YIPoint? GetCenterPoint() => Pool.GetProperty("CENTER_POINT") as YIPoint;

    public FixedRectangle? GetInArea() => Pool.Context.Geometry.InArea;

    public Fixed GetLinearFriction() => Pool.Context.Geometry.LinearFriction;

    public Obstacle[]? GetObstacles() => Pool.GetProperty("OBSTACLES") as Obstacle[];

    public FixedRectangle? GetPlayArea() => Pool.Context.Geometry.PlayAreaBalls;

    public YRectangle? GetPocketArea() => Pool.GetProperty("OUT_OF_POCKET_AREA") as YRectangle;

    public PoolGame GetPool() => Pool;

    public object? GetProperty(string name) => Pool.GetProperty(name);

    public Fixed GetRotationFriction() => Pool.Context.Geometry.RotationFriction;

    public Fixed GetSideRotationFriction() => Pool.Context.Geometry.SideRotationFriction;

    public int GetSitCount() => !Pool.Training ? 2 : 1;

    public Pocket[]? GetSlots() => Pool.GetProperty("SLOTS") as Pocket[];

    /// <summary>Java <c>handleColl</c>: counts the collision for this tick's sound.</summary>
    private void HandleCollision(int kind) => _sounds.Count(kind);

    void IPoolAreaHandler.HandleCollision(int kind) => HandleCollision(kind);

    private void HandleIterate() => _poolAimer?.RequestUpdate();

    private void HandleSetPosition(int index, int kind, Fixed x, Fixed y, YIVector? roll, Vel? spin)
    {
        // Reused (this runs for every moving ball on every engine step): the sprite copies what it needs.
        var rollVector = _rollVector;

        if (roll is not null)
        {
            rollVector.SetCoordinates(roll.X.ToFloat(), roll.Y.ToFloat());
        }
        else
        {
            rollVector.SetCoordinates(0.0F, 0.0F);
        }

        _poolArea.SetBallPosition(index, kind, x, y, rollVector, spin);

        if (index < _poolArea.BallSprites.Length)
        {
            _poolArea.BallSprites[index].TrackStep(_client.EngineStep, kind != 1);
        }
    }

    /// <summary>The table's title listener, if it has one (a loop: this runs on every display frame until found).</summary>
    private TableTitle? FindTitle()
    {
        foreach (var listener in _sitParserSnapshot)
        {
            if (listener is TableTitle title)
            {
                return title;
            }
        }

        return null;
    }

    /// <summary>
    /// A display frame (not in Java): with smooth motion on, the balls the latest engine step moved are drawn
    /// between their last two positions, by how far the clock is into the next step. Turned off, balls drawn
    /// between steps go back to their engine positions.
    /// </summary>
    private void OnFrame(double nowMilliseconds)
    {
        if (IsClosed || _poolArea.BallSprites.Length == 0)
        {
            return;
        }

        float alpha = 1;

        if (ClientSettings.SmoothMotion)
        {
            alpha = (float)Math.Clamp((nowMilliseconds - _client.LastEngineStepMilliseconds) / PoolTableClient.EngineStepMilliseconds, 0, 1);
        }

        _poolArea.SmoothBalls(_client.EngineStep, alpha);
        // The surface the diagnostics watch (cheap: the frame is looked up once).
        _probeSurface ??= FindTitle()?.Frame?.Surface;

        // While balls move (and a little after), the table is drawn on every display frame.
        if (_probeSurface is not null)
        {
            foreach (var sprite in _poolArea.BallSprites)
            {
                if (sprite.MovedInStep(_client.EngineStep) > 0)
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

        if (_probeBall is not null && _probeBall.MovedInStep(step) > 0)
        {
            _probeLastMove = step;
        }

        if (_probeBall is null || step - _probeLastMove > 3)
        {
            _probeBall = null;
            var best = 0.5f;

            foreach (var sprite in _poolArea.BallSprites)
            {
                var moved = sprite.MovedInStep(step);

                if (moved > best)
                {
                    best = moved;
                    _probeBall = sprite;
                }
            }

            _probeLastMove = step;
        }

        MotionProbe.BallId = _probeBall?.GetIndex() ?? -1;
        MotionProbe.Ball = _probeBall is null ? null : (_probeBall.Left + _probeBall.Radius, _probeBall.Top + _probeBall.Radius);
        MotionProbe.Idle(nowMilliseconds);
    }

    /// <summary>Smooth motion was switched from the keyboard: say so in the table chat.</summary>
    private void OnSmoothMotionChanged(bool on) =>
        LogMessage(on ? "*** Smooth motion on (Ctrl+M to turn off)." : "*** Smooth motion off (Ctrl+M to turn on).", RgbColor.Blue);

    /// <summary>Java <c>handleTimer</c> (this window's 15 ms timer) + the applet's <c>processMessages</c> pass.</summary>
    public void HandleTimer(long time)
    {
        if (IsClosed)
        {
            return;
        }

        var now = ClientTime.NowMilliseconds;

        if (now - _cueTime >= 10)
        {
            _poolArea.CueSprite.Animate(time);
            _cueTime = now;
        }

        // Our aim goes to the client, which relays it to the watchers at most every `update` seconds.
        if (IsMyTurn() && Pool.CurrentState == 0)
        {
            var cue = _poolArea.CueSprite;

            if (cue.IsChanged())
            {
                _client.SetCue(CueState.FromFloats(cue.Tip.X, cue.Tip.Y, cue.Cue.X, cue.Cue.Y, Math.Min(cue.PullPower, 120)));
                cue.SetChanged(false);
            }

            var english = _poolArea.English;

            if (english.IsChanged())
            {
                _client.SetEnglish(EnglishState.FromFloats(english.Tip.X, english.Tip.Y));
                english.SetChanged(false);
            }
        }

        // Java playPoolSound: one sound for this tick's collisions.
        if (_sounds.EndTick() is { } sound && SoundEnabled())
        {
            Applet.PlaySound(sound);
        }

        ProcessMessages();
    }

    /// <summary>Java <c>handleUpdateCue</c>: the shooter's cue arrived (the client read it into <c>RemoteCue</c>).</summary>
    private void HandleUpdateCue(int turn)
    {
        var sprite = _poolArea.CueSprite;
        var remote = _client.RemoteCue;
        sprite.RemoteTip.SetCoordinates(Fixed.FromRaw(remote.TipX).ToFloat(), Fixed.FromRaw(remote.TipY).ToFloat());
        sprite.RemoteCue.SetCoordinates(Fixed.FromRaw(remote.OffsetX).ToFloat(), Fixed.FromRaw(remote.OffsetY).ToFloat());
        sprite.RemotePower = remote.Power;

        if (!Pool.Running || Pool.CurrentState != 0 || Pool.Turn != turn)
        {
            _pendingCueSnapshotRestore = false;
            _preserveCueSnapshotOnRestore = false;

            return;
        }

        if (_pendingCueSnapshotRestore)
        {
            sprite.SetVisible(true);
            sprite.ApplyRemoteState();
            sprite.SetChanged(false);
            _poolArea.PullCue(sprite.PullPower);
            _pendingCueSnapshotRestore = false;
            _preserveCueSnapshotOnRestore = true;

            return;
        }

        if (GetMySitIndex() == turn)
        {
            _preserveCueSnapshotOnRestore = false;
            return;
        }

        sprite.SetVisible(true);
        sprite.Update();
        sprite.SetChanged(false);
        _poolArea.PullCue(sprite.PullPower);
    }

    /// <summary>Java <c>handleUpdateEnglish</c>.</summary>
    private void HandleUpdateEnglish(int turn)
    {
        var english = _poolArea.English;
        english.Remote.X = Fixed.FromRaw(_client.RemoteEnglish.X).ToFloat();
        english.Remote.Y = Fixed.FromRaw(_client.RemoteEnglish.Y).ToFloat();

        if (!Pool.Running || Pool.CurrentState != 0 || Pool.Turn != turn)
        {
            _pendingEnglishSnapshotRestore = false;
            return;
        }

        if (_pendingEnglishSnapshotRestore)
        {
            english.Update();
            english.SetChanged(false);
            _pendingEnglishSnapshotRestore = false;

            return;
        }

        if (GetMySitIndex() != turn)
        {
            english.Update();
            english.SetChanged(false);
        }
    }

    public bool HaveInitialTimePerMove() => Pool.GetIntProperty("INIT_TIME_PER_MOVE") > 0;

    /// <summary>Java <c>Hd</c>: the hint for my turn.</summary>
    public void ShowTurnHint()
    {
        if (_placeHintPending)
        {
            ShowSeatHint(GetMySitIndex(), Applet.LookupString(0x66501214));
            _placeHintPending = false;

            return;
        }

        if (_firstTurnHint)
        {
            ShowSeatHint(GetMySitIndex(), Applet.LookupString(0x66501217));
            _firstTurnHint = false;

            return;
        }

        if (_chooseHintPending)
        {
            ShowSeatHint(GetMySitIndex(), Applet.LookupString(0x66501259));
            _chooseHintPending = false;

            return;
        }

        if (Pool.GetInitialAimState())
        {
            ShowSeatHint(GetMySitIndex(), Applet.LookupString(0x6650125d));
            return;
        }

        if (_aimHintShown)
        {
            ShowSeatHint(GetMySitIndex(), Applet.LookupString(0x66501253));
            return;
        }

        ShowSeatHint(GetMySitIndex(), Applet.LookupString(0x66501254));
        _aimHintShown = true;
    }

    /// <summary>Java <c>Id</c>: not my turn.</summary>
    private void Id()
    {
        _poolArea.Deactivate();

        if (!Pool.Running || Pool.CurrentState != 0)
        {
            _poolArea.HideCue();
        }

        _aimHintShown = false;
    }

    public bool IsMyTurn()
    {
        var seat = GetMySitIndex();
        return seat >= 0 && Pool.IsSameTurn(seat);
    }

    /// <summary>Java <c>Jd</c>.</summary>
    private void RestoreMyTurnViewWithBeep() => RestoreMyTurnView(true);

    private void RestoreMyTurnView(bool playBeep)
    {
        _poolArea.SelectCueBall();

        if (Pool.Running)
        {
            var preserveCue = _preserveCueSnapshotOnRestore;
            _poolArea.Activate();

            if (preserveCue)
            {
                _poolArea.CueSprite.SetVisible(true);
                _poolArea.CueSprite.ApplyRemoteState();
                _poolArea.CueSprite.SetChanged(false);
            }
            else
            {
                _poolArea.ShowCue();
                var target = Pool.Rules.GetTargetBall();

                if (target != -1)
                {
                    _poolArea.CueSprite.AimTowards(Pool.GetBall(target).ToFloatPoint());
                }
            }

            _poolArea.CueSprite.SetChanged(false);
            _poolArea.English.SetChanged(false);
        }

        ShowTurnHint();

        if (playBeep)
        {
            Beep();
        }
    }

    /// <summary>Java <c>kd</c>: a seat must choose solids or stripes.</summary>
    private void OnChooseGroup(int seat)
    {
        if (GetMySitIndex() == seat)
        {
            _poolArea.HideCue();
            _ = new SelectTypeDialog(this, _poolArea.GetContainer()!);
        }
        else
        {
            ShowSeatHint(GetMySitIndex(), $"{GetSitIdCaption(seat)}{Applet.LookupString(0x665011c5)}");
        }
    }

    /// <summary>Java <c>getSitIdCaption</c>.</summary>
    public string GetSitIdCaption(int seat) => _sitId?[seat] is { } id ? id.Caption : "????";

    public string LookupString(int id) => Applet.LookupString(id);

    /// <summary>Java <c>nd</c>: the game is over (an automatic table restarts in the client).</summary>
    private void OnGameOver(ByteArrayData result)
    {
        var winnerName = "YOU";
        _poolArea.HideCue();

        if (!Pool.Training)
        {
            winnerName = result.ByteAt(0) != 1 ? GetSitIdCaption(1) : GetSitIdCaption(0);
        }

        if (!Pool.Automatic)
        {
            ShowQuickMessage($"{winnerName}{Applet.LookupString(0x66501413)}");
        }
    }

    /// <summary>Java <c>reset</c>: the training table's Reset button.</summary>
    public void Reset() => _client.Reset();

    // ---- preferences (TablePreferences) ----

    public void ApplyGhostStyleSelection() => _preferences.ApplyGhostStyleSelection();

    public void ApplyTableColorSelection() => _preferences.ApplyTableColorSelection();

    public void HandleCustomTableColorChange(RgbColor color) => _preferences.HandleCustomTableColorChange(color);

    public void HandleTableColorSliderChange(char channel, int value) => _preferences.HandleTableColorSliderChange(channel, value);

    public void HandleCueControlChange(int tapUnits, int maxUnits, int accelerationDelayMilliseconds, int accelerationRampMilliseconds) =>
        _preferences.HandleCueControlChange(tapUnits, maxUnits, accelerationDelayMilliseconds, accelerationRampMilliseconds);

    public bool IsCueControlPanelVisible() => _preferences.IsCueControlPanelVisible();

    public void SetCueControlPanelVisible(bool visible) => _preferences.SetCueControlPanelVisible(visible);

    public bool IsCustomTableColorPanelVisible() => _preferences.IsCustomTableColorPanelVisible();

    public void SetCustomTableColorPanelVisible(bool visible) => _preferences.SetCustomTableColorPanelVisible(visible);

    /// <summary>Java <c>Sc</c>: a new game started.</summary>
    private void OnGameStarted()
    {
        _poolArea.ActivateBalls();
        _poolArea.ShowCue();
        _poolArea.Activate();
        _poolArea.SwapArrow(Pool.Turn);
        _poolArea.ShowGroups(Pool.GetType0());

        if (Pool.Rules.IsNineBall)
        {
            _poolArea.ShowNumbers();
        }

        int target;

        if ((target = Pool.Rules.GetTargetBall()) != -1)
        {
            _poolArea.ShowGroups(-1);
            _poolArea.ShowTargetBall(Pool.Turn, target);
        }

        if (!Pool.Training)
        {
            if (IsMyTurn())
            {
                RestoreMyTurnViewWithBeep();

                if (_firstTurnHint)
                {
                    ShowSeatHint(GetMySitIndex(), Applet.LookupString(0x66501217));
                    _firstTurnHint = false;
                }
            }
            else
            {
                Id();
            }
        }
    }

    public IStringLookup GetApplet() => Applet;

    /// <summary>Java <c>selectMyType</c> (the client swaps the type for seat 1).</summary>
    public void SelectMyType(int type) => _client.ChooseMyGroup(type);

    /// <summary>Java <c>setSlot</c>: call a pocket.</summary>
    public void SetSlot(int slot) => _client.CallPocket(slot);

    /// <summary>Java <c>strike()</c>: shoot as aimed (the client applies the contact snap and the break adjustments).</summary>
    public void Strike()
    {
        if (!IsMyTurn() || !Pool.Running || Pool.CurrentState != 0)
        {
            return;
        }

        var cue = _poolArea.CueSprite;

        if (cue.GetSelectedBall() is not { } selected || _poolAimer is null)
        {
            return;
        }

        var cueTip = cue.GetPosition(true).Copy();
        var englishOffset = _poolArea.English.GetPosition().Copy();
        var firstContact = _poolAimer.GetFirstContact();
        var hintBall = _poolAimer.GetIndex();
        _client.Strike(new ShotRequest(selected.Index, cueTip, englishOffset, firstContact, hintBall, cue.PullPower));
    }

    /// <summary>Java <c>updatePB</c>: ball in hand moved.</summary>
    public void UpdatePlacedBall(int index, Fixed x, Fixed y) => _client.PlaceBall(index, x.Raw, y.Raw);

    /// <summary>Java <c>xd</c>: a strike started.</summary>
    private void OnStrike(int turn)
    {
        _poolArea.HideCue();
        _poolAimer?.HideArrow();
        _poolArea.CueSprite.PullPower = 0;
        _poolArea.ReleasePowerBar();
        _poolArea.HideNumbers();
    }

    /// <summary>Java <c>zd</c>: it's <paramref name="turn"/>'s shot (the client restarts the clock right after).</summary>
    private void OnTurnChanged(int turn, bool ballInHand)
    {
        _poolArea.SwapArrow(turn);

        if (Pool.Rules.IsNineBall)
        {
            _poolArea.ShowNumbers();
        }

        int target;

        if ((target = Pool.Rules.GetTargetBall()) != -1)
        {
            _poolArea.ShowGroups(-1);
            _poolArea.ShowTargetBall(turn, target);
        }

        ShowSeatHint(-3, "");

        if (Pool.GetInitialAimState())
        {
            ShowSeatHint(-3, $"{GetSitIdCaption(turn)}{Applet.LookupString(0x665011c6)}");
        }

        if (IsMyTurn())
        {
            RestoreMyTurnViewWithBeep();
        }
        else
        {
            Id();
        }

        if (!Pool.Training)
        {
            var seconds = Pool.GetIntProperty("INIT_TIME_PER_MOVE");

            if (seconds > 0)
            {
                if (Pool.GetInitialAimState())
                {
                    seconds = 180;
                }

                // Java: formatTimer(seconds) (seconds formatted as milliseconds: "0:00").
                _poolArea.TimeLabel.SetCaption(Formater.FormatTimer(seconds));
            }

            // The client's handleStartTick follows (with 3 minutes when there's no timer, and no label change).
            _clockCaptionDone = true;
        }
    }
}
