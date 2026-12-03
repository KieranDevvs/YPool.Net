using System;
using System.Buffers;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Tests;

/// <summary>Frame fields from bytes in several buffers; a field may straddle two.</summary>
internal ref struct LegacySequenceCursor(ReadOnlySequence<byte> data) : ILegacyFrameCursor
{
    private SequenceReader<byte> _reader = new(data);

    public readonly long Consumed => _reader.Consumed;

    public readonly long Remaining => _reader.Remaining;

    public byte ReadByte()
    {
        _reader.TryRead(out var value);

        return value;
    }

    public bool TryReadInt(out int value) => _reader.TryReadBigEndian(out value);

    public bool TryReadShort(out int value)
    {
        var read = _reader.TryReadBigEndian(out short field);
        value = (ushort)field;

        return read;
    }

    public readonly bool TryPeekShort(out int value)
    {
        if (_reader.Remaining < 2)
        {
            value = 0;
            return false;
        }

        _reader.TryPeek(0, out var high);
        _reader.TryPeek(1, out var low);
        value = (high << 8) | low;

        return true;
    }

    public void Skip(int count) => _reader.Advance(count);

    public byte[] ReadBytes(int length)
    {
        var bytes = new byte[length];
        _reader.TryCopyTo(bytes);
        _reader.Advance(length);

        return bytes;
    }

    public string ReadText(int length)
    {
        string text;

        if (_reader.UnreadSpan.Length >= length)
        {
            text = JavaModifiedUtf8.Decode(_reader.UnreadSpan[..length]);
        }
        else
        {
            var bytes = ArrayPool<byte>.Shared.Rent(length);
            _reader.TryCopyTo(bytes.AsSpan(0, length));
            text = JavaModifiedUtf8.Decode(bytes.AsSpan(0, length));
            ArrayPool<byte>.Shared.Return(bytes);
        }

        _reader.Advance(length);

        return text;
    }
}
