using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using YPool.Client.Core;
using YPool.Client.Core.Room;
using YPool.Client.Core.Text;
using YPool.Client.Core.Transport;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Room;

/// <summary>
/// The room screen, built from the original's four layers (the applet, the games room, the table room with its
/// table list and ratings, and the pool room), without their protocol code, which is <see cref="RoomClient"/>'s.
/// Each of the original's message handlers is here and runs on the matching <see cref="RoomClient"/> event.
/// </summary>
public class RoomApplet : EventOwner, IStringLookup, IIdFrameHandler, IYesNoHandler, ITimerHandler, IAppletLoginHost
{
    // Rating colours (table room).
    public static readonly RgbColor RatingRed = new(200, 48, 48);
    public static readonly RgbColor RatingOrange = new(248, 162, 96);
    public static readonly RgbColor RatingPurple = new(152, 100, 200);
    public static readonly RgbColor RatingBlue = new(96, 152, 200);
    public static readonly RgbColor RatingGray = new(160, 160, 160);
    public static readonly RgbColor RatingGreen = new(96, 152, 96);
    private static readonly RgbColor[] RatingColors = [RatingRed, RatingOrange, RatingPurple, RatingBlue, RatingGray, RatingGreen];
    private static readonly int[] DefaultRatingMilestones = [2100, 1800, 1500, 1300, 1200];

    public static readonly RgbColor DefaultSayLabelColor = new(0xffffcc);

    /// <summary>The table frame's header colour.</summary>
    public static readonly RgbColor TableHeaderColor = new(0x006699);

    private readonly Dictionary<string, string> _parameters;
    private readonly ClientOptions _clientOptions;

    // ---- applet ----
    public Processor Processor { get; }

    /// <summary>The applet's own container (the room screen).</summary>
    public YahooContainer Container { get; }

    public string InternationalCode { get; private set; } = "us";

    public ClientStrings Strings { get; private set; } = null!;

    public UiMessages Ui { get; private set; } = null!;

    /// <summary>Sounds on.</summary>
    public bool SoundOn { get; set; } = true;

    // ---- games room ----
    public AvatarImageList Avatars { get; private set; } = null!;

    public PixelImage[] IdStatusImages { get; } = new PixelImage[4];

    public Dictionary<string, string> IgnoredNames { get; } = [];

    public RoomTable?[] Tables { get; } = new RoomTable?[256];

    public Dictionary<string, Id> Ids { get; } = [];

    public List<string> Friends { get; private set; } = [];

    /// <summary>Our open table windows.</summary>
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

    /// <summary>Extra options (the small-windows check box) shown by the options dialog.</summary>
    public YahooControl ExtraOptions { get; } = new();

    public YahooButton HelpButton { get; private set; } = null!;

    public AvatarList AvatarList { get; private set; } = null!;

    public YahooButton ExitButton { get; private set; } = null!;

    public YahooButton? OptionsButton { get; private set; }

    public YahooDialog OptionsDialogBox { get; private set; } = null!;

    /// <summary>Unused panel kept for the dialogs that reference it.</summary>
    public YahooControl UnusedPanel { get; } = new();

    private int _reconnectCount;
    private bool _disconnected;

    public YahooLabel ConnectionStatusLabel { get; private set; } = null!;

    /// <summary>The chat area ("Say:" box over the chat list).</summary>
    public YahooControl ChatPanel { get; } = new();

    public YahooTextBox ChatTextBox { get; private set; } = null!;

    public YahooListBox ChatListBox { get; private set; } = null!;

    public YahooListBox IdList { get; private set; } = null!;

    public YahooListBox InviteList { get; private set; } = null!;

    /// <summary>0 connected, 1 connecting, 2 exiting, 3 disconnected.</summary>
    public int ConnectionState { get; private set; } = 3;

    private bool _notSystemTested;

    public string? MyId { get; internal set; }

    public Id? CurrentId { get; private set; }

    private string _cookie = "";
    private string _yahooCookie = "";
    private readonly AppletLogin _login;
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

