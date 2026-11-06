namespace YPool.Common.Protocol.Messages;

/// <summary>
/// The first byte of a message from the server on a room channel. Room messages are 1–39, table messages 40–55 (the
/// table number follows the id), pool table messages 56–71. The legacy message each replaces is in brackets; the
/// fields are in the game protocol's encoding (<see cref="Wire.WireWriter"/>), each with the signedness the
/// original client read it with.
/// </summary>
public enum ServerMessageId : byte
{
    /// <summary>The room channel is open: the client logs in next [<c>"GAMES"</c> and the versions].</summary>
    RoomReady = 1,

    /// <summary>name [byte 0, name].</summary>
    LoggedIn = 2,

    /// <summary>
    /// Everything a player is told on entering the room, in one message: the players there, themselves, the tables,
    /// the welcome, the ratings, their lists, preferences and flags. The client applies it exactly as it applied the
    /// messages it replaces, in the same order.
    /// </summary>
    RoomSnapshot = 3,

    /// <summary>Someone entered: name, avatar, public flags (if shown), rating [<c>'e'</c>, <c>'w'</c>, <c>'o'</c>, <c>'t'</c>].</summary>
    PlayerArrived = 4,

    /// <summary>text [<c>'a'</c>].</summary>
    Alert = 5,

    /// <summary>name, text [<c>'c'</c>].</summary>
    Chat = 6,

    /// <summary>table [<c>'d'</c>].</summary>
    TableClosed = 7,

    /// <summary>The account flags [<c>'f'</c>].</summary>
    Flags = 8,

    /// <summary>Someone pinged us: name [<c>'g'</c>].</summary>
    Pinged = 9,

    /// <summary>Our ping was answered: name [<c>'h'</c>].</summary>
    PingAnswered = 10,

    /// <summary>name, table [<c>'j'</c>].</summary>
    PlayerJoinedTable = 11,

    /// <summary>Our ping went out: name [<c>'k'</c>].</summary>
    PingDispatched = 12,

    /// <summary>name, table [<c>'l'</c>].</summary>
    PlayerLeftTable = 13,

    /// <summary>Blue system text [<c>'m'</c>].</summary>
    SystemMessage = 14,

    /// <summary>table, properties [<c>'n'</c>].</summary>
    TableOpened = 15,

    /// <summary>avatar, name [<c>'o'</c>].</summary>
    Avatar = 16,

    /// <summary>table, privacy [<c>'p'</c>].</summary>
    TablePrivacy = 17,

    /// <summary>We were booted: table, host [<c>'q'</c>].</summary>
    Booted = 18,

    /// <summary>table, seat, name ("" for an empty seat) [<c>'s'</c>].</summary>
    Seat = 19,

    /// <summary>name [<c>'x'</c>].</summary>
    PlayerLeft = 20,

    /// <summary>name, reason [<c>'v'</c>].</summary>
    InvitationDeclined = 21,

    /// <summary>name, flags [<c>'w'</c>].</summary>
    PublicFlags = 22,

    /// <summary>name, profile, idle milliseconds [<c>'y'</c>].</summary>
    Information = 23,

    /// <summary>names [<c>'1'</c>].</summary>
    Friends = 24,

    /// <summary>from, text [<c>'3'</c>].</summary>
    PrivateChat = 25,

    /// <summary>names [<c>'4'</c>].</summary>
    Ignored = 26,

    /// <summary>[<c>'6'</c>]</summary>
    FriendsOnly = 27,

    /// <summary>key, value [20].</summary>
    Preference = 28,

    /// <summary>table, from [<c>'i'</c>].</summary>
    Invited = 29,

    /// <summary>name, rating [<c>'t'</c>].</summary>
    Rating = 30,

    /// <summary>text [table <c>'1'</c>].</summary>
    TableLog = 40,

    /// <summary>seat, focused [table <c>'2'</c>].</summary>
    Focus = 41,

    /// <summary>name [table <c>'5'</c>].</summary>
    Host = 42,

    /// <summary>seat, avatar [table <c>'8'</c>].</summary>
    SeatAvatar = 43,

    /// <summary>The seat pressed Start, or -1 for none [table <c>'9'</c>].</summary>
    SitBegin = 44,

    /// <summary>seat, save [table <c>'='</c>].</summary>
    CancelRequested = 45,

    /// <summary>seat [table <c>'['</c>].</summary>
    Resigned = 46,

    /// <summary>The whole game, then the finished game count [table <c>'a'</c>].</summary>
    GameState = 47,

    /// <summary>The game started [table <c>'b'</c>].</summary>
    Begin = 48,

    /// <summary>name, text [table <c>'c'</c>].</summary>
    TableChat = 49,

    /// <summary>seat [table <c>'d'</c>].</summary>
    Stood = 50,

    /// <summary>seat, avatar, name [table <c>'t'</c>].</summary>
    Sat = 51,

    /// <summary>saved, by whom [table <c>'x'</c>].</summary>
    Cancelled = 52,

    /// <summary>seat, tip x, y, offset x, y, power [0x80].</summary>
    Cue = 56,

    /// <summary>seat, x, y [0x81].</summary>
    English = 57,

    /// <summary>seat, ball, hint ball, cue tip, english offset, first contact [0x82].</summary>
    Strike = 58,

    /// <summary>seat [0x83].</summary>
    Reset = 59,

    /// <summary>group [0x86].</summary>
    GroupSelected = 60,

    /// <summary>pocket [0x8D].</summary>
    PocketCalled = 61,

    /// <summary>The shot result after the time ran out [0x90].</summary>
    TimeExpired = 62,

    /// <summary>ball, x, y [0x9A].</summary>
    BallPlaced = 63,

    /// <summary>The server's shot result [0x9B].</summary>
    ShotResult = 64,
}
