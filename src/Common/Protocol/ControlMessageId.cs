namespace YPool.Common.Protocol;

/// <summary>The first byte of a message on the control channel (<see cref="GameProtocol.ControlChannel"/>).</summary>
public enum ControlMessageId : byte
{
    /// <summary>Client: open a room (its name) [legacy <c>'o'</c>].</summary>
    Open = 1,

    /// <summary>Server: the room is open (its name, then its port) [<c>'o'</c>].</summary>
    Opened = 2,

    /// <summary>Either side: close the room on a port (the port) [<c>'c'</c>].</summary>
    Close = 3,

    /// <summary>Server: the room couldn't be opened (why) [<c>'f'</c>].</summary>
    Failed = 4,

    /// <summary>Client: goodbye; the server closes the connection [<c>'X'</c>].</summary>
    Exit = 5,

    /// <summary>
    /// Either side: the line is alive. The server says so every <see cref="GameProtocol.SignOfLife"/>, and the client answers. A side
    /// that hears nothing for much longer takes the line for dead.
    /// </summary>
    Alive = 6,
}