    // ---- table room ----
    public PixelImage CygaA { get; private set; } = null!;
    public PixelImage VoiceImage { get; private set; } = null!;
    public PixelImage VoiceButtonImage { get; private set; } = null!;
    private IdFrame? _bootFrame;
    protected YahooButton CreateTableButton { get; private set; } = null!;
    protected YahooButton PlayNowButton { get; private set; } = null!;
    protected YahooCheckBox SmallWindowsCheckBox { get; private set; } = null!;
    private readonly YahooControl _rightPanel = new();
    private readonly YahooComponent _emptyComponent = new();
    private YahooComponent? _component;
    protected internal TableList TableList { get; private set; } = null!;

    /// <summary>The left column (buttons and ratings legend).</summary>
    protected YahooControl LeftColumn { get; private set; } = null!;

    public IdFrame InviteFrame { get; private set; } = null!;
    public string Provisional { get; private set; } = "provisional";
    public bool IsLadder { get; private set; }
    public bool RatingMilestones { get; private set; }
    private int[] _milestones = [];
    private int _tableColumnIndex;

    // ---- pool room ----
    public int Update { get; private set; } = 1;
    public bool YahooAdmin { get; private set; }
    public bool Show9BallOption { get; private set; }

    /// <param name="parameters">The applet parameters (see <see cref="GetParameter"/>; names are case-insensitive).</param>
    /// <param name="http">For the account requests.</param>
    /// <param name="clientOptions">Options for the client core (e.g. the shot recorder); defaults if null.</param>
    public RoomApplet(IReadOnlyDictionary<string, string> parameters, HttpClient http, ClientOptions? clientOptions = null)
    {
        _parameters = new Dictionary<string, string>(parameters, StringComparer.OrdinalIgnoreCase);
        _login = new AppletLogin(this, http);
        _clientOptions = clientOptions ?? new ClientOptions();
        Processor = new Processor();
        Frame = new RoomFrame(this);
        Container = Frame.Container!;
        Processor.DefaultContainer = Container;
    }

    /// <summary>The window the room is shown in (the browser page's applet area in the original).</summary>
    public RoomFrame Frame { get; }

    public string? GetParameter(string name) => _parameters.TryGetValue(name, out var value) ? value : null;

    public string LookupString(TextId id) => Strings[id];

    public string UiText(string key, string fallback) => Ui.Get(key, fallback);

    public string UiText(string key, string fallback, string? argument) => Ui.Get(key, fallback, argument);

    public TimerEngine TimerHandler => Processor.Timers;

    /// <summary>Records every shot at our tables (null: off for this client). Shown by the table window's Options.</summary>
    public ShotRecorder? ShotRecorder => _clientOptions.ShotRecorder;

    /// <summary>The shot recorder's window, once opened (see <see cref="Table.ShotRecorderFrame.Open"/>).</summary>
    public YahooFrame? ShotRecorderWindow { get; set; }

