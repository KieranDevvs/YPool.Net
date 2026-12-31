namespace YPool.Common.Protocol.Messages;

/// <summary>
/// The first byte of a message from the server on a room channel. Room messages are 1–39, those about one table 40 and up (the
/// table's number follows the id, but for <see cref="GameResult"/>). The legacy message each replaces is in brackets; the fields
/// are in the game protocol's encoding (<see cref="Wire.WireWriter"/>).
/// </summary>
public enum ServerMessageId : byte
{
    /// <summary>The room channel is open: the client logs in next [<c>"GAMES"</c> and the versions].</summary>
    RoomReady = 1,

    /// <summary>name, the login's number (<see cref="ClientMessage.Login.CarriesOn"/>) [byte 0, name].</summary>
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

    /// <summary>The player is out of the room, or isn't let in: why (<see cref="RoomExit"/>), and what the server says about it. The channel then closes.</summary>
    ShownOut = 11,

    /// <summary>Our ping went out: name [<c>'k'</c>].</summary>
    PingDispatched = 12,

    /// <summary>Blue system text [<c>'m'</c>].</summary>
    SystemMessage = 14,

    /// <summary>table, its opening, its settings (<see cref="TableWire.ReadSettings"/>), its description [<c>'n'</c>].</summary>
    TableOpened = 15,

    /// <summary>avatar, name [<c>'o'</c>].</summary>
    Avatar = 16,

    /// <summary>name [<c>'x'</c>].</summary>
    PlayerLeft = 20,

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

    /// <summary>name, rating [<c>'t'</c>].</summary>
    Rating = 30,

    /// <summary>
    /// A table as this player may know it, after every change (<see cref="TableWire.ReadTable"/>); then, for someone who is there,
    /// what the change did to the balls (<see cref="BallsNews"/>), with the ball struck and the aim, or the balls
    /// (<see cref="TableWire.ReadBalls"/>).
    /// </summary>
    Table = 40,

    /// <summary>What the player asked of the table was refused: what, why, and whom it was about.</summary>
    Refused = 41,

    /// <summary>Something a player did that concerns this one (<c>Notice</c>): what, who, and what they said.</summary>
    Notice = 42,

    /// <summary>
    /// How a game ended, to everyone it concerns until their screen has answered (<see cref="ClientMessageId.ResultHeard"/>): the
    /// result's number, the table's, its opening, the game's number, who sat in each seat, the seat that won or -1, and whether it
    /// was rated.
    /// </summary>
    GameResult = 43,

    /// <summary>text [table <c>'1'</c>].</summary>
    TableLog = 44,

    /// <summary>seat, focused [table <c>'2'</c>].</summary>
    Focus = 45,

    /// <summary>name, text [table <c>'c'</c>].</summary>
    TableChat = 46,

    /// <summary>The shooter's cue and spin mark (<see cref="TableWire.ReadCue"/>) [0x80, 0x81].</summary>
    Cue = 47,
}
