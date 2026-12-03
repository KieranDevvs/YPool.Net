namespace YPool.Client.Core.Text;

/// <summary>
/// The texts of the <c>.ldict</c> dictionaries (<see cref="ClientStrings"/>) the client shows, by their index in the
/// dictionaries. Each is documented with its English text.
/// </summary>
public enum TextId
{
    /// <summary>"Alert"</summary>
    AlertFrameTitle = 0x0000,

    /// <summary>"OK"</summary>
    AlertFrameOk = 0x0001,

    /// <summary>"Sit"</summary>
    Sit = 0x0017,

    /// <summary>"This game was\nbrought to you by:"</summary>
    GameBroughtToYouBy = 0x0031,

    /// <summary>"Game Over"</summary>
    GameOverTitle = 0x0032,

    /// <summary>"Options"</summary>
    OptionsPanelTitle = 0x0034,

    /// <summary>"Table Type"</summary>
    TableTypePanelTitle = 0x0035,

    /// <summary>"Yes"</summary>
    Yes = 0x0041,

    /// <summary>"No"</summary>
    No = 0x0042,

    /// <summary>"Stop playing and cancel the result\nof this game (opponent must agree)."</summary>
    QuitAndCancelDescription = 0x0048,

    /// <summary>"Never Mind"</summary>
    NeverMind = 0x0049,

    /// <summary>"Quit Confirmation"</summary>
    QuitConfirmationTitle = 0x004a,

    /// <summary>"Quit and Forfeit:"</summary>
    QuitAndForfeitLabel = 0x004b,

    /// <summary>"Quit and Cancel"</summary>
    QuitAndCancel = 0x004c,

    /// <summary>"Quit and Forfeit"</summary>
    QuitAndForfeit = 0x004d,

    /// <summary>"Quit and forfeit the game."</summary>
    QuitAndForfeitDescription = 0x004e,

    /// <summary>"Quit and Save:"</summary>
    QuitAndSaveLabel = 0x004f,

    /// <summary>"Quit and Cancel:"</summary>
    QuitAndCancelLabel = 0x0050,

    /// <summary>"Stop playing and save the\ngame (opponent must agree)."</summary>
    QuitAndSaveDescription = 0x0051,

    /// <summary>"You are quitting an unfinished rated game:"</summary>
    QuittingUnfinishedRatedGame = 0x0052,

    /// <summary>"Quit and Save"</summary>
    QuitAndSave = 0x0053,

    /// <summary>"Accept"</summary>
    AcceptInvitation = 0x0079,

    /// <summary>"Decline All Invitations"</summary>
    DeclineAllInvitations = 0x007b,

    /// <summary>"Invited"</summary>
    InvitedTitle = 0x007c,

    /// <summary>"\n \nGame options: "</summary>
    InvitationGameOptions = 0x007d,

    /// <summary>"Reason:"</summary>
    InvitationReason = 0x007e,

    /// <summary>"(optional)"</summary>
    InvitationReasonOptional = 0x007f,

    /// <summary>" has invited you to table #"</summary>
    HasInvitedYouToTable = 0x0080,

    /// <summary>"\n \nWould you like to join?"</summary>
    WouldYouLikeToJoin = 0x0081,

    /// <summary>"Decline"</summary>
    DeclineInvitation = 0x0082,

    /// <summary>"Allow instant messages from my friends only."</summary>
    InstantMessagesFromFriendsOnly = 0x0083,

    /// <summary>"Ignore"</summary>
    PrivateChatIgnore = 0x0084,

    /// <summary>"From: "</summary>
    PrivateChatFrom = 0x0085,

    /// <summary>" started "</summary>
    PrivateChatStarted = 0x0086,

    /// <summary>"Profile"</summary>
    PrivateChatProfile = 0x0087,

    /// <summary>"Send"</summary>
    PrivateChatSend = 0x0088,

    /// <summary>"Close"</summary>
    PrivateChatClose = 0x0089,

    /// <summary>"Make your move and if"</summary>
    MakeYourMoveAndIf = 0x008a,

