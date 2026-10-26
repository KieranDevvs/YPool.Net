using System;
using System.Buffers.Binary;
using System.IO;

namespace YPool.Common.Java;

/// <summary>Big-endian reader with the same decodings as <c>java.io.DataInputStream</c>.</summary>
public sealed class JavaDataReader
{
    private readonly ReadOnlyMemory<byte> _data;
    private int _position;

    public JavaDataReader(ReadOnlyMemory<byte> data) => _data = data;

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

    /// <summary>Java <c>readByte</c> is signed.</summary>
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

    public string ReadUtf()
    {
        var length = ReadUnsignedShort();
        return ModifiedUtf8.Decode(Take(length));
    }

    public void Skip(int count) => Take(count);
}
