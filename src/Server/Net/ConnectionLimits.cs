using System;
using YPool.Common.Protocol;

namespace YPool.Server.Net;

/// <summary>How long the server waits for a client before it drops the connection.</summary>
public sealed record ConnectionLimits
{
    /// <summary>For its hello.</summary>
    public TimeSpan Handshake { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>For it to take what is sent: one that has stopped reading stalls a write.</summary>
    public TimeSpan Write { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// For a word from it. The client answers every sign of life by itself (<see cref="ControlMessageId.Alive"/>), however quiet its player
    /// is, so one that says nothing for this long has a dead line.
    /// </summary>
    public TimeSpan Silence { get; init; } = GameProtocol.SignOfLife * 4;
}
