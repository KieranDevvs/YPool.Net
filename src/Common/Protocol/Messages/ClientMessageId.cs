namespace YPool.Common.Protocol.Messages;

/// <summary>
/// The first byte of a message from a client on a room channel. Room commands are 1–31, table commands 32–47 (the
/// table number follows the id), pool table commands 48–63. The legacy command each replaces is in brackets.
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

    /// <summary>[<c>'J'</c>]</summary>
    JoinTable = 9,

    /// <summary>[<c>'L'</c>]</summary>
    LeaveTable = 10,

    /// <summary>[<c>'N'</c>]</summary>
    NewTable = 11,

    /// <summary>[<c>'P'</c>]</summary>
    Watch = 12,

    /// <summary>[<c>'Q'</c>]</summary>
    PlayNow = 13,

    /// <summary>[<c>'V'</c>]</summary>
    DeclineInvitation = 14,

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

    /// <summary>[<c>'A'</c>]</summary>
    Robot = 33,

    /// <summary>[<c>'B'</c>]</summary>
    StartGame = 34,

    /// <summary>[<c>'C'</c>]</summary>
    TableChat = 35,

    /// <summary>[<c>'D'</c>]</summary>
    Stand = 36,

    /// <summary>[<c>'Q'</c>]</summary>
    Boot = 37,

    /// <summary>[<c>'T'</c>]</summary>
    Sit = 38,

    /// <summary>The answer to a cancel request [<c>'X'</c>].</summary>
    CancelResponse = 39,

    /// <summary>[<c>'^'</c>]</summary>
    Invite = 40,

    /// <summary>[<c>'{'</c>]</summary>
    Resign = 41,

    /// <summary>[<c>'%'</c>]</summary>
    Privacy = 42,

    /// <summary>[<c>'!'</c>]</summary>
    CancelRequest = 43,

    /// <summary>The shooter's cue, for the watchers [0x80].</summary>
    Cue = 48,

    /// <summary>The shooter's spin, for the watchers [0x81].</summary>
    English = 49,

    /// <summary>[0x82]</summary>
    Strike = 50,

    /// <summary>Training tables: re-rack [0x83].</summary>
    Reset = 51,

    /// <summary>The pocket called for the 8 [0x8E].</summary>
    CallPocket = 52,

    /// <summary>The shooter's time ran out [0x91].</summary>
    TimeExpired = 53,

    /// <summary>Solids or stripes, after an open-table pot [0x95].</summary>
    SelectGroup = 54,

    /// <summary>Ball in hand [0x9A].</summary>
    PlaceBall = 55,
}
