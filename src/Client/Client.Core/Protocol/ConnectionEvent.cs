using System;

namespace YPool.Client.Core.Protocol;

public readonly record struct ConnectionEvent(ConnectionEventKind Kind, int Port, string? Name, ReadOnlyMemory<byte> Payload, Exception? Error = null);