    /// <summary>Loads the strings, builds the room and connects (or asks for a login).</summary>
    public void Start(int width = 1024, int height = 768)
    {
        InternationalCode = GetParameter("intl_code") ?? "us";
        Strings = ClientStrings.Load(InternationalCode);
        Ui = new UiMessages(InternationalCode);
        _clientOptions.InternationalCode = InternationalCode;
        _clientOptions.Strings = Strings;
        // The applet's page was already showing when the original's initialisation ran.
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

    // ===================== games room =====================

    /// <summary>Friends (blue) first, then higher rating, then name.</summary>
    public static int CompareIdsByRating(Id id, Id otherId, ListItem item, ListItem item1)
    {
        if (!Equals(item.Color, item1.Color))
        {
            return !Equals(item.Color, RgbColor.Blue) ? 1 : -1;
        }

        if (item.Rating != item1.Rating)
        {
            return item.Rating <= item1.Rating ? 1 : -1;
        }

        return string.CompareOrdinal(id.Name, otherId.Name);
    }

    public override bool Action(ActionEvent e)
    {
        var argument = e.Argument;

        // table room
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

        if (e.Target == TableList && argument is TableListAction action)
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
            ChangeIdProperty("games_common_smallwindows", SmallWindowsCheckBox.IsChecked);
            return true;
        }

        // games room
        if (e.Target == ExitButton)
        {
            CloseRoom();
            ClientPlatform.OpenUrl?.Invoke($"close.html?room={Room}");

            return true;
        }

        if (e.Target == ChatTextBox)
        {
            var input = (argument as string) ?? ChatTextBox.GetText();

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
            if (IdList.Selected is { Data: Id id })
            {
                Information(id.Name);
            }

            return true;
        }

        if (e.Target == DeclineAllInvitesCheckBox)
        {
            DeclineAllInvites(DeclineAllInvitesCheckBox.IsChecked);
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
                InstantMessagesFromFriendsOnly(argument is bool fromFriendsOnly ? fromFriendsOnly : InstantMessagesFromFriendsOnlyCheckBox.IsChecked);
                return true;
            }

            if (e.Target == ShowLinkToYahooMessengerCheckBox)
            {
                ChangeIdProperty("prowler_g", argument is bool showLink ? showLink : ShowLinkToYahooMessengerCheckBox.IsChecked);
                return true;
            }

            if (e.Target == ShowAllStarMemberShipCheckBox)
            {
                ChangeIdProperty("games_common_hidestar", !(argument is bool showAllStar ? showAllStar : ShowAllStarMemberShipCheckBox.IsChecked));
                return true;
            }

            if (e.Target == HelpButton)
            {
                //TODO: Create a help window / open a help page. The original applet opened a new window with the URL from the "help_url" parameter.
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

    /// <summary>A name clicked in the table list.</summary>
    public override bool HandleEvent(UiEvent e)
    {
        if (e.Target == TableList && e is ListSelectEvent { Argument: string name })
        {
            Information(name);
            return true;
        }

        return base.HandleEvent(e);
    }

    private void AddIds(IReadOnlyList<string> names, RgbColor? color)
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

    public void Beep() => PlaySound("beep");

    public void PlaySound(string name)
    {
        if (SoundOn)
        {
            ClientPlatform.PlaySound?.Invoke(name);
        }
    }

    public void Boot(int table, string name) => RoomClient?.Boot(table, name);

    public virtual void ChangeAvatar(int avatar) => RoomClient?.ChangeAvatar(avatar);

    protected void ChangeIdProperty(string key, bool on) => ChangeIdProperty(key, on ? "1" : "0");

    public void ChangeIdProperty(string key, string value)
    {
        IdProperties[key] = value;

        if (IsConnected)
        {
            RoomClient!.SetPreference(key, value);
        }
    }

    public void Chat(string text) => RoomClient?.SendChat(text);

    /// <summary>Shuts the room down: closes the room, then disposes the invite and boot frames.</summary>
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
        _login.Hide();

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

        // The original's browser left the page (Exit Games showed close.html); the desktop host ends the program.
        ClientPlatform.Exit?.Invoke();
    }

    /// <summary>We were booted from a table: tells us who booted us (RoomClient has already left the table).</summary>
    private void CloseTable(int table, string host)
    {
        if (!Closed)
        {
            _ = new OkFrame($"{LookupString(TextId.BootedFromTable)}{table}{LookupString(TextId.BootedBy)}{host}.", Processor, this);
        }
    }

    public void ConnectToServer()
    {
        if (ConnectionState != 3)
        {
            return;
        }

        ConnectionStatusLabel.SetCaption(LookupString(TextId.AttemptingToConnect));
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
            color = RgbColor.Blue;
        }
        else if (id.AdminFlags != 0)
        {
            color = RgbColor.Orange.Darker();
        }

        ChatListBox.Append(id, message, color);
    }

    private void DoDeclineInvite(Id id, string reason)
    {
        // RoomClient has already checked and cleared the "we invited them" flag.
        id.HasSentInvitation = false;
        _ = new OkFrame($"{id.Caption}{LookupString(TextId.HasDeclinedYourInvitation)}{reason}", Processor, this);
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
            IdList.SetColor(RgbColor.Blue, id.IdListItem);
        }