    /// <summary>"  Press 'Play Robot' to play the computer."</summary>
    PressPlayRobot = 0x008b,

    /// <summary>" does not return, you\nwill be given the option to force a resignation."</summary>
    DoesNotReturnForceResignation = 0x008e,

    /// <summary>"*** Save requested."</summary>
    SaveRequested = 0x008f,

    /// <summary>"Protected"</summary>
    Protected = 0x0090,

    /// <summary>" has requested that this game be saved.\nIs this acceptable?"</summary>
    HasRequestedSave = 0x0091,

    /// <summary>"Private"</summary>
    Private = 0x0092,

    /// <summary>" your "</summary>
    SpaceYourSpace = 0x0093,

    /// <summary>"Click a 'Sit' button to join the game."</summary>
    ClickSitToJoin = 0x0094,

    /// <summary>" has requested that this game be canceled.\nIs this acceptable?"</summary>
    HasRequestedCancel = 0x0095,

    /// <summary>"canceled."</summary>
    GameCanceled = 0x0096,

    /// <summary>"Stand Up"</summary>
    StandUp = 0x0097,

    /// <summary>"opponent"</summary>
    Opponent = 0x0098,

    /// <summary>"*** Anyone may join your table now."</summary>
    AnyoneMayJoin = 0x009b,

    /// <summary>"s."</summary>
    PluralEnding = 0x009c,

    /// <summary>"Waiting for opponent"</summary>
    WaitingForOpponent = 0x009d,

    /// <summary>"Quit"</summary>
    Quit = 0x009e,

    /// <summary>" has joined the table."</summary>
    HasJoinedTheTable = 0x009f,

    /// <summary>"Click 'Start Game' to begin."</summary>
    ClickStartGameToBegin = 0x00a0,

    /// <summary>"Help"</summary>
    Help = 0x00a1,

    /// <summary>" has left the table."</summary>
    HasLeftTheTable = 0x00a2,

    /// <summary>"*** Only people you have invited may play at or watch your table now."</summary>
    OnlyInvitedMayPlayOrWatch = 0x00a3,

    /// <summary>"Start Game"</summary>
    StartGame = 0x00a4,

    /// <summary>"Public"</summary>
    Public = 0x00a7,

    /// <summary>"Play  Robot"</summary>
    PlayRobot = 0x00a8,

    /// <summary>"Boot"</summary>
    Boot = 0x00aa,

    /// <summary>"*** Cancel requested."</summary>
    CancelRequested = 0x00ab,

    /// <summary>"*** Only people you have invited may play at your table now."</summary>
    OnlyInvitedMayPlay = 0x00ac,

    /// <summary>"*** You are host of this table.  This gives you the power to invite people to (or boot people from) your table.  You may also limit other players' access to your table by selecting its 'Table Type'."</summary>
    YouAreHost = 0x00af,

    /// <summary>"Your "</summary>
    YourSpace = 0x00b1,

    /// <summary>"Waiting for opponent to click 'Start'."</summary>
    WaitingForOpponentToStart = 0x00b2,

    /// <summary>" has left an unfinished rated game.\n"</summary>
    HasLeftUnfinishedRatedGame = 0x00b4,

    /// <summary>"*** Game "</summary>
    GameEndedPrefix = 0x00b5,

    /// <summary>"saved."</summary>
    GameSaved = 0x00b6,

    /// <summary>"Invite"</summary>
    Invite = 0x00b7,

    /// <summary>"partner"</summary>
    Partner = 0x00b8,

    /// <summary>"Sound"</summary>
    Sound = 0x00b9,

    /// <summary>"If"</summary>
    If = 0x00ba,

    /// <summary>"Enter Name:"</summary>
    EnterName = 0x00bf,

    /// <summary>"Select From List"</summary>
    SelectFromList = 0x00c0,

    /// <summary>"- or -"</summary>
    Or = 0x00c1,

    /// <summary>"Ping"</summary>
    Ping = 0x00c9,

    /// <summary>"Player information for "</summary>
    PlayerInformationFor = 0x00ca,

    /// <summary>"Send instant message:"</summary>
    SendInstantMessage = 0x00cb,

