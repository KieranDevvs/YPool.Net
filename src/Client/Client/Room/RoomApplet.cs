using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using YPool.Client.Awt;
using YPool.Client.Core;
using YPool.Client.Core.Accounts;
using YPool.Client.Core.Room;
using YPool.Client.Core.Text;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using AccountRoutes = YPool.Common.Protocol.AccountRoutes;

namespace YPool.Client.Room;

/// <summary>
/// The room screen: Java <c>AbstractYahooApplet</c> + <c>AbstractYahooGamesApplet</c> + <c>CustomYahooGamesApplet</c>
/// + <c>y.po.YahooPool</c>, without their protocol code, which is <see cref="RoomClient"/>'s. Each Java
/// <c>doXxx</c> handler is here under the same name and runs on the matching <see cref="RoomClient"/> event.
/// </summary>
public class RoomApplet : AwtComponent, IStringLookup, IIdFrameHandler, IYesNoHandler, ITimerHandler
{
    // Rating colours (CustomYahooGamesApplet).
    public static readonly JColor RatingRed = new(200, 48, 48);
    public static readonly JColor RatingOrange = new(248, 162, 96);
    public static readonly JColor RatingPurple = new(152, 100, 200);
    public static readonly JColor RatingBlue = new(96, 152, 200);
    public static readonly JColor RatingGray = new(160, 160, 160);
    public static readonly JColor RatingGreen = new(96, 152, 96);
    private static readonly JColor[] RatingColors = [RatingRed, RatingOrange, RatingPurple, RatingBlue, RatingGray, RatingGreen];
    private static readonly int[] DefaultRatingMilestones = [2100, 1800, 1500, 1300, 1200];

    /// <summary>Java <c>defaultSayLabelColor</c>.</summary>
    public static readonly JColor DefaultSayLabelColor = new(0xffffcc);

    /// <summary>The table frame's header colour (Java <c>YahooTable.c</c>).</summary>
    public static readonly JColor TableHeaderColor = new(0x006699);

    private readonly Dictionary<string, string> _parameters;
    private readonly ClientOptions _clientOptions;
    private readonly HttpClient _http;

    // ---- AbstractYahooApplet ----
    public Processor Processor { get; }

    /// <summary>Java <c>container</c>: the applet's own container (the room screen).</summary>
    public YahooContainer Container { get; }

    public string InternationalCode { get; private set; } = "us";

    public ClientStrings Strings { get; private set; } = null!;

    public UiMessages Ui { get; private set; } = null!;

    /// <summary>Java <c>i</c>: sounds on.</summary>
    public bool SoundOn { get; set; } = true;

    // ---- AbstractYahooGamesApplet ----
    public AvatarImageList Avatars { get; private set; } = null!;

    public JImage[] IdStatusImages { get; } = new JImage[4];

    public Dictionary<string, string> IgnoredNames { get; } = [];

    public RoomTable?[] Tables { get; } = new RoomTable?[256];

    public Dictionary<string, Id> Ids { get; } = [];

    public List<string> Friends { get; private set; } = [];

    /// <summary>Java <c>visibleTables</c>: our open table windows.</summary>
    protected List<object> VisibleTables { get; } = [];

    public Dictionary<string, PrivateChatFrame> PrivateChatTable { get; } = [];

    public Dictionary<string, InformationFrame> InformationTable { get; } = [];

    public Dictionary<string, string> IdProperties { get; } = [];

    public int MyAvatar { get; private set; }

    public long IdFlags { get; private set; }

    public YahooCheckBox InstantMessagesFromFriendsOnlyCheckBox { get; private set; } = null!;
    public YahooCheckBox DeclineAllInvitesCheckBox { get; private set; } = null!;
    public YahooCheckBox ShowLinkToYahooMessengerCheckBox { get; private set; } = null!;
    public YahooCheckBox ShowAllStarMemberShipCheckBox { get; private set; } = null!;
    public YahooCheckBox ProfanityNoneCheckBox { get; private set; } = null!;
    public YahooCheckBox ProfanityWeakCheckBox { get; private set; } = null!;
    public YahooCheckBox ProfanityStrongCheckBox { get; private set; } = null!;

    /// <summary>Java <c>w</c>: extra options (the small-windows check box) shown by the options dialog.</summary>
    public YahooControl ExtraOptions { get; } = new();

    public YahooButton HelpButton { get; private set; } = null!;

    public AvatarList AvatarList { get; private set; } = null!;

    public YahooButton ExitButton { get; private set; } = null!;

    public YahooButton? OptionsButton { get; private set; }

    public YahooDialog OptionsDialogBox { get; private set; } = null!;

    /// <summary>Java <c>C</c>: unused panel kept for the dialogs that reference it.</summary>
    public YahooControl UnusedPanel { get; } = new();

    private int _reconnectCount;
    private bool _disconnected;

    public YahooLabel ConnectionStatusLabel { get; private set; } = null!;

    /// <summary>Java <c>G</c>: the chat area ("Say:" box over the chat list).</summary>
    public YahooControl ChatPanel { get; } = new();

    public YahooTextBox ChatTextBox { get; private set; } = null!;

    public YahooListBox ChatListBox { get; private set; } = null!;

    public YahooListBox IdList { get; private set; } = null!;

    public YahooListBox InviteList { get; private set; } = null!;

    /// <summary>Java <c>connectionState</c>: 0 connected, 1 connecting, 2 exiting, 3 disconnected.</summary>
    public int ConnectionState { get; private set; } = 3;

    private bool _notSystemTested;

    public string? MyId { get; internal set; }

    public Id? CurrentId { get; private set; }

    private string _cookie = "";
    private string _yahooCookie = "";
    private ILoginView? _loginDialog;
    private bool _loginRequestInProgress;
    private string? _loginErrorMessage;
    private string? _accountMode;
    private string _host = "127.0.0.1";
    private int _port;
    private string _yport = "undefined";
    public string? AvatarHost { get; private set; }
    public string ProfilePrefix { get; private set; } = "";
    public bool NoPopupTables { get; private set; } = true;
    public string Room { get; private set; } = "undefined";
    public string Label { get; private set; } = "";
    public string PageTitle { get; private set; } = "";
    public bool NoFaceIcons { get; private set; } = true;
    public PoolTableOptions TableSettings { get; private set; } = null!;
    public bool Closed { get; private set; }

    public GameClient? Game { get; private set; }

    public RoomClient? RoomClient => Game?.Room;

    // ---- CustomYahooGamesApplet ----
    public JImage CygaA { get; private set; } = null!;
    public JImage VoiceImage { get; private set; } = null!;
    public JImage VoiceButtonImage { get; private set; } = null!;
    private IdFrame? _bootFrame;
    protected YahooButton CreateTableButton { get; private set; } = null!;
    protected YahooButton PlayNowButton { get; private set; } = null!;
    protected YahooCheckBox SmallWindowsCheckBox { get; private set; } = null!;
    private readonly YahooControl _rightPanel = new();
    private readonly YahooComponent _emptyComponent = new();
    private YahooComponent? _component;
    protected TableList TableList { get; private set; } = null!;

    /// <summary>Java <c>m</c>: the left column (buttons and ratings legend).</summary>
    protected YahooControl LeftColumn { get; private set; } = null!;

    public IdFrame InviteFrame { get; private set; } = null!;
    public string Provisional { get; private set; } = "provisional";
    public bool IsLadder { get; private set; }
    public bool RatingMilestones { get; private set; }
    private int[] _milestones = [];
    private int _tableColumnIndex;

    // ---- YahooPool ----
    public int Update { get; private set; } = 1;
    public bool YahooAdmin { get; private set; }
    public bool Show9BallOption { get; private set; }

    /// <param name="parameters">The applet parameters (Java <c>getParameter</c>; names are case-insensitive).</param>
    /// <param name="http">For the account requests.</param>
    /// <param name="clientOptions">Options for the client core (e.g. the shot recorder); defaults if null.</param>
    public RoomApplet(IReadOnlyDictionary<string, string> parameters, HttpClient http, ClientOptions? clientOptions = null)
    {
        _parameters = new Dictionary<string, string>(parameters, StringComparer.OrdinalIgnoreCase);
        _http = http;
        _clientOptions = clientOptions ?? new ClientOptions();
        Processor = new Processor();
        Frame = new RoomFrame(this);
        Container = Frame.Container!;
        Processor.DefaultContainer = Container;
    }

    /// <summary>The window the room is shown in (the browser page's applet area in Java).</summary>
    public RoomFrame Frame { get; }

    public string? GetParameter(string name) => _parameters.TryGetValue(name, out var value) ? value : null;

    public string LookupString(int id) => Strings[id];

    public string UiText(string key, string fallback) => Ui.Get(key, fallback);

    public string UiText(string key, string fallback, string? argument) => Ui.Get(key, fallback, argument);

    public TimerEngine GetTimerHandler() => Processor.Timers;

    /// <summary>Records every shot at our tables (null: off for this client). Shown by the table window's Options.</summary>
    public ShotRecorder? ShotRecorder => _clientOptions.ShotRecorder;

