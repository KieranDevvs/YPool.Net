using System;
using System.Buffers.Binary;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Tests;

/// <summary>Frame fields from one buffer.</summary>
internal ref struct LegacySpanCursor(ReadOnlySpan<byte> data) : ILegacyFrameCursor
{
    private readonly ReadOnlySpan<byte> _data = data;
    private int _position;

    public readonly long Consumed => _position;

    public readonly long Remaining => _data.Length - _position;

    public byte ReadByte() => _data[_position++];

    public bool TryReadInt(out int value)
    {
        if (_data.Length - _position < 4)
        {
            value = 0;
            return false;
        }

        value = BinaryPrimitives.ReadInt32BigEndian(_data[_position..]);
        _position += 4;

        return true;
    }

    public bool TryReadShort(out int value)
    {
        if (!TryPeekShort(out value))
        {
            return false;
        }

        _position += 2;

        return true;
    }

    public readonly bool TryPeekShort(out int value)
    {
        if (_data.Length - _position < 2)
        {
            value = 0;
            return false;
        }

        value = BinaryPrimitives.ReadUInt16BigEndian(_data[_position..]);

        return true;
    }

    public void Skip(int count) => _position += count;

    public byte[] ReadBytes(int length)
    {
        var bytes = _data.Slice(_position, length).ToArray();
        _position += length;

        return bytes;
    }

    public string ReadText(int length)
    {
        var text = JavaModifiedUtf8.Decode(_data.Slice(_position, length));
        _position += length;

        return text;
    }
}