    /// <summary>" seconds."</summary>
    IdleSeconds = 0x00cc,

    /// <summary>" minutes. "</summary>
    IdleMinutes = 0x00ce,

    /// <summary>"Idle time: "</summary>
    IdleTime = 0x00cf,

    /// <summary>"Table"</summary>
    TableColumn = 0x00e1,

    /// <summary>"Who is Watching"</summary>
    WhoIsWatching = 0x00e2,

    /// <summary>"options: "</summary>
    TableOptionsPrefix = 0x00e3,

    /// <summary>"JOIN"</summary>
    Join = 0x00e4,

    /// <summary>" by "</summary>
    BootedBy = 0x00e8,

    /// <summary>"Rtng"</summary>
    RatingColumn = 0x00e9,

    /// <summary>" seconds.\nMy net delay: "</summary>
    NetDelaySecondsAndMyDelay = 0x00ea,

    /// <summary>" has invited you to take a seat."</summary>
    HasInvitedYouToSit = 0x00eb,

    /// <summary>"Ping dispatched ... waiting for response."</summary>
    PingDispatched = 0x00f2,

    /// <summary>"provisional"</summary>
    Provisional = 0x00f4,

    /// <summary>"Name"</summary>
    NameColumn = 0x00f5,

    /// <summary>"Attempting to connect to the games server"</summary>
    AttemptingToConnect = 0x00f6,

    /// <summary>"Play Now"</summary>
    PlayNow = 0x00f7,

    /// <summary>"Exit Games"</summary>
    ExitGames = 0x00f9,

    /// <summary>"'s net delay: "</summary>
    NetDelay = 0x00fb,

    /// <summary>"Say:"</summary>
    Say = 0x00fd,

    /// <summary>"Contacting games server ..."</summary>
    ContactingServer = 0x00ff,

    /// <summary>"Unable to connect to server.\nOne of four things could have caused this:\n1)You are behind a firewall.\n2)You are not connected to the internet.\n3)The games server is down.\n4)You have a stale page in your cache."</summary>
    UnableToConnect = 0x0105,

    /// <summary>"Create Table"</summary>
    CreateTable = 0x0106,

    /// <summary>"Small Windows"</summary>
    SmallWindows = 0x0108,

    /// <summary>"Tbl"</summary>
    TableNumberColumn = 0x0109,

    /// <summary>"You have been booted from table "</summary>
    BootedFromTable = 0x010b,

    /// <summary>"IMs from\nfriends only"</summary>
    InstantMessagesFromFriendsOnlyShort = 0x0111,

    /// <summary>" ... downloading room state"</summary>
    DownloadingRoomState = 0x0115,

    /// <summary>"Error logging into server."</summary>
    ErrorLoggingIn = 0x0118,

    /// <summary>"Decline all\ninvitations"</summary>
    DeclineAllInvitationsShort = 0x0119,

    /// <summary>"Rung"</summary>
    RungColumn = 0x011c,

    /// <summary>"You cannot ignore yourself."</summary>
    CannotIgnoreYourself = 0x011d,

    /// <summary>"Disconnected from server"</summary>
    Disconnected = 0x0123,

    /// <summary>"Connected to games server as "</summary>
    ConnectedAs = 0x0125,

    /// <summary>"Ratings"</summary>
    Ratings = 0x0128,

    /// <summary>" to\nresign the game."</summary>
    ToResignTheGame = 0x0129,

    /// <summary>" to return."</summary>
    ToReturn = 0x012a,

    /// <summary>"Wait for your "</summary>
    WaitForYour = 0x012b,

    /// <summary>"Force your "</summary>
    ForceYour = 0x012c,

    /// <summary>"Save Game"</summary>
    SaveGame = 0x012d,

    /// <summary>"Cancel Game:"</summary>
    CancelGameLabel = 0x012e,

    /// <summary>"Cancel Game"</summary>
    CancelGame = 0x012f,

    /// <summary>"Force Forfeit:"</summary>
    ForceForfeitLabel = 0x0130,

    /// <summary>"Wait"</summary>
    Wait = 0x0131,