        Ids[name] = id;

        if (id.Name == MyId)
        {
            CurrentId = id;
        }

        if (PrivateChatTable.TryGetValue(name, out var frame))
        {
            frame.AppendMessage($"***{id.Caption} has joined on the room", RgbColor.Blue);
        }

        // table room
        id.InviteListItem = InviteList.Add(caption, id);

        if (Friends.Contains(name))
        {
            InviteList.SetColor(RgbColor.Blue, id.InviteListItem);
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
            frame.AppendMessage($"***{id.Caption} has left of the room", RgbColor.Blue);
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

        // table room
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
            frame.PingLabel.SetCaption(LookupString(TextId.PingDispatched));
            frame.PingDispatchTime = ClientTime.NowMilliseconds;
        }
    }

    internal void DoPrivateChat(string name, string message)
    {
        if (Closed || IgnoredNames.ContainsKey(name) || (InstantMessagesFromFriendsOnlyCheckBox.IsChecked && !Friends.Contains(name)))
        {
            return;
        }

        if (!PrivateChatTable.TryGetValue(name, out var frame))
        {
            frame = new PrivateChatFrame(this, name, InstantMessagesFromFriendsOnlyCheckBox.IsChecked);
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
        frame.PingLabel.SetCaption($"{id.Caption}{LookupString(TextId.NetDelay)}{Formater.FormatFloat(otherDelay, 1000)}"
            + $"{LookupString(TextId.NetDelaySecondsAndMyDelay)}{Formater.FormatFloat(myDelay, 1000)}{LookupString(TextId.NetDelaySeconds)}");
    }

    private void DoShowOptions() => OptionsDialogBox.Show();

    private void DoSystemMessage(string line)
    {
        if (Closed)
        {
            return;
        }

        ChatListBox.Append($"*** {line}", RgbColor.Blue);

        if (_notSystemTested)
        {
            SetListsPaintEnabled(true);
            _notSystemTested = false;
            ConnectionStatusLabel.SetCaption($"{LookupString(TextId.ConnectedAs)}{Ids[MyId!].Caption}");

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
        if (IsConnected)
        {
            ConnectionState = 2;
            _ = Game!.ExitAsync();
        }
    }

    public Id? GetId(string name) => Ids.GetValueOrDefault(name);

    public string? GetIdProperty(string key) => IdProperties.GetValueOrDefault(key);

    public RgbColor GetYahooColor(string path, int defaultColor)
    {
        if (GetParameter(path) is { } colorText && int.TryParse(colorText, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
        {
            return new RgbColor(rgb);
        }

        return new RgbColor(defaultColor);
    }

    /// <summary>The room is ready to build.</summary>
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

    public void HandleDisconnect(bool success)
    {
        if (Closed)
        {
            return;
        }

        Game = null;

        if (ConnectionState == 1)
        {
            ConnectionStatusLabel.SetCaption(LookupString(TextId.ErrorLoggingIn));
            ConnectionState = 3;

            if (!success)
            {
                _ = new OkDialog(Container, LookupString(TextId.UnableToConnect), this);
            }
        }
        else
        {
            foreach (var table in VisibleTables)
            {
                (table as IRoomTableWindow)?.CloseWindow();
            }

            VisibleTables.Clear();
            ConnectionStatusLabel.SetCaption(LookupString(TextId.Disconnected));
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

        // table room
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

    /// <summary>The room's 15 ms timer: nothing to do (table timers are RoomClient's, and there are no ads).</summary>
    public void HandleTimer(long elapsedMs)
    {
    }

    public bool IdPropertyContains(long flag) => (IdFlags & flag) != 0;

    public virtual void Ignore(string name) => RoomClient?.Ignore(name);

    public void IgnoreName(string name)
    {
        if (name == MyId)
        {
            _ = new OkFrame(LookupString(TextId.CannotIgnoreYourself), Processor, this);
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
    /// Reads the parameters and builds the room: the pool room, then the table room, then the games room, interleaved
    /// as in the original (the games room's part runs in the middle of the table room's).
    /// </summary>
    protected virtual void InitializeProperties()
    {
        // ---- pool room ----
        if (int.TryParse(GetParameter("update"), out var update))
        {
            Update = update;
        }

        YahooAdmin = GetParameter("isyahooadmin") is not null;
        Show9BallOption = GetParameter("show_9ball_option") is not null;
        TableSettings = new PoolTableOptions();

        // ---- table room (first part) ----
        AddComponent(null);
        ConnectionStatusLabel = new YahooLabel();
        RatingMilestones = true;
        IsLadder = GetParameter("isladder") is not null;

        // ---- games room ----
        Avatars = new AvatarImageList();

        for (var status = 0; status < IdStatusImages.Length; status++)
        {
            IdStatusImages[status] = ImageAssets.Load($"Room/status-{status}");
        }

        InstantMessagesFromFriendsOnlyCheckBox = new YahooCheckBox(LookupString(TextId.InstantMessagesFromFriendsOnlyShort));
        DeclineAllInvitesCheckBox = new YahooCheckBox(LookupString(TextId.DeclineAllInvitationsShort));
        ShowLinkToYahooMessengerCheckBox = new YahooCheckBox(LookupString(TextId.ShowLinkInMessengerStatus));
        ShowAllStarMemberShipCheckBox = new YahooCheckBox(LookupString(TextId.ShowAllStarMembership), null, true);
        HelpButton = new YahooButton(LookupString(TextId.LearnMore));
        AvatarList = new AvatarList(Avatars.Image[0].Height * 4);
        ProfanityNoneCheckBox = new YahooCheckBox(LookupString(TextId.ProfanityNone), null, true);
        ProfanityWeakCheckBox = new YahooCheckBox(LookupString(TextId.ProfanityWeak), ProfanityNoneCheckBox, false);
        ProfanityStrongCheckBox = new YahooCheckBox(LookupString(TextId.ProfanityStrong), ProfanityWeakCheckBox, false);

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
        Container.SetColors(RgbColor.Black, color, color1, color4, color2, color3);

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

        // "tls": the game server has a certificate (the browser's WebSocket follows its page's https instead).
        if (GetParameter("tls") is "1" or "true" or "yes" && _clientOptions.Transports is TcpTransportFactory { UseTls: false })
        {
            _clientOptions.Transports = new TcpTransportFactory { UseTls = true };
        }

        _login.AccountMode = GetParameter("account_mode");

        ExitButton = new YahooButton(LookupString(TextId.ExitGames));
        ChatListBox = new YahooListBox(ChatRowCount(), 100, 1, -1, null, false, false, true, Avatars.Image);
        ChatListBox.SetWrapLines(true);
        IdList = CreateIdList(true, 2);
        var sayLabel = new YahooLabel(LookupString(TextId.Say));
        sayLabel.SetBackColor(DefaultSayLabelColor);
        ChatTextBox = new YahooTextBox(TimerHandler);

        ChatPanel.Add(sayLabel, 1, 1, 0, 0);
        ChatPanel.Add(ChatTextBox, 1, 1, 1, 0, false);
        ChatPanel.Add(ChatListBox, 2, 1, 0, 1, true);

        OptionsDialogBox = new OptionsDialog(Container, this);
        Room = GetParameter("room") ?? "undefined";
        Label = GetParameter("label") is { Length: > 0 } label && label != "undefined" ? label : FallbackRoomLabel(Room);
        UpdateOuterWindowTitle();

        Processor.Timers.Add(this, 15);

        // ---- table room (rest) ----
        Provisional = LookupString(TextId.Provisional);
        SmallWindowsCheckBox = new YahooCheckBox(LookupString(TextId.SmallWindows));

        var twoSeats = TableSettings.SitCount == 2;
        _tableColumnIndex = !RatingMilestones && !IsLadder ? 1 : 2;

        LeftColumn = new YahooControl();
        _rightPanel.Add(LeftColumn, 10, 3, 0, 1, 4, 0, 1, 4, 4, 0, 0);

        CygaA = ImageAssets.Load("Room/robot");
        VoiceImage = ImageAssets.Load("Room/voice");
        VoiceButtonImage = ImageAssets.Load("Room/voice-button");

        CreateTableButton = new YahooButton(LookupString(TextId.CreateTable));
        PlayNowButton = new YahooButton(LookupString(TextId.PlayNow));
        InviteList = CreateIdList(true, 10);
        InviteFrame = new IdFrame(this, Processor, this, InviteList, LookupString(TextId.InviteTitle), true);

        _rightPanel.Add(IdList, 10, 3, 0, 1, twoSeats ? 4 : 3, 3, twoSeats ? 1 : 2, 4, 0, 4, 4);

        var statusBorder = new YahooControl();
        statusBorder.SetBackColor(RgbColor.Black);
        _rightPanel.Add(statusBorder, 10, 2, 0, 2, 1, 1, 2, 4, 4, 0, 4);
        var statusInner = new YahooControl();
        statusInner.Add(ConnectionStatusLabel, 1, 1, 0, 0, true, 1, 1, 1, 1);
        statusBorder.Add(statusInner, 1, 1, 0, 0, true, 1, 1, 1, 1);
        ConnectionStatusLabel.SetBackColor(GetYahooColor("yahoo.games.ante_tip_bg", 0xff9966));
        ConnectionStatusLabel.SetForeColor(GetYahooColor("yahoo.games.tablelist_fg", 255));

        TableList = CreateTableList();
        _rightPanel.Add(TableList, 17, 1, 3, TableSettings.SitCount != 2 ? 3 : 2, 1, 1, 1, 4, 4, 0, 4);

        if (RatingMilestones)
        {
            var legend = new YahooControl();
            var panel = new YahooPannel(LookupString(TextId.Ratings), legend, TableHeaderColor, RgbColor.White);
            legend.SetBackColor(RgbColor.White);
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
        OptionsButton = new YahooButton(LookupString(TextId.OptionsButton));
        LeftColumn.Add(OptionsButton, 15, 2, 0, 1, 1, 0, 9, 4, 0, 0, 0);
        _rightPanel.Add(ChatPanel, 10, 1, 2, 2, 1, 1, 4, 4, 4, 4, 4);

        // ---- games room (end of its initialisation) ----
        if (HasAppletCredentials)
        {
            ConnectToServer();
        }
        else
        {
            _login.PromptAtStart();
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

    public bool IsConnected => ConnectionState == 0;

    public bool IsIgnored(string name) => IgnoredNames.ContainsKey(name);

    public bool IsKids() => GetParameter("category") == "kids";

    public bool IsSmallWindows() => GetIdProperty("games_common_smallwindows") == "1";

    public virtual void JoinTable(int table) => RoomClient?.JoinTable(table);

    /// <summary>The sound preference.</summary>
    public void SetSoundPreference(bool on) => ChangeIdProperty("games_common_sound", on ? "1" : "0");

    public void LeaveTable(int table) => RoomClient?.LeaveTable(table);

    public void LogMessage(string message, RgbColor color) => ChatListBox.Append(message, color);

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
            AvatarList.CurrentAvatar = MyAvatar;
        }
    }

    public void OpenProfile(string name)
    {
        var consolidater = GetParameter("profile_consolidater");
        ClientPlatform.OpenUrl?.Invoke($"{ProfilePrefix}/profile2?name={name}&intl={InternationalCode}"
            + $"{(consolidater is not null ? $"&consolidater={consolidater}" : "")}");
    }

    /// <summary>Rows in the chat list.</summary>
    public int ChatRowCount() => IsSmallWindows() ? 6 : 9;

    public virtual void Ping(string name) => RoomClient?.Ping(name);

    public void PlawNow()
    {
        if (IsConnected)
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
        frame.PingLabel.SetCaption(LookupString(TextId.ContactingServer));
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
        ConnectionStatusLabel.SetCaption($"{LookupString(TextId.ConnectedAs)}{name}{LookupString(TextId.DownloadingRoomState)}");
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
        AddIds(friends, RgbColor.Blue);
    }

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

    /// <summary>Pause or resume painting the lists (while the room fills in at login).</summary>
    private void SetListsPaintEnabled(bool on)
    {
        IdList.SetPaintEnabled(on);
        InviteList?.SetPaintEnabled(on);
        TableList?.SetPaintEnabled(on);
    }

    // ===================== login (games room; AppletLogin) =====================

    protected bool HasAppletCredentials => _cookie.Length > 0 && _yahooCookie.Length > 0;

    protected string ExtractIdFromCookie() => _cookie.StartsWith("id=", StringComparison.Ordinal) ? _cookie[3..] : _cookie;

    /// <summary>
    /// Creates the login dialog (intl code, room); tests substitute a fake. By default it is a toolkit dialog over
    /// the room (<see cref="LoginDialog"/>).
    /// </summary>
    public Func<string, string?, ILoginView>? LoginViewFactory
    {
        get => _login.ViewFactory;
        set => _login.ViewFactory = value;
    }

    protected void PromptForAppletLogin(string? message) => _login.Prompt(message);

    public void SubmitAppletLogin(string username, string password) => _login.SignIn(username, password);

    public void SubmitAppletRegister(string username, string password, string confirm) => _login.Register(username, password, confirm);

    public void SubmitAppletPasswordChange(string username, string current, string newPassword, string confirm) =>
        _login.ChangePassword(username, current, newPassword, confirm);

    /// <summary>The server refused the credentials: marks the room disconnected, forgets the cookies and lets the login prompt again.</summary>
    private void OnAuthenticationFailed(string message)
    {
        _disconnected = true;
        ConnectionState = 3;
        _cookie = "";
        _yahooCookie = "";
        _login.OnAuthenticationFailed(message);
    }

    string IAppletLoginHost.CookieName => ExtractIdFromCookie();

    ILoginView IAppletLoginHost.CreateLoginDialog() => new LoginDialog(Container, TimerHandler, InternationalCode, GetParameter("room"));

    void IAppletLoginHost.UseCredentials(GameCredentials credentials)
    {
        _cookie = credentials.Cookie;
        _yahooCookie = credentials.SessionToken;
    }

    // ===================== table room =====================

    private RgbColor GetRatingColor(int rating)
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
            _ = new OkFrame($"{id.Caption}{LookupString(TextId.HasInvitedYouToSit)}", Processor, this);
            window.NotifyInvited();
        }
        else
        {
            _ = new InvitedFrame(table, id, this);
        }
    }

    /// <summary>Shows the room (or, without popup tables, a table) in the applet.</summary>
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
        result.SetCell(0, LookupString(TextId.NameColumn));

        if (RatingMilestones || IsLadder)
        {
            result.SetColumnProportion(1, 0.5);
            result.SetCell(1, IsLadder ? LookupString(TextId.RungColumn) : LookupString(TextId.RatingColumn));
        }

        if (hasTables)
        {
            result.SetColumnProportion(columnCount - 1, 0.34999999999999998);
            result.SetCell(columnCount - 1, LookupString(TextId.TableNumberColumn));
        }

        result.SetBackColor(RgbColor.White);
        result.SetForeColor(RgbColor.Black);
        result.Header.SetForeColor(RgbColor.Black);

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

    protected TableList CreateTableList() => new(this, LookupString(TextId.Watch), LookupString(TextId.WhoIsWatching));

    public virtual void DeclineInvite(string name, string reason) => RoomClient?.DeclineInvitation(name, reason);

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

    /// <summary>Invite (table &lt; 256) or boot (table + 256) the player with that caption.</summary>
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

        _bootFrame = new IdFrame(this, Processor, this, list, LookupString(TextId.BootTitle), false);

        foreach (var id in table.Ids)
        {
            list.Add(id.Caption, id);
        }

        _bootFrame.Open(table.Number + 256);
    }

    public void Sit(int table, int seat) => RoomClient?.Sit(table, seat);

    // ===================== tables =====================

    /// <summary>Creates the table window for a table we joined.</summary>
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
}
