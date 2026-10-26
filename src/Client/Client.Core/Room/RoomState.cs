namespace YPool.Client.Core.Room;

/// <summary>How far a room session has got.</summary>
public enum RoomState
{
    /// <summary>Waiting for the server's "GAMES" banner.</summary>
    Opening,

    /// <summary>Login sent, waiting for the reply.</summary>
    LoggingIn,

    /// <summary>Logged in and in the room.</summary>
    InRoom,

    /// <summary>Closed (logged out, refused or disconnected).</summary>
    Closed,
}
