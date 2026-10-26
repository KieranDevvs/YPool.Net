using System;

namespace YPool.Client.Core.Protocol;

public sealed record ConnectionEvent(ConnectionEventKind Kind, int Port, string? Name, ReadOnlyMemory<byte> Payload, Exception? Error = null);
