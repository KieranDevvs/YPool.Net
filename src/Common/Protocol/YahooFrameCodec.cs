using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using YPool.Common.Java;

namespace YPool.Common.Protocol;

/// <summary>
/// Frame codec for the legacy protocol (see <c>y.net.YahooSocket</c>, <c>server.net.YahooSocket</c>).
/// <para>Handshake: server sends <c>"YAHOO!"</c> + int32 k1 + int32 k2; client replies <c>'Y'</c>.
/// Afterwards client→server bytes use keystream k1 and server→client bytes use k2.</para>
/// <para>Frames: <c>'o' UTF</c> (server reply adds int32 port), <c>'f' UTF</c>,
/// <c>'c' int32</c> (the Java server wrote a stray uint16 4 first; both forms are accepted), <c>'d' int32 uint16-len payload</c>,
/// <c>'e' int32 int32-len payload</c>, <c>'X'</c>.</para>
/// </summary>
public static class YahooFrameCodec
{
    public static readonly byte[] ServerHello = "YAHOO!"u8.ToArray();
    public const byte ClientHello = (byte)'Y';

    /// <summary>
    /// Parses as many complete frames as possible from already-decrypted bytes.
    /// Returns the number of bytes consumed; a trailing partial frame is left unconsumed.
    /// </summary>
    public static int Parse(ReadOnlySpan<byte> data, FrameDirection direction, List<YahooFrame> frames)
    {
        var position = 0;

        while (position < data.Length)
        {
            var start = position;
            var kind = (FrameKind)data[position++];
            YahooFrame? frame;

            switch (kind)
            {
                case FrameKind.Open:
                    if (!TryUtf(data, ref position, out var name))
                    {
                        return start;
                    }

                    var port = -1;

                    if (direction == FrameDirection.ServerToClient)
                    {
                        if (!TryInt(data, ref position, out port))
                        {
                            return start;
                        }
                    }

                    frame = new YahooFrame(kind, name, port, default);
                    break;
                case FrameKind.Fail:
                    if (!TryUtf(data, ref position, out var reason))
                    {
                        return start;
                    }

                    frame = new YahooFrame(kind, reason, -1, default);
                    break;
                case FrameKind.Close:
                    if (direction == FrameDirection.ServerToClient)
                    {
                        // The Java server wrote a stray short 4 before the port (YahooBufferedOutputStream.writeInt);
                        // the C# server doesn't. Port indices are small, so a real index never starts 00 04.
                        if (data.Length - position < 2)
                        {
                            return start;
                        }

                        if (data[position] == 0 && data[position + 1] == 4)
                        {
                            position += 2;
                        }
                    }

                    if (!TryInt(data, ref position, out var closed))
                    {
                        return start;
                    }

                    frame = new YahooFrame(kind, null, closed, default);
                    break;
                case FrameKind.Data:
                case FrameKind.LargeData:
                    if (!TryInt(data, ref position, out var dataPort))
                    {
                        return start;
                    }

                    int length;

                    if (kind == FrameKind.Data)
                    {
                        if (data.Length - position < 2)
                        {
                            return start;
                        }

                        length = BinaryPrimitives.ReadUInt16BigEndian(data[position..]);
                        position += 2;
                    }
                    else
                    {
                        if (!TryInt(data, ref position, out length))
                        {
                            return start;
                        }

                        if (length < 0)
                        {
                            throw new FormatException("illegal packet length");
                        }
                    }

                    if (data.Length - position < length)
                    {
                        return start;
                    }

                    frame = new YahooFrame(kind, null, dataPort, data.Slice(position, length).ToArray());
                    position += length;
                    break;
                case FrameKind.Exit:
                    frame = new YahooFrame(kind, null, -1, default);
                    break;
                default:
                    throw new FormatException($"unknown frame type 0x{(byte)kind:x2} at offset {start}");
            }

            frames.Add(frame);
        }

        return position;
    }

    public static void WriteOpen(JavaDataWriter writer, string yport)
    {
        writer.WriteByte((byte)FrameKind.Open);
        writer.WriteUtf(yport);
    }

    public static void WriteData(JavaDataWriter writer, int port, ReadOnlySpan<byte> payload)
    {
        if (payload.Length > short.MaxValue)
        {
            writer.WriteByte((byte)FrameKind.LargeData);
            writer.WriteInt(port);
            writer.WriteInt(payload.Length);
        }
        else
        {
            writer.WriteByte((byte)FrameKind.Data);
            writer.WriteInt(port);
            writer.WriteShort(payload.Length);
        }

        writer.Write(payload);
    }

    private static bool TryInt(ReadOnlySpan<byte> data, ref int position, out int value)
    {
        if (data.Length - position < 4)
        {
            value = 0;
            return false;
        }

        value = BinaryPrimitives.ReadInt32BigEndian(data[position..]);
        position += 4;

        return true;
    }

    private static bool TryUtf(ReadOnlySpan<byte> data, ref int position, out string? value)
    {
        value = null;

        if (data.Length - position < 2)
        {
            return false;
        }

        int length = BinaryPrimitives.ReadUInt16BigEndian(data[position..]);

        if (data.Length - position - 2 < length)
        {
            return false;
        }

        value = ModifiedUtf8.Decode(data.Slice(position + 2, length));
        position += 2 + length;

        return true;
    }
}