    /// <summary>The shot recorder's window, once opened (see <see cref="Table.ShotRecorderFrame.Open"/>).</summary>
    public YahooFrame? ShotRecorderWindow { get; set; }

    /// <summary>Java <c>init</c> + <c>start</c>: loads the strings, builds the room and connects (or asks for a login).</summary>
    public void Start(int width = 1024, int height = 768)
    {
        InternationalCode = GetParameter("intl_code") ?? "us";
        Strings = ClientStrings.Load(InternationalCode);
        Ui = new UiMessages(InternationalCode);
        _clientOptions.InternationalCode = InternationalCode;
        _clientOptions.Strings = Strings;
        // The applet's page is already showing when Java's init runs.
        Frame.SetSize(width, height);
        Frame.SetVisible(true);
        BuildRoom();
        Container.RequestFocus(true);
    }

    /// <summary>Called by the platform's ~15 ms clock.</summary>
    public void Tick(long nowMilliseconds)
    {
        if (Game is { } game && !game.Poll(nowMilliseconds))
        {
            // GameClient raised Disconnected; drop it.
            Game = null;
        }

        Processor.Tick(nowMilliseconds);
    }

    // ===================== AbstractYahooGamesApplet =====================

    /// <summary>Java <c>compareIdsByRating</c>: friends (blue) first, then higher rating, then name.</summary>
    public static int CompareIdsByRating(Id id, Id otherId, ListItem item, ListItem item1)
    {
        if (!Equals(item.Color, item1.Color))
        {
            return !Equals(item.Color, JColor.Blue) ? 1 : -1;
        }

        if (item.Rating != item1.Rating)
        {
            return item.Rating <= item1.Rating ? 1 : -1;
        }

        return string.CompareOrdinal(id.Name, otherId.Name);
    }

