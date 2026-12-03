using System;
using System.Buffers;
using System.Collections.Generic;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Tests;

/// <summary>
/// Frame codec for the legacy protocol.
/// <para>Handshake: server sends <c>"YAHOO!"</c> + int32 k1 + int32 k2; client replies <c>'Y'</c>.
/// Afterwards client→server bytes use keystream k1 and server→client bytes use k2.</para>
/// <para>Frames: <c>'o' UTF</c> (server reply adds int32 port), <c>'f' UTF</c>,
/// <c>'c' int32</c> (the original server wrote a stray uint16 4 first; both forms are accepted), <c>'d' int32 uint16-len payload</c>,
/// <c>'e' int32 int32-len payload</c>, <c>'X'</c>.</para>
/// </summary>
internal static class LegacyFrameCodec
{
    public static readonly byte[] ServerHello = "YAHOO!"u8.ToArray();
    public const byte ClientHello = (byte)'Y';

    /// <summary>
    /// Parses as many complete frames as possible from already-decrypted bytes.
    /// Returns the number of bytes consumed; a trailing partial frame is left unconsumed.
    /// </summary>
    public static int Parse(ReadOnlySpan<byte> data, FrameDirection direction, List<LegacyFrame> frames)
    {
        var cursor = new LegacySpanCursor(data);

        return (int)Parse(ref cursor, direction, frames);
    }

    /// <summary>As <see cref="Parse(ReadOnlySpan{byte}, FrameDirection, List{LegacyFrame})"/>, over bytes in several buffers (a pipe's).</summary>
    public static long Parse(ReadOnlySequence<byte> data, FrameDirection direction, List<LegacyFrame> frames)
    {
        if (data.IsSingleSegment)
        {
            return Parse(data.FirstSpan, direction, frames);
        }

        var cursor = new LegacySequenceCursor(data);

        return Parse(ref cursor, direction, frames);
    }

    private static long Parse<TCursor>(ref TCursor data, FrameDirection direction, List<LegacyFrame> frames)
        where TCursor : ILegacyFrameCursor, allows ref struct
    {
        while (data.Remaining > 0)
        {
            var start = data.Consumed;
            var kind = (LegacyFrameKind)data.ReadByte();
            LegacyFrame frame;

            switch (kind)
            {
                case LegacyFrameKind.Open:
                    if (!TryUtf(ref data, out var name))
                    {
                        return start;
                    }

                    var port = -1;

                    if (direction == FrameDirection.ServerToClient)
                    {
                        if (!data.TryReadInt(out port))
                        {
                            return start;
                        }
                    }

                    frame = new LegacyFrame(kind, name, port, default);
                    break;
                case LegacyFrameKind.Fail:
                    if (!TryUtf(ref data, out var reason))
                    {
                        return start;
                    }

                    frame = new LegacyFrame(kind, reason, -1, default);
                    break;
                case LegacyFrameKind.Close:
                    if (direction == FrameDirection.ServerToClient)
                    {
                        // The original server wrote a stray short 4 before the port;
                        // the C# server doesn't. Port indices are small, so a real index never starts 00 04.
                        if (!data.TryPeekShort(out var first))
                        {
                            return start;
                        }

                        if (first == 4)
                        {
                            data.Skip(2);
                        }
                    }

                    if (!data.TryReadInt(out var closed))
                    {
                        return start;
                    }

                    frame = new LegacyFrame(kind, null, closed, default);
                    break;
                case LegacyFrameKind.Data:
                case LegacyFrameKind.LargeData:
                    if (!data.TryReadInt(out var dataPort))
                    {
                        return start;
                    }

                    int length;

                    if (kind == LegacyFrameKind.Data)
                    {
                        if (!data.TryReadShort(out length))
                        {
                            return start;
                        }
                    }
                    else
                    {
                        if (!data.TryReadInt(out length))
                        {
                            return start;
                        }

                        if (length < 0)
                        {
                            throw new FormatException("illegal packet length");
                        }
                    }

                    if (data.Remaining < length)
                    {
                        return start;
                    }

                    frame = new LegacyFrame(kind, null, dataPort, data.ReadBytes(length));
                    break;
                case LegacyFrameKind.Exit:
                    frame = new LegacyFrame(kind, null, -1, default);
                    break;
                default:
                    throw new FormatException($"unknown frame type 0x{(byte)kind:x2} at offset {start}");
            }

            frames.Add(frame);
        }

        return data.Consumed;
    }

    public static void WriteOpen(JavaDataWriter writer, string yport)
    {
        writer.WriteByte((byte)LegacyFrameKind.Open);
        writer.WriteString(yport);
    }

    public static void WriteData(JavaDataWriter writer, int port, ReadOnlySpan<byte> payload)
    {
        if (payload.Length > short.MaxValue)
        {
            writer.WriteByte((byte)LegacyFrameKind.LargeData);
            writer.WriteInt(port);
            writer.WriteInt(payload.Length);
        }
        else
        {
            writer.WriteByte((byte)LegacyFrameKind.Data);
            writer.WriteInt(port);
            writer.WriteShort(payload.Length);
        }

        writer.Write(payload);
    }

    private static bool TryUtf<TCursor>(ref TCursor data, out string? value)
        where TCursor : ILegacyFrameCursor, allows ref struct
    {
        value = null;

        if (!data.TryReadShort(out var length) || data.Remaining < length)
        {
            return false;
        }

        value = data.ReadText(length);

        return true;
    }
}
