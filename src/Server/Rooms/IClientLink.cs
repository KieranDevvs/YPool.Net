using System;
namespace YPool.Server.Rooms;

/// <summary>
/// One client's channel into one room (a "yport"). This is the boundary between the game logic and the
/// transport: a port on a game protocol connection (TCP, TLS or WebSocket), or a test's fake.
/// Implementations must be safe to call from the game loop without blocking.
/// </summary>
public interface IClientLink
{
    /// <summary>The client's address, as text.</summary>
    string RemoteAddress { get; }

    /// <summary>Queues one message. The bytes are copied before this returns (the caller reuses them).</summary>
    void Send(ReadOnlySpan<byte> message);

    /// <summary>Closes this room channel. The connection itself stays open.</summary>
    void Close();
}
