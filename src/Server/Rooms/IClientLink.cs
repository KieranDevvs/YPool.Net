using System;
namespace YPool.Server.Rooms;

/// <summary>
/// One client's channel into one room (a legacy "yport"). This is the boundary between the game logic and the
/// transport: today it is a port on a legacy TCP connection; a future transport only has to provide this.
/// Implementations must be safe to call from the game loop without blocking.
/// </summary>
public interface IClientLink
{
    /// <summary>The client's address, as text.</summary>
    string RemoteAddress { get; }

    /// <summary>Queues one message (a <c>'d'</c>/<c>'e'</c> payload in the legacy transport).</summary>
    void Send(ReadOnlyMemory<byte> message);

    /// <summary>Closes this room channel (legacy <c>'c'</c> frame). The connection itself stays open.</summary>
    void Close();
}
