using System;
using System.Collections.Generic;
using YPool.Server.Rooms;

namespace YPool.Server.Tests;

/// <summary>Records what the server sends on one room channel.</summary>
internal sealed class FakeLink(string remoteAddress = "127.0.0.1") : IClientLink
{
    public List<byte[]> Sent { get; } = [];

    public bool Closed { get; private set; }

    public string RemoteAddress => remoteAddress;

    public void Send(ReadOnlyMemory<byte> message) => Sent.Add(message.ToArray());

    public void Close() => Closed = true;
}