    /// <summary>"Stop playing and save the game."</summary>
    SaveGameDescription = 0x0132,

    /// <summary>" has abandoned an unfinished rated game:"</summary>
    HasAbandonedUnfinishedRatedGame = 0x0133,

    /// <summary>"Stop playing and do not\nrecord the result of this game."</summary>
    CancelGameDescription = 0x0134,

    /// <summary>"Save Game:"</summary>
    SaveGameLabel = 0x0135,

    /// <summary>"Force Forfeit"</summary>
    ForceForfeit = 0x0136,

    /// <summary>"Wait:"</summary>
    WaitLabel = 0x0137,

    /// <summary>"OK"</summary>
    GameOverOk = 0x0140,

    /// <summary>"Alert"</summary>
    AlertDialogTitle = 0x0164,

    /// <summary>"OK"</summary>
    AlertDialogOk = 0x0165,

    /// <summary>"Cancel"</summary>
    IdFrameCancel = 0x0168,

    /// <summary>"Ignore"</summary>
    InformationIgnore = 0x016c,

    /// <summary>"Profile"</summary>
    InformationProfile = 0x016d,

    /// <summary>"Send"</summary>
    InformationSend = 0x016e,

    /// <summary>"Close"</summary>
    InformationClose = 0x016f,

    /// <summary>"Boot"</summary>
    BootTitle = 0x0179,

    /// <summary>" seconds."</summary>
    NetDelaySeconds = 0x017c,

    /// <summary>"Invite"</summary>
    InviteTitle = 0x0180,

    /// <summary>" has declined your invitation.\nReason: "</summary>
    HasDeclinedYourInvitation = 0x01f5,

    /// <summary>The forfeit confirmation (in no dictionary: the client falls back to its own text).</summary>
    ForfeitConfirmation = 0x0742,

    /// <summary>"Show a link to my game in\nmy Yahoo! Messenger status."</summary>
    ShowLinkInMessengerStatus = 0x0b4c,

    /// <summary>"Learn More"</summary>
    LearnMore = 0x0b4d,

    /// <summary>"Watch"</summary>
    Watch = 0x0b80,

    /// <summary>"Your "</summary>
    AbandonedYourSpace = 0x0c5b,

    /// <summary>"Options"</summary>
    OptionsDialogTitle = 0x0d35,

    /// <summary>"Done"</summary>
    Done = 0x0d36,

    /// <summary>"Options"</summary>
    OptionsButton = 0x0d43,

    /// <summary>"Watch"</summary>
    InformationWatch = 0x0d44,

    /// <summary>"Avatars:"</summary>
    Avatars = 0x0dde,

    /// <summary>"Profanity Filter:"</summary>
    ProfanityFilter = 0x0de8,

    /// <summary>" minute. "</summary>
    IdleMinute = 0x0e0c,

    /// <summary>"None"</summary>
    ProfanityNone = 0x0e1b,

    /// <summary>"Strong"</summary>
    ProfanityStrong = 0x0e1c,

    /// <summary>"Weak"</summary>
    ProfanityWeak = 0x0e1d,

    /// <summary>"Time Left: "</summary>
    TimeLeft = 0x1129,

    /// <summary>"Advertisement:"</summary>
    Advertisement = 0x1131,

    /// <summary>"Choose Type"</summary>
    ChooseTypeTitle = 0x11bf,

    /// <summary>"Ok"</summary>
    ChooseTypeOk = 0x11c0,

    /// <summary>"solid "</summary>
    Solids = 0x11c1,

    /// <summary>"stripe"</summary>
    Stripes = 0x11c2,

    /// <summary>After a player's name while they choose solids or stripes (in no dictionary).</summary>
    IsChoosingBallType = 0x11c5,

    /// <summary>" has ball in hand."</summary>
    HasBallInHand = 0x11c6,

    /// <summary>"Click a ball you wish to strike."</summary>
    ClickBallToStrike = 0x1214,

    /// <summary>"Drag cue with left mouse button."</summary>
    DragCueWithLeftButton = 0x1217,

    /// <summary>"Press space to shoot."</summary>
    PressSpaceToShoot = 0x1243,

