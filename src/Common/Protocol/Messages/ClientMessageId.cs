namespace YPool.Common.Protocol.Messages;

/// <summary>
/// The first byte of a message from a client on a room channel. Those about one table are 32 and up (the table's
/// number follows the id, but for <see cref="ResultHeard"/>). The legacy command each replaces is in brackets.
/// </summary>
public enum ClientMessageId : byte
{
    /// <summary>The first message on a room channel [the login, byte 0].</summary>
    Login = 1,

    /// <summary>[<c>'C'</c>]</summary>
    Chat = 2,

    /// <summary>[<c>'#'</c>]</summary>
    PrivateChat = 3,

    /// <summary>A client error, for the server's log [<c>'E'</c>].</summary>
    ErrorReport = 4,

    /// <summary>[<c>'F'</c>]</summary>
    SetAvatar = 5,

    /// <summary>[<c>'G'</c>]</summary>
    Ping = 6,

    /// <summary>The answer to a ping [<c>'H'</c>].</summary>
    Pong = 7,

    /// <summary>[<c>'I'</c>]</summary>
    Information = 8,

    /// <summary>[<c>'N'</c>]</summary>
    NewTable = 11,

    /// <summary>[<c>'P'</c>]</summary>
    Watch = 12,

    /// <summary>[<c>'Q'</c>]</summary>
    PlayNow = 13,

    /// <summary>[<c>'X'</c>]</summary>
    Exit = 15,

    /// <summary>Admins only [<c>'_'</c>].</summary>
    Ban = 16,

    /// <summary>Admins only [<c>'('</c>].</summary>
    Mute = 17,

    /// <summary>[<c>'&amp;'</c>]</summary>
    DeclineAllInvitations = 18,

    /// <summary>[<c>'$'</c>]</summary>
    Ignore = 19,

    /// <summary>[<c>'%'</c>]</summary>
    Unignore = 20,

    /// <summary>[<c>'^'</c>]</summary>
    FriendsOnly = 21,

    /// <summary>A stored preference [20].</summary>
    SetPreference = 22,

    /// <summary>The table window gained or lost focus [<c>'0'</c>/<c>'1'</c>].</summary>
    Focus = 32,

    /// <summary>[<c>'C'</c>]</summary>
    TableChat = 33,

    /// <summary>The shooter's cue and spin mark, for the other screens [0x80, 0x81].</summary>
    Cue = 34,

    /// <summary>
    /// Anything the rules decide about: coming and leaving, sitting, starting, every move, cancelling, and what the host does
    /// [<c>'J'</c>, <c>'L'</c>, <c>'V'</c>, <c>'B'</c>, <c>'D'</c>, <c>'Q'</c>, <c>'T'</c>, <c>'X'</c>, <c>'^'</c>, <c>'{'</c>,
    /// <c>'%'</c>, <c>'!'</c>, 0x82, 0x83, 0x8E, 0x95, 0x9A].
    /// </summary>
    Ask = 35,

    /// <summary>A result has reached the player: its number.</summary>
    ResultHeard = 36,
}
