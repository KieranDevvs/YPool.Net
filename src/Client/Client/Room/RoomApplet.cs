using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using YPool.Client.Core;
using YPool.Client.Core.Protocol;
using YPool.Client.Core.Room;
using YPool.Client.Core.Text;
using YPool.Client.Core.Transport;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Messages;

namespace YPool.Client.Room;

/// <summary>
/// The room screen, built from the original's four layers (the applet, the games room, the table room with its
/// table list and ratings, and the pool room), without their protocol code, which is <see cref="RoomClient"/>'s.
/// Each of the original's message handlers is here and runs on the matching <see cref="RoomClient"/> event.
/// </summary>
public class RoomApplet : EventOwner, IStringLookup, IIdFrameHandler, IYesNoHandler, ITimerHandler, IAppletLoginHost
{
    /// <summary>The letters a name may have.</summary>
    private const int LongestName = 32;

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
    protected internal List<IRoomTableWindow> VisibleTables { get; } = [];

    /// <summary>The open windows with an invitation to answer, one for a table.</summary>
    public Dictionary<int, InvitedFrame> Invitations { get; } = [];

    /// <summary>The tables whose invitation is answered, while their news still has it: the answer is on its way to the server.</summary>
    internal HashSet<RoomTable> AnsweredInvitations { get; } = [];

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

    /// <summary>How long connecting may take before it counts as having failed.</summary>
    private static readonly TimeSpan ConnectPatience = TimeSpan.FromSeconds(20);

    private WayBack _wayBack = null!;

    /// <summary>What a try by itself carries on from (<see cref="GameCredentials.CarriesOn"/>).</summary>
    private long _loginNumber = ClientMessage.Login.ByItself;

    /// <summary>By this the server knows a connection of ours that has died from one of another screen (<see cref="GameCredentials.Screen"/>).</summary>
    private readonly long _screen = Random.Shared.NextInt64(1, long.MaxValue);

    /// <summary>Counts the attempts to connect: one that has been overtaken comes to nothing.</summary>
    private int _attempt;

    /// <summary>This client is too old for the server: the way back is to load it again.</summary>
    private bool _isOutdated;

    /// <summary>The message that we can't reach the server, until we do.</summary>
    private OkDialog? _unableToConnect;

    public YahooLabel ConnectionStatusLabel { get; private set; } = null!;

    /// <summary>Takes us back into the room; null while we are in it (or on our way for the first time).</summary>
    public YahooButton? ReconnectButton => _wayBack.IsOpen ? _wayBack.Button : null;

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
    public bool Closed { get; private set; }

    public GameClient? Game { get; private set; }

    public RoomClient? RoomClient => Game?.Room;

    // ---- table room ----
    public PixelImage CygaA { get; private set; } = null!;
    public PixelImage VoiceImage { get; private set; } = null!;
    public PixelImage VoiceButtonImage { get; private set; } = null!;
    private IdFrame? _bootFrame;

    /// <summary>The table each of these windows was opened for, while it is open.</summary>
    private RoomTable? _bootTable;
    private RoomTable? _inviteTable;

    /// <summary>What the page was told last (<see cref="ClientPlatform.AskBeforeLeaving"/>).</summary>
    private bool _asksBeforeLeaving;

    /// <summary>The address named someone to follow, and we have.</summary>
    private bool _hasFollowed;
    protected internal YahooButton CreateTableButton { get; private set; } = null!;
    protected internal YahooButton PlayNowButton { get; private set; } = null!;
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

    public string UiText(string key, string fallback, params ReadOnlySpan<string> arguments) => Ui.Get(key, fallback, arguments);

    /// <summary>"Bob wins the game."</summary>
    public string WinsTheGame(string name) => UiText("wins_the_game", "{0} wins the game.", name);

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
        Game?.Poll(nowMilliseconds);

        if (_wayBack?.IsDue(nowMilliseconds) == true)
        {
            Connect(_loginNumber);
        }