    /// <summary>"Shoot Again!"</summary>
    ShootAgain = 0x1253,

    /// <summary>"Shoot!"</summary>
    Shoot = 0x1254,

    /// <summary>The hint to choose solids or stripes (in no dictionary).</summary>
    ChooseBallType = 0x1259,

    /// <summary>"Which ball type would you like to play?"</summary>
    WhichBallType = 0x125c,

    /// <summary>"You may move the cue ball before you shoot."</summary>
    MayMoveCueBall = 0x125d,

    /// <summary>"reset"</summary>
    Reset = 0x12b5,

    /// <summary>" no timer."</summary>
    NoTimer = 0x132d,

    /// <summary>" rated."</summary>
    Rated = 0x132e,

    /// <summary>" sec. per move."</summary>
    SecondsPerMove = 0x132f,

    /// <summary>"English"</summary>
    English = 0x1338,

    /// <summary>"Power"</summary>
    Power = 0x136c,

    /// <summary>" Time per move:"</summary>
    TimePerMove = 0x13fc,

    /// <summary>"Cancel"</summary>
    CreateTableCancel = 0x1400,

    /// <summary>"Game Options"</summary>
    CreateTableTitle = 0x1402,

    /// <summary>"Rated game."</summary>
    RatedGame = 0x1403,

    /// <summary>"Start"</summary>
    CreateTableStart = 0x1404,

    /// <summary>"sec."</summary>
    Seconds = 0x140a,

    /// <summary>" wins the game."</summary>
    WinsTheGame = 0x1413,

    /// <summary>"Time to game start: "</summary>
    TimeToGameStart = 0x1605,

    /// <summary>"1 day"</summary>
    OneDay = 0x1629,

    /// <summary>"1 hour"</summary>
    OneHour = 0x162a,

    /// <summary>"1 minute"</summary>
    OneMinute = 0x162b,

    /// <summary>"10 minutes"</summary>
    TenMinutes = 0x162c,

    /// <summary>"15 minutes"</summary>
    FifteenMinutes = 0x162d,

    /// <summary>"3 hours"</summary>
    ThreeHours = 0x162e,

    /// <summary>"30 minutes"</summary>
    ThirtyMinutes = 0x162f,

    /// <summary>"5 minutes"</summary>
    FiveMinutes = 0x1630,

    /// <summary>"Ban"</summary>
    Ban = 0x1631,

    /// <summary>"Kick"</summary>
    Kick = 0x1632,

    /// <summary>"Mute"</summary>
    Mute = 0x1633,

    /// <summary>"Room Administration:"</summary>
    RoomAdministration = 0x1634,

    /// <summary>"Cancel"</summary>
    AllStarCancel = 0x1676,

    /// <summary>"Learn More"</summary>
    AllStarLearnMore = 0x1677,

    /// <summary>"9-ball pool is available to Yahoo! Games All-Star members only."</summary>
    NineBallAllStarOnly = 0x169c,

    /// <summary>"8-ball."</summary>
    EightBallOption = 0x16b2,

    /// <summary>"9-ball."</summary>
    NineBallOption = 0x16b3,

    /// <summary>"8-ball."</summary>
    EightBallTitle = 0x16b5,

    /// <summary>"9-ball."</summary>
    NineBallTitle = 0x16b6,

    /// <summary>"Training."</summary>
    TrainingTitle = 0x16b7,

    /// <summary>"Description:\n(optional)"</summary>
    TableDescription = 0x16b8,

    /// <summary>"Show All-Star\nmembership"</summary>
    ShowAllStarMembership = 0x16b9,

    /// <summary>"Voice"</summary>
    Voice = 0x16ba,

    /// <summary>"Cancel"</summary>
    TableLabelCancel = 0x1761,

    /// <summary>"Game Options"</summary>
    TableLabelTitle = 0x1762,

    /// <summary>"Start"</summary>
    TableLabelStart = 0x1763,

    /// <summary>"y"</summary>
    NineBallAvailable = 0x179d,

    /// <summary>"Swap"</summary>
    Swap = 0x18cd,
}
