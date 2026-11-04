using System;
using System.Buffers.Binary;
using System.IO;

namespace YPool.Common.Protocol.Wire;

/// <summary>Big-endian reader for the wire format (strings in modified UTF-8, see <see cref="WireText"/>).</summary>
public sealed class WireReader
{
    private readonly ReadOnlyMemory<byte> _data;
    private int _position;

    public WireReader(ReadOnlyMemory<byte> data) => _data = data;

    public int Position => _position;

    public int Remaining => _data.Length - _position;

    private ReadOnlySpan<byte> Take(int count)
    {
        if (count > Remaining)
        {
            throw new EndOfStreamException($"needed {count} bytes, {Remaining} remaining");
        }

        var span = _data.Span.Slice(_position, count);
        _position += count;

        return span;
    }

    public bool ReadBoolean() => Take(1)[0] != 0;

    /// <summary>Bytes on the wire are signed.</summary>
    public sbyte ReadByte() => (sbyte)Take(1)[0];

    public int ReadUnsignedByte() => Take(1)[0];

    public short ReadShort() => BinaryPrimitives.ReadInt16BigEndian(Take(2));

    public int ReadUnsignedShort() => BinaryPrimitives.ReadUInt16BigEndian(Take(2));

    public char ReadChar() => (char)BinaryPrimitives.ReadUInt16BigEndian(Take(2));

    public int ReadInt() => BinaryPrimitives.ReadInt32BigEndian(Take(4));

    public long ReadLong() => BinaryPrimitives.ReadInt64BigEndian(Take(8));

    public float ReadFloat() => BitConverter.Int32BitsToSingle(ReadInt());

    public double ReadDouble() => BitConverter.Int64BitsToDouble(ReadLong());

    public ReadOnlySpan<byte> ReadBytes(int count) => Take(count);

    public string ReadString()
    {
        var length = ReadUnsignedShort();
        return WireText.Decode(Take(length));
    }

    public void Skip(int count) => Take(count);
}
