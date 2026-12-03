using System;

namespace YPool.Server.Tests;

/// <summary>One transport frame of the legacy Yahoo games protocol (after decryption).</summary>
/// <param name="Kind">What the frame is.</param>
/// <param name="Name">yport name for <see cref="LegacyFrameKind.Open"/>, reason for <see cref="LegacyFrameKind.Fail"/>.</param>
/// <param name="Port">Port index for open replies, close and data frames; -1 otherwise.</param>
/// <param name="Payload">
/// The frame's data (data frames; empty otherwise). <see cref="LegacyFrameCodec"/> gives each frame its own
/// array, so it stays valid after the receive buffer is reused.
/// </param>
internal readonly record struct LegacyFrame(LegacyFrameKind Kind, string? Name, int Port, ReadOnlyMemory<byte> Payload)
{
    public override string ToString() => Kind switch
    {
        LegacyFrameKind.Open when Port >= 0 => $"open '{Name}' -> port {Port}",
        LegacyFrameKind.Open => $"open '{Name}'",
        LegacyFrameKind.Fail => $"fail '{Name}'",
        LegacyFrameKind.Close => $"close port {Port}",
        LegacyFrameKind.Exit => "exit",
        _ => $"data port {Port} len {Payload.Length}",
    };
}