        Processor.Tick(nowMilliseconds);
        FollowLeaving();
    }

    /// <summary>Tells the page when it has to ask before it goes, and when it needn't any more.</summary>
    private void FollowLeaving()
    {
        var asks = IsConnected && !Closed && VisibleTables.Exists(window => window.AsksBeforeLeavingRoom);

        if (asks != _asksBeforeLeaving)
        {
            _asksBeforeLeaving = asks;
            ClientPlatform.AskBeforeLeaving?.Invoke(asks);
        }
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
            if (action.Seat == -1)
            {
                JoinTable(action.Table.Number);
            }
            else
            {
                RoomClient?.JoinAndSit(action.Table.Number, action.Seat);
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
            ExitGames();
            return true;
        }

        if (e.Target == _wayBack.Button)
        {
            ComeBack();
            return true;
        }

        if (e.Target == ChatTextBox)
        {
            var input = (argument as string) ?? ChatTextBox.GetText();

            if (input.StartsWith("/open", StringComparison.Ordinal))
            {
                ChatTextBox.SetText("");
                var space = input.IndexOf(' ', StringComparison.Ordinal);
                Reconnect(space != -1 ? input[(space + 1)..] : null);
            }
            else if (input is "/reconnect" or "/r")
            {
                ChatTextBox.SetText("");
                Reconnect(null);
            }
            else if (input.StartsWith("/join", StringComparison.Ordinal))
            {
                var tableSpaceIndex = input.IndexOf(' ', StringComparison.Ordinal);

                if (tableSpaceIndex != -1 && int.TryParse(input[(tableSpaceIndex + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var table))
                {
                    JoinTable(table);
                }
            }
            else if (input.Length > 0 && IsConnected)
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
                ClientPlatform.OpenUrl?.Invoke(GetParameter("help_url")!);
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
            RoomClient?.SetPreference(key, value);
        }
    }

    public void Chat(string text) => RoomClient?.SendChat(text);

    /// <summary>Shuts the room down: closes the room, then disposes the invite and boot frames.</summary>
    public void Close()
    {
        CloseRoom();
        InviteFrame.SetVisible(false);
        InviteFrame.Dispose();

        CloseBootFrame();
    }

    public void CloseInformationFrame(string name)
    {
        if (InformationTable.Remove(name, out var frame))
        {
            frame.SetVisible(false);
            frame.Dispose();
        }
    }

    /// <summary>The Exit Games button, and the window's own close button: goes, unless we are asked about a rated game first.</summary>
    public void ExitGames()
    {
        if (!MayLeaveRoom(ExitGames))
        {
            return;
        }

        CloseRoom();
    }

    /// <summary>
    /// Whether we may leave the room at once. If that would leave a rated game of ours, that table asks us first, and
    /// <paramref name="leave"/> is done only if we forfeit it.
    /// </summary>
    public bool MayLeaveRoom(Action leave)
    {
        foreach (var window in VisibleTables)
        {
            if (!window.MayLeaveRoom(leave))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Leaves the room and connects again, with another cookie if one is given.</summary>
    private void Reconnect(string? cookie)
    {
        if (!MayLeaveRoom(() => Reconnect(cookie)))
        {
            return;
        }

        if (cookie is not null)
        {
            _cookie = cookie;
            _yahooCookie = "";
        }

        if (Game is { } game)
        {
            // Closing the tables saves what was changed in them, so while there is a line to send it over.
            ClearRoom();
            Game = null;
            _ = game.ExitAsync();
        }

        ConnectionState = 3;
        ConnectToServer();
    }

    public void CloseRoom()
    {
        _login.Hide();

        if (Closed)
        {
            return;
        }

        // Closing the tables saves what was changed in them, so while there is a line to send it over.
        ClearRoom();
        Exit();
        _attempt++;
        Game = null;
        ConnectionStatusLabel.SetCaption(LookupString(TextId.Disconnected));
        ConnectionState = 3;
        Closed = true;
        FollowLeaving();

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

        // The desktop's program ends, and a browser's page shows a way back.
        ClientPlatform.Exit?.Invoke();
    }

    /// <summary>We were booted from a table: tells us who booted us (RoomClient has already left the table).</summary>
    private void CloseTable(int table, string host)
    {
        if (!Closed)
        {
            _ = new OkFrame(UiText("booted_from_table", "You have been booted from table {0} by {1}.", $"{table}", host), Processor, this);
        }
    }

    /// <summary>Goes into the room, as the player asks. If they are in it on another screen, that one has to go.</summary>
    public void ConnectToServer()
    {
        if (ConnectionState != 3)
        {
            return;
        }

        _loginNumber = ClientMessage.Login.ByItself;
        _wayBack.StartOver();
        Connect(carriesOn: 0);
    }

    /// <summary>The player wants to go back into the room.</summary>
    private void ComeBack()
    {
        if (_isOutdated && ClientPlatform.Reload is { } reload)
        {
            reload();
            return;
        }

        if (!HasAppletCredentials)
        {
            _login.Prompt(null);
            return;
        }

        // Whatever is still trying is overtaken.
        ConnectionState = 3;
        LetGo();
        ConnectToServer();
    }

    private void Connect(long carriesOn)
    {
        ConnectionStatusLabel.SetCaption(LookupString(TextId.AttemptingToConnect));
        ConnectionState = 1;
        _ = ConnectAsync(new GameCredentials(_cookie, _yahooCookie) { CarriesOn = carriesOn, Screen = _screen }, ++_attempt);
    }

    private async Task ConnectAsync(GameCredentials credentials, int attempt)
    {
        GameClient? game = null;
        var failure = RoomExit.Lost;

        try
        {
            using var patience = new CancellationTokenSource(ConnectPatience);
            game = await GameClient.ConnectAsync(_clientOptions.Transports, _host, _port, _yport, credentials, _clientOptions, patience.Token);
        }
        catch (OtherVersionException)
        {
            failure = RoomExit.OtherVersion;
        }
        catch (Exception exception) when (exception is IOException or SocketException or WebSocketException or OperationCanceledException)
        {
            // Out of reach.
        }
        catch (Exception exception)
        {
            Processor.HandleError(exception);
        }

        if (attempt != _attempt)
        {
            if (game is not null)
            {
                await game.DisposeAsync();
            }
        }
        else if (game is null)
        {
            OnShownOut(failure, "");
        }
        else
        {
            Game = game;
            Subscribe(game);
        }
    }

    /// <summary>Drops the connection, however far it has got, and everything it has told us.</summary>
    private void LetGo()
    {
        if (Game is { } game)
        {
            Game = null;
            _ = game.DisposeAsync();
        }

        ClearRoom();
    }

    /// <summary>We are out of the room, or couldn't get in: says why, and opens the way back.</summary>
    private void OnShownOut(RoomExit why, string text)
    {
        if (Closed)
        {
            return;
        }

        // The first try of the player's own: they are waiting for it.
        var isFirstTry = ConnectionState == 1 && !_wayBack.IsOpen;

        ConnectionState = 3;
        LetGo();
        ConnectionStatusLabel.SetCaption(LookupString(isFirstTry ? TextId.ErrorLoggingIn : TextId.Disconnected));
        _isOutdated = why == RoomExit.OtherVersion;
        _wayBack.Button.SetCaption(_isOutdated && ClientPlatform.Reload is not null
            ? UiText("load_page_again", "Load the page again") : UiText("reconnect", "Reconnect"));
        _wayBack.Open(byItself: why is RoomExit.Lost or RoomExit.TryAgain or RoomExit.CutOff or RoomExit.Closing);

        switch (why)
        {
            case RoomExit.SignInAgain:
                _cookie = "";
                _yahooCookie = "";
                _login.OnAuthenticationFailed(text);
                break;
            case RoomExit.OtherScreen or RoomExit.Banned:
                DoAlert(text);
                break;
            case RoomExit.OtherVersion:
                DoAlert(ClientPlatform.Reload is not null
                    ? UiText("game_was_updated", "The game has been updated. Load the page again to go on.")
                    : UiText("program_is_old", "The server needs another version of this program."));
                break;
            case RoomExit.NoSuchRoom:
                DoAlert(UiText("no_such_room", "The server has no room called {0}.", Room));
                break;
            default:
                if (isFirstTry)
                {
                    _unableToConnect = new OkDialog(Container, LookupString(TextId.UnableToConnect), this);
                }

                break;
        }
    }

    private void Subscribe(GameClient game)
    {
        var roomClient = game.Room;

        // A connection we have left has no more to say.
        roomClient.ShownOut += (why, text) => { if (Game == game) { OnShownOut(why, text); } };

        roomClient.LoggedIn += SetMyId;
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
        roomClient.TableAdded += DoNewTable;
        roomClient.TableChanged += DoTableChanged;
        roomClient.AvatarChanged += player => { if (GetId(player.Name) is { } id) { DoChangeAvatar(player.Avatar, id); } };
        roomClient.Booted += CloseTable;
        roomClient.SeatChanged += (table, seat, name) => DoIdSit(table.Number, seat, name);
        roomClient.PlayerLeft += player => { if (GetId(player.Name) is { } id) { DoIdExit(id); } };
        roomClient.InvitationDeclined += DoDeclineInvite;
        roomClient.Refused += DoRefused;
        roomClient.GameEnded += DoGameEnded;
        roomClient.PublicFlagsChanged += (player, _) => { if (GetId(player.Name) is { } id) { DoChangePublicFlags(id, player.PublicFlags); } };
        roomClient.Information += (player, profile, idle) => { if (GetId(player.Name) is { } id) { DoInformation(id, profile, idle); } };
        roomClient.FriendsChanged += (friends, _) => UpdateFriends(friends);
        roomClient.PrivateMessage += DoPrivateChat;
        roomClient.IgnoredAdded += DoIgnore;
        roomClient.InstantMessagesFromFriendsOnlyChanged += DoInstantMessagesFromFriendsOnly;
        roomClient.PreferenceChanged += (key, value) =>
        {
            IdProperties[key] = value;
            UpdateIdProperty(key, value);
        };
        roomClient.RatingChanged += player => { if (GetId(player.Name) is { } id) { DoChangeRating(id, player.Rating); } };
        roomClient.JoinedTable += OnJoinedTable;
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
            table.OnPublicFlagsChanged(id, id.PublicFlags, flags);
        }

        NotifyChangeFlags(id.PublicFlags, flags, IdList, id.IdListItem!);
        id.SetPublicFlags(flags);
    }

    /// <summary>There is news of a table: its place in the list, and the windows that are about it.</summary>
    private void DoTableChanged(TableInfo info)
    {
        if (Closed || Tables[info.Number] is not { } table || table.Info != info)
        {
            return;
        }

        TableList.Follow(table);
        FollowInvitation(table);
        FollowTableWindows();
    }

    /// <summary>The window with the invitation is open while the table still has an invitation for us.</summary>
    private void FollowInvitation(RoomTable table)
    {
        var from = RoomClient!.InvitersTo(table.Info);

        if (from.Count == 0)
        {
            AnsweredInvitations.Remove(table);

            if (Invitations.TryGetValue(table.Number, out var frame) && frame.Table == table)
            {
                frame.Withdraw();
            }
        }
        else if (!Invitations.ContainsKey(table.Number) && !AnsweredInvitations.Contains(table) && from.FirstOrDefault(name => !IsIgnored(name)) is { } inviter)
        {
            ActionInvite(table.Number, GetId(inviter) ?? new Id(inviter, inviter));
        }
    }

    internal void OnInvitationClosed(InvitedFrame frame)
    {
        if (Invitations.GetValueOrDefault(frame.Table.Number) == frame)
        {
            Invitations.Remove(frame.Table.Number);
        }
    }

    /// <summary>What the room's buttons and the windows about a table offer, and to whom, goes by the tables as they are now.</summary>
    private void FollowTableWindows()
    {
        if (RoomClient is not { } room)
        {
            return;
        }

        var isFull = room.IsFull;
        SetEnabled(CreateTableButton, !isFull);
        SetEnabled(PlayNowButton, !isFull || Tables.Any(table => table is not null && MayPlayAnywhere(table)));

        if (_inviteTable is not null && !MayAsk(_inviteTable, TableCommandKind.Invite))
        {
            _inviteTable = null;
            InviteFrame.SetVisible(false);
        }

        if (_bootTable is not null)
        {
            if (MayAsk(_bootTable, TableCommandKind.Boot))
            {
                FillBootList(_bootTable);
            }
            else
            {
                CloseBootFrame();
            }
        }

        foreach (var frame in InformationTable.Values)
        {
            FollowInformation(frame);
        }
    }

    private bool MayPlayAnywhere(RoomTable table)
    {
        for (var seat = 0; seat < table.SeatCount; seat++)
        {
            if (table.Sit[seat] is null && MayPlay(table, seat))
            {
                return true;
            }
        }

        return false;
    }

    private bool MayAsk(RoomTable table, TableCommandKind kind) => Tables[table.Number] == table && table.Info.Client?.MayAsk(kind) == true;

    private static void SetEnabled(YahooButton button, bool isEnabled)
    {
        if (button.IsEnabled != isEnabled)
        {
            button.SetEnabled(isEnabled);
        }
    }

    /// <summary>The player may be watched while they are at a table we may come to.</summary>
    private void FollowInformation(InformationFrame frame)
    {
        if (frame.WatchButton is { } button)
        {
            SetEnabled(button, GetId(frame.IdName) is { } id && id.Tables.Exists(table => MayWatch((RoomTable)table)));
        }
    }

    /// <summary>Whether the list offers to watch at the table.</summary>
    public virtual bool MayWatch(RoomTable table) => RoomClient?.MayCome(table.Info) == true;

    /// <summary>Whether the list offers the seat.</summary>
    public virtual bool MayPlay(RoomTable table, int seat) => RoomClient?.MayComeAndSit(table.Info, seat) == true;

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

    private void DoDeclineInvite(TableInfo table, string name, string reason)
    {
        if (!Closed)
        {
            Tell(table.Number, UiText("declined_invitation", "{0} has declined your invitation.\nReason: {1}", CaptionOf(name), reason));
        }
    }

    /// <summary>A refusal that the table's own window can't show, as we aren't there.</summary>
    private void DoRefused(int number, TableCommandKind kind, Refusal why, string name)
    {
        // An invitation that couldn't be accepted is still open.
        if (kind == TableCommandKind.Accept && Tables[number] is { } table)
        {
            AnsweredInvitations.Remove(table);
        }

        if (!Closed && Tables[number]?.Window is null && RefusalTexts.Of(this, number, why, name) is { } text)
        {
            _ = new OkFrame(text, Processor, this);
        }
    }

    /// <summary>A game of ours ended while its table wasn't in front of us.</summary>
    private void DoGameEnded(GameNews news)
    {
        if (!Closed && Tables[news.Table]?.Window is null)
        {
            Tell(news.Table, news.Winner < 0 ? LookupString(TextId.GameCanceled) : WinsTheGame(CaptionOf(news.Winner == 0 ? news.Player0 : news.Player1)));
        }
    }

    private void Tell(int table, string text) => _ = new OkFrame($"{LookupString(TextId.TableColumn)} {table}: {text}", Processor, this);

    private string CaptionOf(string name) => GetId(name)?.Caption ?? name;

    private void DoDoneTable(int number)
    {
        if (Closed)
        {
            return;
        }

        if (Tables[number] is { } table)
        {
            TableList.NotifyClose(table);
            Invitations.GetValueOrDefault(number)?.Withdraw();
        }

        Tables[number] = null;
        FollowTableWindows();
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
        if (id.Name == MyId)
        {
            return;
        }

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

        InformationTable.GetValueOrDefault(id.Name)?.StopWaiting();
        IdList.Remove(id.IdListItem!);
        Ids.Remove(id.Name);

        if (id.InviteListItem is not null)
        {
            InviteList.Remove(id.InviteListItem);
        }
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

        TableList.Follow(table);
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
            FollowInformation(frame);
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

        if (id.Name == MyId && table.Window is { } window)
        {
            VisibleTables.Add(window);

            foreach (var at in table.Ids)
            {
                window.AddId(at);
            }
        }
        else
        {
            table.Window?.AddId(id);
        }

        // table room
        TableList.Refresh(table);
        ShowTableOf(id);
    }

    /// <summary>The lists of players show a table that the player is at: the one they came to last.</summary>
    private void ShowTableOf(Id id)
    {
        var text = id.Tables.Count > 0 ? ((RoomTable)id.Tables[^1]).Number.ToString(CultureInfo.InvariantCulture) : "";
        IdList.SetCell(text, id.IdListItem!, _tableColumnIndex);

        if (id.InviteListItem is not null)
        {
            InviteList.SetCell(text, id.InviteListItem, _tableColumnIndex);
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
        table.Window?.RemoveId(id);

        if (id.Name == MyId && table.Window is { } window)
        {
            window.CloseWindow();
            VisibleTables.Remove(window);
            table.Window = null;
        }

        TableList.Refresh(table);
        ShowTableOf(id);
    }

    internal void DoNewTable(TableInfo info)
    {
        if (Closed)
        {
            return;
        }

        var table = new RoomTable(this, info);
        Tables[info.Number] = table;
        TableList.Add(table);
        FollowTableWindows();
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
        frame.StopWaiting();
        frame.PingLabel.SetCaption(UiText("net_delays", "{0}'s net delay: {1} seconds.\nMy net delay: {2} seconds.",
            id.Caption, Formater.FormatFloat(otherDelay, 1000), Formater.FormatFloat(myDelay, 1000)));
    }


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
            ConnectionStatusLabel.SetCaption(UiText("connected_as", "Connected to games server as {0}", Ids[MyId!].Caption));

            if (!_hasFollowed && GetParameter("follow") is { } follow)
            {
                _hasFollowed = true;
                Watch(follow);
            }
        }
    }

    public void Exit()
    {
        // Also while signing in: the server may have let us in already.
        if (Game is { } game && ConnectionState != 2)
        {
            ConnectionState = 2;
            Left = game.ExitAsync();
        }
    }

    /// <summary>
    /// Completes once all that we have asked of the server is on its way and the connection is closed. A program that ends before then may
    /// take a last request with it, such as a resignation.
    /// </summary>
    public Task Left { get; private set; } = Task.CompletedTask;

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

    /// <summary>
    /// We aren't in the room any more: its windows close, and what it showed goes. The names we ignore stay, for when we are back.
    /// </summary>
    private void ClearRoom()
    {
        foreach (var window in VisibleTables)
        {
            window.CloseWindow();
        }

        foreach (var frame in Invitations.Values.ToList())
        {
            frame.Withdraw();
        }

        AnsweredInvitations.Clear();

        foreach (var frame in InformationTable.Values)
        {
            frame.StopWaiting();
        }

        CloseBootFrame();
        _inviteTable = null;
        InviteFrame.SetVisible(false);
        VisibleTables.Clear();
        IdList.Clear();
        ChatListBox.Clear();
        Array.Clear(Tables);
        Ids.Clear();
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

        _rightPanel.Add(IdList, 10, 3, 0, 1, 4, 3, 1, 4, 0, 4, 4);

        var statusBorder = new YahooControl();
        statusBorder.SetBackColor(RgbColor.Black);
        _rightPanel.Add(statusBorder, 10, 2, 0, 2, 1, 1, 2, 4, 4, 0, 4);
        var statusInner = new YahooControl();
        statusInner.Add(ConnectionStatusLabel, 1, 1, 0, 0, true, 1, 1, 1, 1);
        statusBorder.Add(statusInner, 1, 1, 0, 0, true, 1, 1, 1, 1);
        _wayBack = new WayBack(statusInner, new YahooButton(UiText("reconnect", "Reconnect")));
        ConnectionStatusLabel.SetBackColor(GetYahooColor("yahoo.games.ante_tip_bg", 0xff9966));
        ConnectionStatusLabel.SetForeColor(GetYahooColor("yahoo.games.tablelist_fg", 255));

        TableList = CreateTableList();
        _rightPanel.Add(TableList, 17, 1, 3, 2, 1, 1, 1, 4, 4, 0, 4);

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

    public virtual bool IsConnected => ConnectionState == 0;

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
        if (frame.WaitingPingResponse || !IsConnected || GetId(frame.IdName) is null)
        {
            return;
        }

        frame.WaitingPingResponse = true;
        frame.PingButton.SetEnabled(false);
        frame.PingLabel.SetCaption(LookupString(TextId.ContactingServer));
        frame.PingStartTime = ClientTime.NowMilliseconds;
        Ping(frame.IdName);
    }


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

        if (MyId is not null && MyId != name)
        {
            IgnoredNames.Clear();
        }

        MyId = name;
        _loginNumber = RoomClient!.LoginNumber;
        _wayBack.Close();
        _unableToConnect?.Close();
        _unableToConnect = null;
        ConnectionStatusLabel.SetCaption(UiText("downloading_room", "Connected to games server as {0} ... downloading room state", name));
        ConnectionState = 0;
        SetListsPaintEnabled(false);
        _notSystemTested = true;

        // The server knows these only for as long as a connection lasts.
        foreach (var ignored in IgnoredNames.Keys)
        {
            Ignore(ignored);
        }

        if (DeclineAllInvitesCheckBox.IsChecked)
        {
            DeclineAllInvites(true);
        }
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

    string IAppletLoginHost.CookieName => ExtractIdFromCookie();

    ILoginView IAppletLoginHost.CreateLoginDialog() => new LoginDialog(Container, TimerHandler, InternationalCode, GetParameter("room"));

    void IAppletLoginHost.SignInCancelled()
    {
        // They may think better of it.
        if (ConnectionState == 3 && !Closed)
        {
            _wayBack.Open(byItself: false);
        }
    }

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

        Invitations[number] = new InvitedFrame(table, id, this);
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
        _ = new PoolTableCreatorDialog(this, Container);
    }

    protected TableList CreateTableList() => new(this, LookupString(TextId.Watch), LookupString(TextId.WhoIsWatching));

    public virtual void DeclineInvite(int table, string reason) => RoomClient?.DeclineInvitation(table, reason);

    public virtual void AcceptInvite(int table) => RoomClient?.AcceptInvitation(table);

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

            if (id.InviteListItem is not null)
            {
                InviteList.PutRatingSquare(color, id.InviteListItem, 0);
            }

            TableList.NotifyRatingColor(id, color);
        }

        id.RatingText = rating != Id.Provisional ? rating.ToString(CultureInfo.InvariantCulture) : Provisional;
        IdList.SetCell(id.RatingText, id.IdListItem!, 1);

        if (id.InviteListItem is not null)
        {
            InviteList.SetCell(id.RatingText, id.InviteListItem, 1);
        }

        foreach (var window in VisibleTables)
        {
            if (window.Table.Ids.Contains(id))
            {
                window.AddToList(id);
            }
        }
    }


    /// <summary>
    /// Invite (table &lt; 256) or boot (table + 256) the player of exactly that name: another player's may differ only in its capitals.
    /// Someone who isn't here can't be invited, but can be kept from coming to the table.
    /// </summary>
    public void InviteOrBoot(string caption, int table)
    {
        if (caption.Length == 0)
        {
            return;
        }

        var id = Ids.Values.FirstOrDefault(player => player.Caption == caption) ?? GetId(caption);

        if (table >= 256)
        {
            Boot(table - 256, id?.Name ?? caption);
        }
        else if (id is not null)
        {
            Invite(table, id.Name);
        }
        else
        {
            _ = new OkFrame(UiText("nobody_called", "There is nobody called {0} here.", caption), Processor, this);
        }
    }

    public void HandleIdClick(string name, int table) => InviteOrBoot(name, table);

    public void HandleNo(YesNoDialog dialog)
    {
    }

    public void HandleYes(YesNoDialog dialog) => JoinTable((int)dialog.Tag!);

    public void Invite(int table, string name) => RoomClient?.Invite(table, name);

    /// <summary>The window to choose whom to invite to a table.</summary>
    public void OpenInviteFrame(RoomTable table)
    {
        _inviteTable = table;
        InviteFrame.Open(table.Number);
    }

    public void MakeTable(TableOptions options) => RoomClient?.CreateTable(options);

    public void OpenBootFrame(RoomTable table)
    {
        CloseBootFrame();
        _bootTable = table;

        // Wide enough for any name: two may differ only in the last letter.
        var width = FontMetrics.For(YahooComponent.DefaultFont).StringWidth(new string('W', LongestName)) + 4;
        var list = new YahooListBox(4, width, 1, -1, null, false, true, true, null);
        _bootFrame = new IdFrame(this, Processor, this, list, LookupString(TextId.BootTitle), false);
        FillBootList(table);
        _bootFrame.Open(table.Number + 256);
    }

    /// <summary>The list has everybody at the table but us, and follows who comes and goes.</summary>
    private void FillBootList(RoomTable table)
    {
        var list = _bootFrame!.List;

        foreach (var item in list.Items.ToList())
        {
            if (!table.Ids.Contains((Id)item.Data!))
            {
                list.Remove(item);
            }
        }

        foreach (var id in table.Ids)
        {
            if (id.Name != MyId && !list.Items.Exists(item => item.Data == id))
            {
                list.Add(id.Caption, id);
            }
        }
    }

    private void CloseBootFrame()
    {
        _bootTable = null;
        _bootFrame?.SetVisible(false);
        _bootFrame?.Dispose();
        _bootFrame = null;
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

        table.Window = TableWindowFactory(this, table, client);
    }
}