    /// <summary>Java <c>action</c> (both applet classes).</summary>
    public override bool Action(JEvent e, object? arg)
    {
        // CustomYahooGamesApplet
        if (e.Target == CreateTableButton)
        {
            CreateTable();
            return false;
        }

        if (e.Target == PlayNowButton)
        {
            PlawNow();
            return false;
        }

        if (e.Target == TableList && arg is TableListAction action)
        {
            JoinTable(action.Table.Number);

            if (action.Seat != -1)
            {
                Sit(action.Table.Number, action.Seat);
            }

            return true;
        }

        if (e.Target == SmallWindowsCheckBox)
        {
            ChangeIdProperty("games_common_smallwindows", SmallWindowsCheckBox.IsChecked());
            return true;
        }

        // AbstractYahooGamesApplet
        if (e.Target == ExitButton)
        {
            CloseRoom();
            ClientPlatform.OpenUrl?.Invoke($"close.html?room={Room}");

            return true;
        }

        if (e.Target == ChatTextBox)
        {
            var input = (arg as string) ?? ChatTextBox.GetText();

            if (input.StartsWith("/open", StringComparison.Ordinal))
            {
                var spaceIndex = input.IndexOf(' ', StringComparison.Ordinal);

                if (spaceIndex != -1)
                {
                    _cookie = input[(spaceIndex + 1)..];
                    _yahooCookie = "";
                }

                _reconnectCount = 0;
                _disconnected = false;

                if (ConnectionState == 3)
                {
                    ConnectToServer();
                }
                else
                {
                    Exit();
                }

                ChatTextBox.SetText("");
            }
            else if (input is "/reconnect" or "/r")
            {
                _reconnectCount = 0;
                _disconnected = false;
                ConnectionState = 3;
                ChatTextBox.SetText("");
                ConnectToServer();
            }
            else if (input.StartsWith("/join", StringComparison.Ordinal))
            {
                var tableSpaceIndex = input.IndexOf(' ', StringComparison.Ordinal);

                if (tableSpaceIndex != -1 && int.TryParse(input[(tableSpaceIndex + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var table))
                {
                    JoinTable(table);
                }
            }
            else if (input.Length > 0)
            {
                ChatListBox.ResumeAutoScroll();
                Chat(input);
                ChatTextBox.SetText("");
            }

            return true;
        }

        if (e.Target == IdList)
        {
            if (IdList.GetSelected() is { Data: Id id })
            {
                Information(id.Name);
            }

            return true;
        }

        if (e.Target == DeclineAllInvitesCheckBox)
        {
            DeclineAllInvites(DeclineAllInvitesCheckBox.IsChecked());
            return true;
        }

        if (e.Target == OptionsButton)
        {
            OptionsDialogBox.Show();
        }
        else
        {
            if (e.Target == InstantMessagesFromFriendsOnlyCheckBox)
            {
                InstantMessagesFromFriendsOnly(arg is bool fromFriendsOnly ? fromFriendsOnly : InstantMessagesFromFriendsOnlyCheckBox.IsChecked());
                return true;
            }

            if (e.Target == ShowLinkToYahooMessengerCheckBox)
            {
                ChangeIdProperty("prowler_g", arg is bool showLink ? showLink : ShowLinkToYahooMessengerCheckBox.IsChecked());
                return true;
            }

            if (e.Target == ShowAllStarMemberShipCheckBox)
            {
                ChangeIdProperty("games_common_hidestar", !(arg is bool showAllStar ? showAllStar : ShowAllStarMemberShipCheckBox.IsChecked()));
                return true;
            }

            if (e.Target == HelpButton)
            {
                //TODO: Create a help window / open a help page. The original Java applet opened a new window with the URL from the "help_url" parameter.
                return true;
            }

            if (e.Target == ProfanityNoneCheckBox)
            {
                ChangeIdProperty("games_common_profanity", "0");
            }
            else if (e.Target == ProfanityWeakCheckBox)
            {
                ChangeIdProperty("games_common_profanity", "1");
            }
            else if (e.Target == ProfanityStrongCheckBox)
            {
                ChangeIdProperty("games_common_profanity", "2");
            }
        }

        return false;
    }

    /// <summary>Java <c>handleEvent</c> (CustomYahooGamesApplet): a name clicked in the table list.</summary>
    public override bool HandleEvent(JEvent e)
    {
        if (e.Target == TableList && e.Id == JEvent.ListSelect && e.Argument is string name)
        {
            Information(name);
            return true;
        }

        return base.HandleEvent(e);
    }

    private void AddIds(IReadOnlyList<string> names, JColor? color)
    {
        foreach (var name in names)
        {
            if (Ids.TryGetValue(name, out var id))
            {
                IdList.SetColor(color, id.IdListItem!);
                InviteList?.SetColor(color, id.InviteListItem!);
            }
        }
    }

    protected void AddIgnored(string name) => IgnoredNames[name] = name;

    public bool AutoMoveEnabled() => GetIdProperty("games_common_automove") == "1";

    public virtual void Ban(string name, int time, string reason) => RoomClient?.Ban(name, time, reason);

    public void Beep() => PlaySound("yog/resource/common/beep.au");

    public void PlaySound(string path)
    {
        if (SoundOn)
        {
            ClientPlatform.PlaySound?.Invoke(path);
        }
    }

    public void Boot(int table, string name) => RoomClient?.Boot(table, name);

    public virtual void ChangeAvatar(int avatar) => RoomClient?.ChangeAvatar(avatar);

    protected void ChangeIdProperty(string key, bool on) => ChangeIdProperty(key, on ? "1" : "0");

    public void ChangeIdProperty(string key, string value)
    {
        IdProperties[key] = value;

        if (IsConnected())
        {
            RoomClient!.SetPreference(key, value);
        }
    }

    public void Chat(string text) => RoomClient?.SendChat(text);

    /// <summary>Java <c>close</c> (applet destroyed).</summary>
    public void Close()
    {
        CloseRoom();
        InviteFrame.SetVisible(false);
        InviteFrame.Dispose();

        if (_bootFrame is not null)
        {
            _bootFrame.SetVisible(false);
            _bootFrame.Dispose();
        }
    }

    public void CloseInformationFrame(string name)
    {
        if (InformationTable.Remove(name, out var frame))
        {
            frame.SetVisible(false);
            frame.Dispose();
        }
    }

    public void CloseRoom()
    {
        _loginDialog?.HideDialog();

        if (Closed)
        {
            return;
        }

        Exit();
        _disconnected = true;
        HandleDisconnect(true);
        Closed = true;

        foreach (var frame in PrivateChatTable.Values.ToList())
        {
            frame.SetVisible(false);
            frame.Dispose();
        }

        foreach (var frame in InformationTable.Values.ToList())
        {
            frame.SetVisible(false);
            frame.Dispose();
        }

        // Java: the browser left the page (Exit Games showed close.html); the desktop host ends the program.
        ClientPlatform.Exit?.Invoke();
    }

    /// <summary>Java <c>closeTable</c> (booted): RoomClient has already left the table.</summary>
    private void CloseTable(int table, string host)
    {
        if (!Closed)
        {
            _ = new OkFrame($"{LookupString(0x6650010b)}{table}{LookupString(0x665000e8)}{host}.", Processor, this);
        }
    }

    public void ConnectToServer()
    {
        if (ConnectionState != 3)
        {
            return;
        }

        ConnectionStatusLabel.SetCaption(LookupString(0x665000f6));
        ConnectionState = 1;
        _ = ConnectAsync();
    }

    private async Task ConnectAsync()
    {
        GameClient game;

        try
        {
            game = await GameClient.ConnectAsync(_clientOptions.Transports, _host, _port, _yport,
                new GameCredentials(_cookie, _yahooCookie), _clientOptions);
        }
        catch (Exception exception)
        {
            Processor.HandleError(exception);
            HandleDisconnect(false);

            return;
        }

        Game = game;
        Subscribe(game);
    }

    private void Subscribe(GameClient game)
    {
        var roomClient = game.Room;

        game.Disconnected += _ => HandleDisconnect(false);
        game.OpenFailed += _ => HandleDisconnect(false);

        roomClient.LoggedIn += SetMyId;
        roomClient.LoginFailed += OnAuthenticationFailed;
        roomClient.Alert += DoAlert;
        roomClient.Chat += (player, text) => { if (GetId(player.Name) is { } id) { DoChat(id, text); } };
        roomClient.TableRemoved += table => DoDoneTable(table.Number);
        roomClient.PlayerEntered += player => DoIdEnter(player.Name, player.Caption);
        roomClient.FlagsChanged += DoChangePrivateFlags;
        roomClient.PingAnswered += player => { if (GetId(player.Name) is { } id) { DoResponsePing(id); } };
        roomClient.PlayerJoinedTable += (player, table) => { if (GetId(player.Name) is { } id) { DoJoinTable(id, table.Number); } };
        roomClient.PingDispatched += DoPingDispatched;
        roomClient.PlayerLeftTable += (player, table) => { if (GetId(player.Name) is { } id) { DoLeaveTable(id, table.Number); } };
        roomClient.SystemMessage += DoSystemMessage;
        roomClient.TableAdded += table => DoNewTable(table.Number, table.Properties, table.StartTimeMilliseconds);
        roomClient.AvatarChanged += player => { if (GetId(player.Name) is { } id) { DoChangeAvatar(player.Avatar, id); } };
        roomClient.TablePrivacyChanged += table => DoChangeTablePrivacy(table.Number, table.Privacy);
        roomClient.Booted += CloseTable;
        roomClient.ShowOptionsRequested += DoShowOptions;
        roomClient.SeatChanged += (table, seat, name) => DoIdSit(table.Number, seat, name);
        roomClient.PlayerLeft += player => { if (GetId(player.Name) is { } id) { DoIdExit(id); } };
        roomClient.InvitationDeclined += (player, reason) => { if (GetId(player.Name) is { } id) { DoDeclineInvite(id, reason); } };
        roomClient.PublicFlagsChanged += (player, _) => { if (GetId(player.Name) is { } id) { DoChangePublicFlags(id, player.PublicFlags); } };
        roomClient.Information += (player, profile, idle) => { if (GetId(player.Name) is { } id) { DoInformation(id, profile, idle); } };
        roomClient.FriendsChanged += (friends, _) => UpdateFriends(friends);
        roomClient.PrivateMessage += DoPrivateChat;
        roomClient.IgnoredAdded += DoIgnore;
        roomClient.InstantMessagesFromFriendsOnlyChanged += DoInstantMessagesFromFriendsOnly;
        roomClient.TablePropertiesChanged += table => DoChangeTableProperties(table.Number, table.Properties);
        roomClient.PreferenceChanged += (key, value) =>
        {
            IdProperties[key] = value;
            UpdateIdProperty(key, value);
        };
        roomClient.Invited += (table, player) => { if (GetId(player.Name) is { } id) { ActionInvite(table.Number, id); } };
        roomClient.RatingChanged += player => { if (GetId(player.Name) is { } id) { DoChangeRating(id, player.Rating); } };
        roomClient.GameRunningPrompt += DoGameRunning;
        roomClient.JoinedTable += OnJoinedTable;
        roomClient.LeftTable += OnLeftTable;
    }

    public virtual void DeclineAllInvites(bool decline) => RoomClient?.SetDeclineAllInvitations(decline);

    private void DoAlert(string message)
    {
        if (!Closed)
        {
            _ = new OkFrame(message, Processor, this);
        }
    }

    private void DoChangeAvatar(int avatar, Id id)
    {
        if (Closed)
        {
            return;
        }

        id.Avatar = avatar;

        if (id.Name == MyId)
        {
            MyAvatar = avatar;
            NotifyFlagsAvatar();
        }

        if (!(RatingMilestones || IsLadder))
        {
            IdList.PutAvatarSquare(avatar, id.IdListItem!, 0);
        }
    }

    private void DoChangePrivateFlags(long flags)
    {
        IdFlags = flags;
        NotifyFlagsAvatar();
    }

    /// <summary>Java <c>doChangePublicFlags</c> (both applet classes).</summary>
    protected virtual void DoChangePublicFlags(Id id, int flags)
    {
        foreach (var table in VisibleTables)
        {
            (table as IRoomTableWindow)?.OnPublicFlagsChanged(id, id.PublicFlags, flags);
        }

        NotifyChangeFlags(id.PublicFlags, flags, IdList, id.IdListItem!);
        id.SetPublicFlags(flags);
    }

    private void DoChangeTablePrivacy(int number, int value)
    {
        if (Closed || Tables[number] is not { } table)
        {
            return;
        }

        TableList.NotifyChangePrivacy(table, value);
        table.Privacy = value;
        (table.YahooTable as IRoomTableWindow)?.NotifyChangePrivacy(value);
    }

    private void DoChangeTableProperties(int number, IReadOnlyDictionary<string, string> properties)
    {
        if (Closed || Tables[number] is not { } table)
        {
            return;
        }

        TableList.NotifyChangeProperties(table, properties);
        (table.YahooTable as IRoomTableWindow)?.NotifyChangeProperties(properties);
    }

    private void DoChat(Id id, string message)
    {
        if (Closed || IsIgnored(id.Name))
        {
            return;
        }

        var color = ChatListBox.GetForeColor();

        if (Friends.Contains(id.Name))
        {
            color = JColor.Blue;
        }
        else if (id.AdminFlags != 0)
        {
            color = JColor.Orange.Darker();
        }

        ChatListBox.Append(id, message, color);
    }

    private void DoDeclineInvite(Id id, string reason)
    {
        // RoomClient has already checked and cleared the "we invited them" flag.
        id.HasSentInvitation = false;
        _ = new OkFrame($"{id.Caption}{LookupString(0x665001f5)}{reason}", Processor, this);
    }

    private void DoDoneTable(int number)
    {
        if (Closed)
        {
            return;
        }

        if (Tables[number] is { } table)
        {
            TableList.NotifyClose(table);
        }

        Tables[number] = null;
    }

    internal void DoIdEnter(string name, string caption)
    {
        if (Closed)
        {
            return;
        }

        var id = new Id(name, caption);
        id.IdListItem = IdList.Add(caption, id);

        if (Friends.Contains(name))
        {
            IdList.SetColor(JColor.Blue, id.IdListItem);
        }

        Ids[name] = id;

        if (id.Name == MyId)
        {
            CurrentId = id;
        }

        if (PrivateChatTable.TryGetValue(name, out var frame))
        {
            frame.AppendMessage($"***{id.Caption} has joined on the room", JColor.Blue);
        }

        // CustomYahooGamesApplet
        id.InviteListItem = InviteList.Add(caption, id);

        if (Friends.Contains(name))
        {
            InviteList.SetColor(JColor.Blue, id.InviteListItem);
        }
    }

    private void DoIdExit(Id id)
    {
        if (Closed)
        {
            return;
        }

        if (PrivateChatTable.TryGetValue(id.Name, out var frame))
        {
            frame.AppendMessage($"***{id.Caption} has left of the room", JColor.Blue);
        }

        IdList.Remove(id.IdListItem!);
        Ids.Remove(id.Name);
        InviteList.Remove(id.InviteListItem!);
    }

    private void DoIdSit(int number, int seat, string name)
    {
        if (Closed || Tables[number] is not { } table)
        {
            return;
        }

        Ids.TryGetValue(name, out var id);

        if (seat >= 0 && seat < table.Sit.Length)
        {
            table.Sit[seat] = id;
        }

        TableList.NotifySit(table, seat, id);
    }

    private void DoIgnore(string name) => AddIgnored(name);

    private void DoInstantMessagesFromFriendsOnly(bool on) => InstantMessagesFromFriendsOnlyCheckBox.SetChecked(on);

    internal void DoInformation(Id id, string profile, int idle)
    {
        if (Closed)
        {
            return;
        }

        if (!InformationTable.TryGetValue(id.Name, out var frame))
        {
            frame = new InformationFrame(this, id, IgnoredNames.ContainsKey(id.Name), profile);
            InformationTable[id.Name] = frame;
        }
        else
        {
            frame.ProfileLabel.SetCaption(profile);
            frame.Pack();
            frame.SetVisible(true);
        }

        frame.SetIdle(idle);
    }

    private void DoJoinTable(Id id, int number)
    {
        if (Closed || Tables[number] is not { } table)
        {
            return;
        }

        id.Tables.Add(table);
        table.Ids.Add(id);

        if (id.Name == MyId && table.YahooTable is IRoomTableWindow window)
        {
            VisibleTables.Add(window);

            foreach (var at in table.Ids)
            {
                window.AddId(at);
            }
        }
        else
        {
            (table.YahooTable as IRoomTableWindow)?.AddId(id);
        }

        // CustomYahooGamesApplet
        TableList.Refresh(table);
        IdList.SetCell(number.ToString(CultureInfo.InvariantCulture), id.IdListItem!, _tableColumnIndex);
        InviteList.SetCell(number.ToString(CultureInfo.InvariantCulture), id.InviteListItem!, _tableColumnIndex);

        if (id.Name == MyId && table.YahooTable is IRoomTableWindow mine)
        {
            mine.NotifyChangePrivacy(table.Privacy);

            if (table.Invited)
            {
                mine.NotifyInvited();
            }
        }
    }

    private void DoLeaveTable(Id id, int number)
    {
        if (Closed || Tables[number] is not { } table)
        {
            return;
        }

        id.Tables.Remove(table);
        table.Ids.Remove(id);
        (table.YahooTable as IRoomTableWindow)?.RemoveId(id);

        if (id.Name == MyId && table.YahooTable is IRoomTableWindow window)
        {
            window.CloseWindow();
            VisibleTables.Remove(window);
            table.YahooTable = null;
        }

        TableList.Refresh(table);
        IdList.SetCell("", id.IdListItem!, _tableColumnIndex);
        InviteList.SetCell("", id.InviteListItem!, _tableColumnIndex);
    }

    internal void DoNewTable(int number, IReadOnlyDictionary<string, string> properties, long time)
    {
        if (Closed)
        {
            return;
        }

        var table = new RoomTable(this, number, properties, time);
        Tables[number] = table;
        TableList.Add(table);
    }

    internal void DoPingDispatched(string name)
    {
        if (InformationTable.TryGetValue(name, out var frame))
        {
            frame.PingLabel.SetCaption(LookupString(0x665000f2));
            frame.PingDispatchTime = ClientTime.NowMilliseconds;
        }
    }

    internal void DoPrivateChat(string name, string message)
    {
        if (Closed || IgnoredNames.ContainsKey(name) || (InstantMessagesFromFriendsOnlyCheckBox.IsChecked() && !Friends.Contains(name)))
        {
            return;
        }

        if (!PrivateChatTable.TryGetValue(name, out var frame))
        {
            frame = new PrivateChatFrame(this, name, InstantMessagesFromFriendsOnlyCheckBox.IsChecked());
            PrivateChatTable[name] = frame;
        }

        frame.AppendMessage(name, message);

        if (!frame.IsVisible)
        {
            frame.SetVisible(true);
        }
    }

    internal void DoResponsePing(Id id)
    {
        if (!InformationTable.TryGetValue(id.Name, out var frame))
        {
            return;
        }

        var myDelay = (int)(frame.PingDispatchTime - frame.PingStartTime);
        var otherDelay = (int)(ClientTime.NowMilliseconds - frame.PingDispatchTime);
        frame.WaitingPingResponse = false;
        frame.PingButton.SetEnabled(true);
        frame.PingLabel.SetCaption($"{id.Caption}{LookupString(0x665000fb)}{Formater.FormatFloat(otherDelay, 1000)}"
            + $"{LookupString(0x665000ea)}{Formater.FormatFloat(myDelay, 1000)}{LookupString(0x6650017c)}");
    }

    private void DoShowOptions() => OptionsDialogBox.Show();

    private void DoSystemMessage(string line)
    {
        if (Closed)
        {
            return;
        }

        ChatListBox.Append($"*** {line}", JColor.Blue);

        if (_notSystemTested)
        {
            SetListsPaintEnabled(true);
            _notSystemTested = false;
            ConnectionStatusLabel.SetCaption($"{LookupString(0x66500125)}{Ids[MyId!].Caption}");

            if (GetParameter("follow") is { } follow)
            {
                SendStatus("GAMEPROWLER FOLLOW");
                Watch(follow);
            }
            // RESOLUTION is sent by RoomClient (ClientOptions.ScreenSizeStatus).
        }
    }

    public void Exit()
    {
        if (IsConnected())
        {
            ConnectionState = 2;
            _ = Game!.ExitAsync();
        }
    }

    public Id? GetId(string name) => Ids.GetValueOrDefault(name);

    public string? GetIdProperty(string key) => IdProperties.GetValueOrDefault(key);

    public JColor GetYahooColor(string path, int defaultColor)
    {
        if (GetParameter(path) is { } colorText && int.TryParse(colorText, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
        {
            return new JColor(rgb);
        }

        return new JColor(defaultColor);
    }

    /// <summary>Java <c>Gi</c>: the room is ready to build.</summary>
    public void BuildRoom()
    {
        NoPopupTables = GetParameter("yahoo.games.nopopuptables") != "true";

        try
        {
            InitializeProperties();
        }
        catch (Exception exception)
        {
            Processor.HandleError(exception);
            Closed = true;
        }
    }

    /// <summary>Java <c>handleDisconnect</c> (both applet classes).</summary>
    public void HandleDisconnect(bool success)
    {
        if (Closed)
        {
            return;
        }

        Game = null;

        if (ConnectionState == 1)
        {
            ConnectionStatusLabel.SetCaption(LookupString(0x66500118));
            ConnectionState = 3;

            if (!success)
            {
                _ = new OkDialog(Container, LookupString(0x66500105), this);
            }
        }
        else
        {
            foreach (var table in VisibleTables)
            {
                (table as IRoomTableWindow)?.CloseWindow();
            }

            VisibleTables.Clear();
            ConnectionStatusLabel.SetCaption(LookupString(0x66500123));
            ConnectionState = 3;
            IdList.Clear();
            IgnoredNames.Clear();
            ChatListBox.Clear();
            Array.Clear(Tables);
            Ids.Clear();

            if (!_disconnected && !success)
            {
                _reconnectCount++;
                ConnectToServer();
            }
        }

        // CustomYahooGamesApplet
        InviteList.Clear();
        TableList.ClearAll();
    }

    public void HandleError(Exception exception) => Processor.HandleError(exception);

    public void HandlePrivateChatClose(string name)
    {
        if (PrivateChatTable.Remove(name, out var frame))
        {
            frame.SetVisible(false);
            frame.Dispose();
        }
    }

    /// <summary>Java <c>handleTimer</c> (every 15 ms). Table timers and ads are RoomClient's / gone.</summary>
    public void HandleTimer(long elapsedMs)
    {
    }

    public bool IdPropertyContains(long flag) => (IdFlags & flag) != 0;

    public virtual void Ignore(string name) => RoomClient?.Ignore(name);

    public void IgnoreName(string name)
    {
        if (name == MyId)
        {
            _ = new OkFrame(LookupString(0x6650011d), Processor, this);
        }
        else
        {
            AddIgnored(name);
            Ignore(name);
        }
    }

    protected virtual void InstantMessagesFromFriendsOnly(bool on) => RoomClient?.SetInstantMessagesFromFriendsOnly(on);

    public void Information(string name) => RoomClient?.RequestInformation(name);

    /// <summary>
    /// Java <c>initProperties</c>: YahooPool → CustomYahooGamesApplet → AbstractYahooGamesApplet, interleaved as in
    /// Java (the base class's part runs in the middle of CustomYahooGamesApplet's).
    /// </summary>
    protected virtual void InitializeProperties()
    {
        // ---- YahooPool ----
        if (int.TryParse(GetParameter("update"), out var update))
        {
            Update = update;
        }

        YahooAdmin = GetParameter("isyahooadmin") is not null;
        Show9BallOption = GetParameter("show_9ball_option") is not null;
        TableSettings = new PoolTableOptions();

        // ---- CustomYahooGamesApplet (first part) ----
        AddComponent(null);
        ConnectionStatusLabel = new YahooLabel();
        RatingMilestones = true;
        IsLadder = GetParameter("isladder") is not null;

        // ---- AbstractYahooGamesApplet ----
        Avatars = new AvatarImageList();
        IdStatusImages[0] = ImageReader.GetImage(IdStatusImage0);
        IdStatusImages[1] = ImageReader.GetImage(IdStatusImage1);
        IdStatusImages[2] = ImageReader.GetImage(IdStatusImage2);
        IdStatusImages[3] = ImageReader.GetImage(IdStatusImage3);

        InstantMessagesFromFriendsOnlyCheckBox = new YahooCheckBox(LookupString(0x66500111));
        DeclineAllInvitesCheckBox = new YahooCheckBox(LookupString(0x66500119));
        ShowLinkToYahooMessengerCheckBox = new YahooCheckBox(LookupString(0x66500b4c));
        ShowAllStarMemberShipCheckBox = new YahooCheckBox(LookupString(0x665016b9), null, true);
        HelpButton = new YahooButton(LookupString(0x66500b4d));
        AvatarList = new AvatarList(Avatars.Image[0].Height * 4);
        ProfanityNoneCheckBox = new YahooCheckBox(LookupString(0x66500e1b), null, true);
        ProfanityWeakCheckBox = new YahooCheckBox(LookupString(0x66500e1d), ProfanityNoneCheckBox, false);
        ProfanityStrongCheckBox = new YahooCheckBox(LookupString(0x66500e1c), ProfanityWeakCheckBox, false);

        _clientOptions.ReportedAgent = GetParameter("agent") ?? "undefined";
        PageTitle = GetParameter("page_title") is { } title && title != "undefined" ? title : "YPool.Net";
        _cookie = GetParameter("cookie") ?? string.Empty;
        _yahooCookie = GetParameter("ycookie") ?? string.Empty;
        ProfilePrefix = GetParameter("profile_prefix") ?? string.Empty;
        AvatarHost = GetParameter("avatar_host");

        var color = GetYahooColor("yahoo.games.ante_bg", 0x999966);
        var color1 = GetYahooColor("yahoo.games.ante_bbbackground", 0xcccc99);
        var color2 = GetYahooColor("yahoo.games.ante_bboutlinelight", 0xcccc99);
        var color3 = GetYahooColor("yahoo.games.ante_bbshadow", 0x999966);
        var color4 = GetYahooColor("yahoo.games.ante_bboutlinedark", 0x333300);
        NoFaceIcons = GetParameter("yahoo.games.nofaceicons") != "true";
        Container.SetColors(JColor.Black, color, color1, color4, color2, color3);

        if (_cookie == "undefined")
        {
            _cookie = "";
        }

        if (_yahooCookie == "undefined")
        {
            _yahooCookie = "";
        }

        _port = int.TryParse(GetParameter("port"), out var port) ? port : 0;
        _yport = GetParameter("yport") ?? "undefined";
        _host = GetParameter("host") ?? "127.0.0.1";
        _accountMode = GetParameter("account_mode");

        ExitButton = new YahooButton(LookupString(0x665000f9));
        ChatListBox = new YahooListBox(ChatRowCount(), 100, 1, -1, null, false, false, true, Avatars.Image);
        ChatListBox.SetWrapLines(true);
        IdList = CreateIdList(true, 2);
        var sayLabel = new YahooLabel(LookupString(0x665000fd));
        sayLabel.SetBackColor(DefaultSayLabelColor);
        ChatTextBox = new YahooTextBox(GetTimerHandler());

        ChatPanel.Add(sayLabel, 1, 1, 0, 0);
        ChatPanel.Add(ChatTextBox, 1, 1, 1, 0, false);
        ChatPanel.Add(ChatListBox, 2, 1, 0, 1, true);

        OptionsDialogBox = new OptionsDialog(Container, this);
        Room = GetParameter("room") ?? "undefined";
        Label = GetParameter("label") is { Length: > 0 } label && label != "undefined" ? label : FallbackRoomLabel(Room);
        UpdateOuterWindowTitle();

        Processor.Timers.Add(this, 15);

        // ---- CustomYahooGamesApplet (rest) ----
        Provisional = LookupString(0x665000f4);
        SmallWindowsCheckBox = new YahooCheckBox(LookupString(0x66500108));

        var twoSeats = TableSettings.GetSitCount() == 2;
        _tableColumnIndex = !RatingMilestones && !IsLadder ? 1 : 2;

        LeftColumn = new YahooControl();
        _rightPanel.Add(LeftColumn, 10, 3, 0, 1, 4, 0, 1, 4, 4, 0, 0);

        CygaA = ImageReader.GetImage(CygaAImage);
        VoiceImage = ImageReader.GetImage(VoiceImageData);
        VoiceButtonImage = ImageReader.GetImage(DImage);

        CreateTableButton = new YahooButton(LookupString(0x66500106));
        PlayNowButton = new YahooButton(LookupString(0x665000f7));
        InviteList = CreateIdList(true, 10);
        InviteFrame = new IdFrame(this, Processor, this, InviteList, LookupString(0x66500180), true);

        _rightPanel.Add(IdList, 10, 3, 0, 1, twoSeats ? 4 : 3, 3, twoSeats ? 1 : 2, 4, 0, 4, 4);

        var statusBorder = new YahooControl();
        statusBorder.SetBackColor(JColor.Black);
        _rightPanel.Add(statusBorder, 10, 2, 0, 2, 1, 1, 2, 4, 4, 0, 4);
        var statusInner = new YahooControl();
        statusInner.Add(ConnectionStatusLabel, 1, 1, 0, 0, true, 1, 1, 1, 1);
        statusBorder.Add(statusInner, 1, 1, 0, 0, true, 1, 1, 1, 1);
        ConnectionStatusLabel.SetBackColor(GetYahooColor("yahoo.games.ante_tip_bg", 0xff9966));
        ConnectionStatusLabel.SetForeColor(GetYahooColor("yahoo.games.tablelist_fg", 255));

        TableList = CreateTableList();
        _rightPanel.Add(TableList, 17, 1, 3, TableSettings.GetSitCount() != 2 ? 3 : 2, 1, 1, 1, 4, 4, 0, 4);

        if (RatingMilestones)
        {
            var legend = new YahooControl();
            var panel = new YahooPannel(LookupString(0x66500128), legend, TableHeaderColor, JColor.White);
            legend.SetBackColor(JColor.White);
            _milestones = [.. DefaultRatingMilestones];

            for (var i = 0; i < DefaultRatingMilestones.Length; i++)
            {
                var square = new YahooComponent(8, 8);
                square.SetBackColor(RatingColors[i]);
                legend.Add(square, 13, 0, 0, 1, 1, 0, i, 0, 4, 0, 0);
                YahooComponent text = i == 0
                    ? new YahooLabel($"{_milestones[i]}+")
                    : new YahooLabel($"{_milestones[i]}-{_milestones[i - 1] - 1}");
                legend.Add(text, 17, 0, 0, 1, 1, 1, i);
            }

            var green = new YahooImage(null, 8, 8);
            green.SetBackColor(RatingGreen);
            legend.Add(green, 13, 0, 0, 1, 1, 0, RatingColors.Length, 0, 4, 0, 0);
            legend.Add(new YahooLabel("<1200"), 17, 0, 0, 1, 1, 1, RatingColors.Length);

            if (GetParameter("small") is null && !IsSmallWindows())
            {
                LeftColumn.Add(panel, 1, 1, 0, 3);
            }
        }

        if (!IsSmallWindows() && ShowsSmallWindowsOption())
        {
            ExtraOptions.Add(SmallWindowsCheckBox, 1, 1, 0, 0);
        }

        LeftColumn.Add(ExitButton, 15, 2, 0, 1, 1, 0, 10, 4, 0, 4, 0);
        LeftColumn.Add(PlayNowButton, 11, 2, 0, 1, 1, 0, 0);
        LeftColumn.Add(CreateTableButton, 11, 2, 3, 1, 1, 0, 1, 4, 0, 0, 0);
        LeftColumn.Add(new YahooComponent(), 1, 1, 0, 2, true);
        OptionsButton = new YahooButton(LookupString(0x66500d43));
        LeftColumn.Add(OptionsButton, 15, 2, 0, 1, 1, 0, 9, 4, 0, 0, 0);
        _rightPanel.Add(ChatPanel, 10, 1, 2, 2, 1, 1, 4, 4, 4, 4, 4);

        // ---- AbstractYahooGamesApplet (end of initProperties) ----
        if (HasAppletCredentials())
        {
            ConnectToServer();
        }
        else
        {
            PromptForAppletLogin(_loginErrorMessage ?? "Please sign in");
        }
    }

    private static string FallbackRoomLabel(string room)
    {
        if (string.IsNullOrEmpty(room) || room.Equals("undefined", StringComparison.OrdinalIgnoreCase))
        {
            return "";
        }

        var builder = new System.Text.StringBuilder(room.Length);
        var upper = true;

        foreach (var character in room)
        {
            if (character is '_' or '-')
            {
                builder.Append(' ');
                upper = true;
            }
            else if (upper)
            {
                builder.Append(char.ToUpperInvariant(character));
                upper = false;
            }
            else
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }

    private void UpdateOuterWindowTitle() =>
        Frame.Title = $"{PageTitle}{(Label.Length > 0 ? $" - Room: {Label}" : "")}";

    public bool IsConnected() => ConnectionState == 0;

    public bool IsIgnored(string name) => IgnoredNames.ContainsKey(name);

    public bool IsKids() => GetParameter("category") == "kids";

    public bool IsSmallWindows() => GetIdProperty("games_common_smallwindows") == "1";

    public virtual void JoinTable(int table) => RoomClient?.JoinTable(table);

    /// <summary>Java <c>Kg</c>: the sound preference.</summary>
    public void SetSoundPreference(bool on) => ChangeIdProperty("games_common_sound", on ? "1" : "0");

    public void LeaveTable(int table) => RoomClient?.LeaveTable(table);

    public void LogMessage(string message, JColor color) => ChatListBox.Append(message, color);

    public virtual void Mute(string name, int time, string reason) => RoomClient?.Mute(name, time, reason);

    public virtual void NoIgnore(string name) => RoomClient?.Unignore(name);

    public void NoIgnoreName(string name)
    {
        IgnoredNames.Remove(name);
        NoIgnore(name);
    }

    internal void NotifyChangeFlags(int oldFlags, int newFlags, YahooListBox list, ListItem item)
    {
        for (var k = 0; k < IdStatusImages.Length; k++)
        {
            if ((oldFlags & 1 << k) != 0)
            {
                list.RemoveComponent(item, 0, 1);
            }
        }

        var slot = 0;

        for (var k = 0; k < IdStatusImages.Length; k++)
        {
            if ((newFlags & 1 << k) != 0)
            {
                list.PutComponent(new YahooImage(IdStatusImages[k]), item, 0, slot + 1);
                slot++;
            }
        }

        list.Update(item, Id.GetAdminFlags(newFlags), null);
    }

    internal void NotifyFlagsAvatar()
    {
        AvatarList.Clear();

        for (var i = 0; i < 45; i++)
        {
            AvatarList.Add(new YahooImage(Avatars.Image[i]));
        }

        if (MyAvatar < AvatarList.Size())
        {
            AvatarList.SetCurrentAvatar(MyAvatar);
        }
    }

    public void OpenProfile(string name)
    {
        var consolidater = GetParameter("profile_consolidater");
        ClientPlatform.OpenUrl?.Invoke($"{ProfilePrefix}/profile2?name={name}&intl={InternationalCode}"
            + $"{(consolidater is not null ? $"&consolidater={consolidater}" : "")}");
    }

    /// <summary>Java <c>ph</c>: rows in the chat list.</summary>
    public int ChatRowCount() => IsSmallWindows() ? 6 : 9;

    public virtual void Ping(string name) => RoomClient?.Ping(name);

    /// <summary>Java <c>plawNow</c> (sic).</summary>
    public void PlawNow()
    {
        if (IsConnected())
        {
            RoomClient!.PlayNow();
        }
    }

    public virtual void PrivateChat(string name, string message) => RoomClient?.SendPrivateMessage(name, message);

    public void SendPing(InformationFrame frame)
    {
        if (frame.WaitingPingResponse)
        {
            return;
        }

        frame.WaitingPingResponse = true;
        frame.PingButton.SetEnabled(false);
        frame.PingLabel.SetCaption(LookupString(0x665000ff));
        frame.PingStartTime = ClientTime.NowMilliseconds;
        Ping(frame.IdName);
    }

    public void SendStatus(string status) => RoomClient?.SendStatus(status);

    public void SetInstantMessagesFromFriendsOnly(bool on)
    {
        InstantMessagesFromFriendsOnlyCheckBox.SetChecked(on);
        InstantMessagesFromFriendsOnly(on);
    }

    internal void SetMyId(string name)
    {
        if (Closed)
        {
            return;
        }

        MyId = name;
        ConnectionStatusLabel.SetCaption($"{LookupString(0x66500125)}{name}{LookupString(0x66500115)}");
        ConnectionState = 0;
        SetListsPaintEnabled(false);
        _notSystemTested = true;
    }

    public bool SoundEnabled() => GetIdProperty("games_common_sound") == "1";

    private void UpdateFriends(IReadOnlyList<string> friends)
    {
        if (Closed)
        {
            return;
        }

        AddIds(Friends, null);
        Friends = [.. friends];
        AddIds(friends, JColor.Blue);
    }

    /// <summary>Java <c>updateIdProperty</c> (both applet classes).</summary>
    public virtual void UpdateIdProperty(string key, string value)
    {
        switch (key)
        {
            case "games_common_smallwindows":
                SmallWindowsCheckBox.SetChecked(value == "1");
                break;
            case "prowler_g":
                ShowLinkToYahooMessengerCheckBox.SetChecked(value == "1");
                break;
            case "games_common_hidestar":
                ShowAllStarMemberShipCheckBox.SetChecked(value != "1");
                break;
            case "games_common_profanity":
                ProfanityNoneCheckBox.SetChecked(value == "0");
                ProfanityWeakCheckBox.SetChecked(value == "1");
                ProfanityStrongCheckBox.SetChecked(value == "2");
                break;
        }
    }

    public virtual void Watch(string name) => RoomClient?.Watch(name);

    /// <summary>Java <c>Zh</c>: pause or resume painting the lists (while the room fills in at login).</summary>
    private void SetListsPaintEnabled(bool on)
    {
        IdList.SetPaintEnabled(on);
        InviteList?.SetPaintEnabled(on);
        TableList?.SetPaintEnabled(on);
    }

    // ===================== login (AbstractYahooGamesApplet) =====================

    protected bool HasAppletCredentials() => _cookie.Length > 0 && _yahooCookie.Length > 0;

    protected string ExtractIdFromCookie() => _cookie.StartsWith("id=", StringComparison.Ordinal) ? _cookie[3..] : _cookie;

    /// <summary>
    /// Creates the login dialog (intl code, room); tests substitute a fake. By default it is a toolkit dialog over
    /// the room (<see cref="LoginDialog"/>).
    /// </summary>
    public Func<string, string?, ILoginView>? LoginViewFactory { get; set; }

    protected void PromptForAppletLogin(string? message)
    {
        _loginErrorMessage = message;

        if (_loginDialog is null)
        {
            _loginDialog = LoginViewFactory?.Invoke(InternationalCode, GetParameter("room"))
                ?? new LoginDialog(Container, GetTimerHandler(), InternationalCode, GetParameter("room"));
            _loginDialog.Submitted += OnLoginSubmitted;
            _loginDialog.Cancelled += () => _loginRequestInProgress = false;
        }

        _loginDialog.SetBusy(false);
        _loginDialog.SetMessage(message ?? UiText("please_sign_in", "Please sign in"));
        _loginDialog.SetUsername(ExtractIdFromCookie());

        if ("register".Equals(_accountMode, StringComparison.OrdinalIgnoreCase))
        {
            _loginDialog.ShowRegister();
        }
        else if ("change_password".Equals(_accountMode, StringComparison.OrdinalIgnoreCase))
        {
            _loginDialog.ShowChangePassword();
        }
        else
        {
            _loginDialog.ShowSignIn();
        }

        _accountMode = null;
        _loginDialog.Open();
    }

    private AccountClient Accounts
    {
        get
        {
            var web = GetParameter("web_base") ?? "http://127.0.0.1:5080/";

            Uri Url(string parameterName, string endpoint) =>
                GetParameter(parameterName) is { Length: > 0 } url ? new Uri(url) : new Uri(new Uri(web), endpoint);

            return new AccountClient(_http, Url("login_url", AccountRoutes.Login), Url("register_url", AccountRoutes.Register),
                Url("change_password_url", AccountRoutes.ChangePassword));
        }
    }

    private void OnLoginSubmitted(LoginMode mode, string[] fields)
    {
        if (_loginRequestInProgress)
        {
            return;
        }

        switch (mode)
        {
            case LoginMode.SignIn:
                SubmitAppletLogin(fields[0], fields[1]);
                break;
            case LoginMode.Register:
                SubmitAppletRegister(fields[0], fields[1], fields[2]);
                break;
            default:
                SubmitAppletPasswordChange(fields[0], fields[1], fields[2], fields[3]);
                break;
        }
    }

    public void SubmitAppletLogin(string username, string password)
    {
        username = username.Trim();

        if (username.Length == 0 || password.Length == 0)
        {
            PromptForAppletLogin(UiText("enter_user_name_and_password", "Enter user name and password"));
            return;
        }

        _loginRequestInProgress = true;
        _loginErrorMessage = null;
        _loginDialog?.SetBusy(true);
        _loginDialog?.SetMessage(UiText("signing_in", "Signing in..."));
        _ = RunAccountRequest(Accounts.LoginAsync(username, password), response =>
        {
            if (response.Success)
            {
                _cookie = response.Credentials!.Cookie;
                _yahooCookie = response.Credentials.SessionToken;
                _loginErrorMessage = null;
                _loginDialog?.SetBusy(false);
                _loginDialog?.HideDialog();
                ConnectToServer();
            }
            else
            {
                PromptForAppletLogin(response.Message ?? UiText("invalid_login", "Invalid login"));
            }
        });
    }

    public void SubmitAppletRegister(string username, string password, string confirm)
    {
        username = username.Trim();

        if (username.Length == 0 || password.Length == 0 || confirm.Length == 0)
        {
            _loginDialog?.ShowRegister();
            _loginDialog?.SetMessage(UiText("complete_registration_fields", "Complete all registration fields"));

            return;
        }

        _loginRequestInProgress = true;
        _loginDialog?.SetBusy(true);
        _loginDialog?.ShowRegister();
        _loginDialog?.SetMessage(UiText("creating_account", "Creating account..."));
        _ = RunAccountRequest(Accounts.RegisterAsync(username, password, confirm), response => ProcessCredentialResponse(response, true));
    }

    public void SubmitAppletPasswordChange(string username, string current, string newPassword, string confirm)
    {
        username = username.Trim();

        if (username.Length == 0 || current.Length == 0 || newPassword.Length == 0 || confirm.Length == 0)
        {
            _loginDialog?.ShowChangePassword();
            _loginDialog?.SetMessage(UiText("complete_password_fields", "Complete all password fields"));

            return;
        }

        _loginRequestInProgress = true;
        _loginDialog?.SetBusy(true);
        _loginDialog?.ShowChangePassword();
        _loginDialog?.SetMessage(UiText("updating_password", "Updating password..."));
        _ = RunAccountRequest(Accounts.ChangePasswordAsync(username, current, newPassword, confirm), response => ProcessCredentialResponse(response, false));
    }

    /// <summary>Runs an account request and handles the reply on the UI thread (Java's UrlProcessQueue → process(5)).</summary>
    private async Task RunAccountRequest(Task<AccountResponse> request, Action<AccountResponse> handle)
    {
        AccountResponse response;

        try
        {
            response = await request;
        }
        catch (Exception exception)
        {
            response = new AccountResponse(false, null, UiText("login_request_failed", "Login request failed: {0}", exception.Message));
        }

        _loginRequestInProgress = false;
        handle(response);
    }

    /// <summary>Java <c>processSuccessfulCredentialResponse</c>.</summary>
    private void ProcessCredentialResponse(AccountResponse response, bool connectOnSuccess)
    {
        if (response.Success)
        {
            _cookie = response.Credentials!.Cookie;
            _yahooCookie = response.Credentials.SessionToken;
            _loginErrorMessage = null;
            _loginDialog?.SetBusy(false);

            if (connectOnSuccess)
            {
                _loginDialog?.HideDialog();
                ConnectToServer();
            }
            else
            {
                _loginDialog?.ShowSignIn();
                _loginDialog?.SetMessage(response.Message ?? UiText("password_changed_sign_in", "Password changed. Sign in."));
            }

            return;
        }

        _loginDialog?.SetBusy(false);
        _loginDialog?.SetMessage(response.Message ?? UiText("request_failed", "Request failed"));
    }

    /// <summary>Java's <c>AuthenticationFailed</c> path in <c>processMessages</c>.</summary>
    private void OnAuthenticationFailed(string message)
    {
        _disconnected = true;
        ConnectionState = 3;
        _loginErrorMessage = message;
        _cookie = "";
        _yahooCookie = "";
        _loginDialog?.SetBusy(false);
        PromptForAppletLogin(message);
    }

    // ===================== CustomYahooGamesApplet =====================

    private JColor GetRatingColor(int rating)
    {
        if (rating == Id.Provisional)
        {
            return RatingGray;
        }

        if (rating >= 2100)
        {
            return RatingRed;
        }

        if (rating >= 1800)
        {
            return RatingOrange;
        }

        if (rating >= 1500)
        {
            return RatingPurple;
        }

        if (rating >= 1300)
        {
            return RatingBlue;
        }

        if (rating >= 1200)
        {
            return RatingGray;
        }

        return RatingGreen;
    }

    internal void ActionInvite(int number, Id id)
    {
        if (Closed || IsIgnored(id.Name) || Tables[number] is not { } table)
        {
            return;
        }

        table.Invited = true;

        if (table.YahooTable is IRoomTableWindow window)
        {
            _ = new OkFrame($"{id.Caption}{LookupString(0x665000eb)}", Processor, this);
            window.NotifyInvited();
        }
        else
        {
            _ = new InvitedFrame(table, id, this);
        }
    }

    /// <summary>Java <c>addComponent</c>: shows the room (or, without popup tables, a table) in the applet.</summary>
    public void AddComponent(YahooComponent? component)
    {
        component ??= NoPopupTables ? _rightPanel : _emptyComponent;

        if (_component is not null)
        {
            Container.Remove(_component);
        }

        _component = component;

        if (NoPopupTables)
        {
            Container.Add(component, 1, 1, 0, 0, true);
        }
        else
        {
            Container.Add(component, 18, 0, 1, 1, 1, 0, 0, 0, 0, 0, 0);
        }
    }

    public YahooListBox CreateIdList(bool hasTables, int rows)
    {
        var columnCount = 1;

        if (RatingMilestones || IsLadder)
        {
            columnCount++;
        }

        if (hasTables)
        {
            columnCount++;
        }

        var sort = new RatingSort(RatingMilestones, IsLadder, this);
        var result = new YahooListBox(rows, !RatingMilestones && !IsLadder ? 190 : 240, columnCount, 0, sort, hasTables, true, true, Avatars.Image);
        result.SetCell(0, LookupString(0x665000f5));

        if (RatingMilestones || IsLadder)
        {
            result.SetColumnProportion(1, 0.5);
            result.SetCell(1, IsLadder ? LookupString(0x6650011c) : LookupString(0x665000e9));
        }

        if (hasTables)
        {
            result.SetColumnProportion(columnCount - 1, 0.34999999999999998);
            result.SetCell(columnCount - 1, LookupString(0x66500109));
        }

        result.SetBackColor(JColor.White);
        result.SetForeColor(JColor.Black);
        result.Header.SetForeColor(JColor.Black);

        for (var k = 1; k < columnCount; k++)
        {
            result.SetColumnRightAligned(k, true);
        }

        return result;
    }

    private void CreateTable()
    {
        var creator = TableSettings.CreateTableCreator();
        creator.Container = Container;
        creator.Applet = this;
        creator.CreateDialog();
    }

    protected TableList CreateTableList() => new(this, LookupString(0x66500b80), LookupString(0x665000e2));

    public virtual void DeclineInvite(string name, string reason) => RoomClient?.DeclineInvitation(name, reason);

    /// <summary>Java <c>Dm</c>.</summary>
    public virtual bool ShowsSmallWindowsOption() => true;

    private void DoChangeRating(Id id, int rating)
    {
        if (Closed || !(RatingMilestones || IsLadder))
        {
            return;
        }

        id.Rating = rating;

        if (RatingMilestones)
        {
            var color = GetRatingColor(rating);
            IdList.PutRatingSquare(color, id.IdListItem!, 0);
            InviteList.PutRatingSquare(color, id.InviteListItem!, 0);
            TableList.NotifyRatingColor(id, color);
        }

        id.RatingText = rating != Id.Provisional ? rating.ToString(CultureInfo.InvariantCulture) : Provisional;
        IdList.SetCell(id.RatingText, id.IdListItem!, 1);
        InviteList.SetCell(id.RatingText, id.InviteListItem!, 1);

        foreach (var table in VisibleTables)
        {
            if (table is IRoomTableWindow window && window.Table.Ids.Contains(id))
            {
                window.AddToList(id);
            }
        }
    }

    private void DoGameRunning(int number, string message)
    {
        if (!Closed)
        {
            new YesNoDialog(this, Container, message, this, number).Show();
        }
    }

    /// <summary>Java <c>Gm</c>: invite (table &lt; 256) or boot (table + 256) the player with that caption.</summary>
    public void InviteOrBoot(string caption, int table)
    {
        foreach (var id in Ids.Values)
        {
            if (string.Equals(id.Caption, caption, StringComparison.OrdinalIgnoreCase))
            {
                if (table >= 256)
                {
                    Boot(table - 256, id.Name);
                    return;
                }

                id.HasSentInvitation = true;
                Invite(table, id.Name);

                return;
            }
        }
    }

    public void HandleIdClick(string name, int table) => InviteOrBoot(name, table);

    public void HandleNo(YesNoDialog dialog)
    {
    }

    public void HandleYes(YesNoDialog dialog) => JoinTable((int)dialog.Tag!);

    public void Invite(int table, string name) => RoomClient?.Invite(table, name);

    public void MakeTable(TableOptions options) => RoomClient?.CreateTable(options);

    public void OpenBootFrame(RoomTable table)
    {
        var list = new YahooListBox();

        if (_bootFrame is not null)
        {
            _bootFrame.SetVisible(false);
            _bootFrame.Dispose();
        }

        _bootFrame = new IdFrame(this, Processor, this, list, LookupString(0x66500179), false);

        foreach (var id in table.Ids)
        {
            list.Add(id.Caption, id);
        }

        _bootFrame.Open(table.Number + 256);
    }

    public void Sit(int table, int seat) => RoomClient?.Sit(table, seat);

    // ===================== tables =====================

    /// <summary>Creates the table window for a table we joined (Java <c>tableSettings.newTable()</c> + <c>setup</c>).</summary>
    public Func<RoomApplet, RoomTable, PoolTableClient, IRoomTableWindow>? TableWindowFactory { get; set; }

    private void OnJoinedTable(PoolTableClient client)
    {
        if (Tables[client.Number] is not { } table || TableWindowFactory is null)
        {
            return;
        }

        table.YahooTable = TableWindowFactory(this, table, client);
    }

    private void OnLeftTable(PoolTableClient client)
    {
    }

    // ===================== images (string-encoded, from the Java) =====================

    // Converted from the Java source with tools/ui-reference/java_strings.py.
    private const string IdStatusImage0 = "\u000c\u000c\u0017\uff66\u99cc\uff99\u9999\uff99\u9933\uffcc\uffff\uff00\u66cc\uff66\uccff\uff66\u6666\uff99\u6699\uffcc\uccff\uff00\u99ff\uff00\u33cc\uff33\u99cc\uff33\u3399\uff66\u9999\uffff\uffff\uff00f\uff33\u66cc\uff66\u6699\uff99\uccff\uff99\u6666\uffcc\ucc00\uff33\u9999\u00ff\uffff\u0000\u00008\u0000\u000bp\u0006\u000cYCz)t\u0004y!8@\u0005\u0000\u0000\u007f\u007fW\u007fr/;\u0014\u0001uTJ/y\u0002^@?s}\u000d\u007f\u007f\u007f\u007f\u007f?\u007fG/2\u0016aGxp\u001eX\u000fr{\u000d\u0000\u0000\u0018\u0000\u0002`G/o9r$8\u0000JA\u0010\u0010\u0004\u0002\u0000\u007f\u007fG\u007fx\u000f8P\u0000\u0004\u0005R\u0003{\u0004\u001eCGyy\u000e";
    private const string IdStatusImage1 = "\u000c\u000c\u0010\uffaf\u7a00\ufff0\u9105\uffbd\u7200\uffe4\uc274\uff97\u6a00\uffff\uda92\ufff0\uaf32\uffcb\u8904\uffde\ub559\uffe7\uc985\uffff\uffff\uff26\u1a00\uffc3\u9324\uffff\ub74f\uffff\uc970\u00ff\uffff\u007f\u007f\u001f\u007fI?~wVI%5m%;\u0019\u001b\u000fp\u0007\u000e\u007f\u007fS?Vg}^\u001f\u007f}?yo\u007f\u0019\u001foww\u000e\u007f\u007fG?\u007fG{!\\\u0000\u001d`\u0003p\u0011\u001e`\u000fx\u000f\u000f\u007f\u007fk\u007fn\u007fg|s\u007fd\u001f{'n\u001d\u001b\u000fp\u000f\u000f";
    private const string IdStatusImage2 = "\u000c\u000c\u0005\uff99\u9999\ufff7\u0000\uff00\u0000\uffff\u0707\u00ff\uffff\u0000\u0000\u0000\u0000\u0000>\u0000F\u0005\u001bC30\u0004?\u0001\u0010\u0000\u0000\u0000\u0000\u0000\u0000\u0000\u0000\u0000~\u0000N\u0007#Cu`\u000c\u000eA7\u0000\u0000\u0000\u0000\u007f\u007f\u007f\u007f\u007f\u0001\u007f1x\u0004<\u0000\u000fs@>@\u007f\u007f\u007f\u000f";
    private const string IdStatusImage3 = "\u000c\u000c\u0010\uffbe\u8edc\ufffe\ufefc\uff8e\u3abc\uffda\ub2f4\uffc7\u99e8\uff9f\u52d4\uff2e\u1244\uff8b\u31d0\uffa7\u55e9\uff87\u43af\uff6a\u22a3\uffb1\u73e4\uffaa\u6acc\uffbf\u85e4\uff7b\u25b7\u00ff\uffff\u007f\u007fg?L\u0007hzX\"\\\u0007\u0017!T\u001c\u0000\u000fp\u000f\u000f\u007f\u007f'?hg{\u0004W]'xo>;{\u007f\u007f\u007fw\u000e\u007f\u007fK\u007fGw{\u0007?]=8o\";Y;\u000fp\u0007\u000e\u007f\u007fc?\\\u0007t\u0002v\u0000\u0007`\u0001|\u0001>D\u007f\u007f\u007f\u000f";
    private const string CygaAImage = "\u0017\"\u000a\uff97\ucccc\uff99\u9999\uff35\u98cb\uffcb\ucbcb\uff66\u6666\uffcf\uffff\uff00\u0000\uff67\ucd99\uff34\u6666\u00ff\uffff\u007f\u007f\u007f\u007f\u007f\u007fU*U\u007f\u007f\u007f\u007f_\u007fo\u0001\u0000\\\u007f?\u007f\u007fl\u007fk\u0003\u0000t\u007fw\u0000\u0000z\u007f\u001a\u0000\u0000}\u007f\u000d\u0000@~_\u0002\u0000 \u007f?\u0003\u0000P\u007fW\u0000\u0000h\u007f/\u0000\u0000t\u007f5\u0000\u0000z\u007f\u000b\u0000\u0000}?\u000d\u0000@~\u007f\u0002\u0000 \u007fo\u0003\u0000P\u007f\u007f\u0001\u0000l\u007f{\u0000\u0000w?x\u007f\u007f}\u007f\u0000\u0000\u0000\u007f\u007f\u007f\u007f\u007f\u001f\u0000\u0000\u0000\u0000\u0000\u0000\u0000\u0000\u0000\u00000\u0000\u0000\u0000\u0000\u0008\u0000\u0000\u0000\u0000\u0006\u0000*\u0002\u0000\u0003\u0000\u0000\u0002@\u0001\u0000\u0000\u0001`\u0000\u0000@\u00000\u0000\u0000 \u0000\u0018\u0000A\u0010\u0000\u000c@ \u0008\u0000\u0006\u0000\u0000\u0004\u0000\u0003\u0000\u0000\u0002@\u0001\u0000\u0000\u0001`\u0000\u0000@\u00000\u0000\u0000 \u0000\u0018\u0000\u0000\u0010\u0000\u000c\u0001\u0000\u0008\u0000\u0004\u0001\u0000\u0002\u0000\u0001\u007f\u007f\u0000\u0000\u0000\u0000\u0000\u0000\u0000\u0000\u0000\u0000\u0000\u0000\u0000\u0000\u0000\u0000\u0000\u0000\u0000\u0000\u0000\u0000*U*\u0000\u0000\u0000\u0000 \u0000\u0010~\u007f#\u0000@\u007f\u007f\u0010\u0000t\u0003\u0000\u0008\u0000x\u0000\u0000\u0004\u0000\u001d\u0000\u0000\u0002\u0000\u000e\u0000\u0000\u0001 \u0003A@\u0000@C  \u0000h\u0000\u0000\u0010\u00000\u0000\u0000\u0008\u0000:\u0000\u0000\u0004\u0000\u000c\u0000\u0000\u0002@\u000e\u0000\u0000\u0001\u0000\u0003\u0000@\u0000\u0010\u0003\u0000 \u0000\u0000\u0001\u0000\u0010\u0000\u0004\u0000\u0000\u0008@\u0007\u0000\u0000\u0002\u0000\u007f\u007f\u007f\u0000\u0000\u0000\u0000\u0000\u0000\u007f\u007f\u007f\u007f\u007f\u001f\u0000\u0000@\u007f\u0007\u0000\u0000@\u007f\u0003\u0000\u0000@\u007f\u0000\u0000\u0000`?\u0000\u0000\u0000p\u001f\u0000\u0000\u0000x\u000f\u0000\u0000\u0000|\u0007\u0000\u0000\u0000~\u0003\u0000\u0000\u0000\u007f\u0001\u0000\u0000@\u007f\u0000\u0000\u0000`?\u0000\u0000\u0000p\u001f\u0000\u0000\u0000x\u000f\u0000\u0002\u0004|\u0007\u0000~\u0001~\u0003\u0000\u0000\u0000\u007f\u0001\u0000\u0000@\u007f\u0000\u0000\u0000`?\u0000\u0000\u0000p?\u0000\u0000\u0000|\u007f\u0000\u0000\u0000\u007f\u007f\u007f\u007f\u007f\u001f";
    private const string VoiceImageData = "\u000c\u000c\u0002\uff00\u3000\u00ff\uffff{?wov]-[m6[m6[[mv;\u007f}\u000f";
    private const string DImage = "\u0010\u0010\u0005\uff00\u0080\uff80\u8080\uffff\uffff\uff00\u0000\uffc0\uc0c0D@ A\u0004B\u0014\u0010T P\u0002BJ$* (A \u0005\u0005\u0014\"H|\u0003a\u0007\u0000\u000e\u0000t\u0000H\u0007\u0000\u0000\u0000\u0000\u0000\u0000\u0004\u0000\u0008\u0000@\u0000\u0000\u0001@(\u0000\u0010\u0000\u0000\u0001\u0000\u0002\u0000\u0000\u0000 \u0000`\u0007\u0000\u0004\u00000\u0000 \u0002\u0000\u0003?O<;1kA+\u0017.\u0015(\u0015\u0002U\u0002U*T*P+A6\u0001x\u000ep\u007fq\u007f\u0003\u007f\u0007x\u000f";
}
