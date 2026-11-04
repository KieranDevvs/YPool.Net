using System;

namespace YPool.Common.Protocol;

/// <summary>One transport frame of the legacy Yahoo games protocol (after decryption).</summary>
/// <param name="Kind">What the frame is.</param>
/// <param name="Name">yport name for <see cref="FrameKind.Open"/>, reason for <see cref="FrameKind.Fail"/>.</param>
/// <param name="Port">Port index for open replies, close and data frames; -1 otherwise.</param>
/// <param name="Payload">
/// The frame's data (data frames; empty otherwise). <see cref="YahooFrameCodec.Parse"/> gives each frame its own
/// array, so it stays valid after the receive buffer is reused.
/// </param>
public readonly record struct YahooFrame(FrameKind Kind, string? Name, int Port, ReadOnlyMemory<byte> Payload)
{
    public override string ToString() => Kind switch
    {
        FrameKind.Open when Port >= 0 => $"open '{Name}' -> port {Port}",
        FrameKind.Open => $"open '{Name}'",
        FrameKind.Fail => $"fail '{Name}'",
        FrameKind.Close => $"close port {Port}",
        FrameKind.Exit => "exit",
        _ => $"data port {Port} len {Payload.Length}",
    };
}
