using System;
using System.Buffers;
using System.IO;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Protocol;

/// <summary>Writes and parses the frames of <see cref="GameProtocol"/>: <c>length channel payload</c>.</summary>
public static class FrameCodec
{
    /// <summary>Writes one frame.</summary>
    public static void Write(WireWriter output, int channel, ReadOnlySpan<byte> payload)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(channel);
        output.WriteVarUInt((uint)(WireWriter.VarUIntLength((uint)channel) + payload.Length));
        output.WriteVarUInt((uint)channel);
        output.Write(payload);
    }

    /// <summary>How many bytes <see cref="Write"/> takes for a frame on <paramref name="channel"/> with <paramref name="payloadLength"/> bytes.</summary>
    public static int FramedLength(int channel, int payloadLength)
    {
        var length = WireWriter.VarUIntLength((uint)channel) + payloadLength;

        return WireWriter.VarUIntLength((uint)length) + length;
    }

    /// <summary>
    /// Parses the frame at the start of <paramref name="data"/>. False if it hasn't all arrived yet; throws
    /// <see cref="InvalidDataException"/> if it is malformed or longer than <paramref name="maxLength"/> (which is
    /// known from its length field, before the rest arrives).
    /// </summary>
    /// <param name="data">Received bytes.</param>
    /// <param name="maxLength">The longest frame accepted.</param>
    /// <param name="consumed">The frame's whole length, its length field included.</param>
    /// <param name="channel">Its channel.</param>
    /// <param name="payload">Its payload, within <paramref name="data"/>.</param>
    public static bool TryRead(ReadOnlySpan<byte> data, int maxLength, out int consumed, out int channel, out ReadOnlySpan<byte> payload)
    {
        consumed = 0;
        channel = 0;
        payload = default;

        if (!TryReadVarUInt(data, out var length, out var lengthBytes))
        {
            return false;
        }

        var frameLength = CheckLength(length, maxLength);

        if (data.Length - lengthBytes < frameLength)
        {
            return false;
        }

        var frame = data.Slice(lengthBytes, frameLength);

        if (!TryReadVarUInt(frame, out var channelValue, out var channelBytes) || channelValue > int.MaxValue)
        {
            throw new InvalidDataException("malformed frame channel");
        }

        channel = (int)channelValue;
        payload = frame[channelBytes..];
        consumed = lengthBytes + frameLength;

        return true;
    }

    /// <summary>As <see cref="TryRead(ReadOnlySpan{byte}, int, out int, out int, out ReadOnlySpan{byte})"/>, over bytes in several buffers (a pipe's); the reader moves past the frame.</summary>
    public static bool TryRead(ref SequenceReader<byte> reader, int maxLength, out int channel, out ReadOnlySequence<byte> payload)
    {
        channel = 0;
        payload = default;
        var startConsumed = reader.Consumed;

        if (!TryReadVarUInt(ref reader, out var length))
        {
            reader.Rewind(reader.Consumed - startConsumed);

            return false;
        }

        var frameLength = CheckLength(length, maxLength);

        if (reader.Remaining < frameLength)
        {
            reader.Rewind(reader.Consumed - startConsumed);

            return false;
        }

        var frame = reader.UnreadSequence.Slice(0, frameLength);
        var frameReader = new SequenceReader<byte>(frame);

        if (!TryReadVarUInt(ref frameReader, out var channelValue) || channelValue > int.MaxValue)
        {
            throw new InvalidDataException("malformed frame channel");
        }

        channel = (int)channelValue;
        payload = frame.Slice(frameReader.Position);
        reader.Advance(frameLength);

        return true;
    }

    private static int CheckLength(uint length, int maxLength)
    {
        if (length == 0)
        {
            throw new InvalidDataException("empty frame");
        }

        if (length > (uint)maxLength)
        {
            throw new InvalidDataException($"frame of {length} bytes (at most {maxLength})");
        }

        return (int)length;
    }

    /// <summary>A variable-length integer at the start of <paramref name="data"/>; false if it is cut short.</summary>
    private static bool TryReadVarUInt(ReadOnlySpan<byte> data, out uint value, out int length)
    {
        value = 0;

        for (length = 0; length < 5; length++)
        {
            if (length == data.Length)
            {
                return false;
            }

            uint part = data[length];
            value = Accumulate(value, part, length);

            if (part < 0x80)
            {
                length++;

                return true;
            }
        }

        throw new InvalidDataException("variable-length integer too long");
    }

    private static bool TryReadVarUInt(ref SequenceReader<byte> reader, out uint value)
    {
        value = 0;

        for (var index = 0; index < 5; index++)
        {
            if (!reader.TryRead(out var part))
            {
                return false;
            }

            value = Accumulate(value, part, index);

            if (part < 0x80)
            {
                return true;
            }
        }

        throw new InvalidDataException("variable-length integer too long");
    }

    private static uint Accumulate(uint value, uint part, int index)
    {
        if (index == 4 && part > 0x0F)
        {
            throw new InvalidDataException("variable-length integer overflows 32 bits");
        }

        if (part == 0 && index != 0)
        {
            throw new InvalidDataException("overlong variable-length integer");
        }

        return value | ((part & 0x7F) << (7 * index));
    }
}
