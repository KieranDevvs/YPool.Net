namespace YPool.Common.Protocol.Messages;

/// <summary>Why a player is out of a room, or couldn't come in (<see cref="ServerMessageId.ShownOut"/>).</summary>
public enum RoomExit : byte
{
    /// <summary>The line broke, or the server couldn't be reached. Never sent: a client says so to itself.</summary>
    Lost = 0,

    /// <summary>The sign-in isn't good, or not any more: the player must sign in again.</summary>
    SignInAgain = 1,

    /// <summary>The player has come into the room on another screen since.</summary>
    OtherScreen = 2,

    /// <summary>The player is banned.</summary>
    Banned = 3,

    /// <summary>The server needs another version of the client.</summary>
    OtherVersion = 4,

    /// <summary>The server couldn't let the player in just now.</summary>
    TryAgain = 5,

    /// <summary>The server cut the player off: it couldn't read what their client sent, or it broke a limit.</summary>
    CutOff = 6,

    /// <summary>The server is closing.</summary>
    Closing = 7,

    /// <summary>There is no such room. Never sent: the room can't be opened (<see cref="ControlMessageId.Failed"/>).</summary>
    NoSuchRoom = 8,
}
