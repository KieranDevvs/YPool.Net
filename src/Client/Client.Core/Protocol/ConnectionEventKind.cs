namespace YPool.Client.Core.Protocol;

public enum ConnectionEventKind
{
    /// <summary>The server opened a room channel: <see cref="ConnectionEvent.Name"/> on <see cref="ConnectionEvent.Port"/>.</summary>
    Opened,

    /// <summary>The server refused to open a room (<see cref="ConnectionEvent.Name"/> is the reason).</summary>
    Failed,

    /// <summary>The server closed a room channel.</summary>
    Closed,

    /// <summary>One message on a room channel.</summary>
    Message,

    /// <summary>The connection ended (<see cref="ConnectionEvent.Error"/> is set if it failed).</summary>
    Disconnected,
}
