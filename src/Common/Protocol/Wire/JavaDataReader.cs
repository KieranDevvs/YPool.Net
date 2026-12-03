using System;
using System.Buffers.Binary;
using System.IO;

namespace YPool.Common.Protocol.Wire;

/// <summary>Reads the original's <c>DataInputStream</c> layout (see <see cref="JavaDataWriter"/>).</summary>
public sealed class JavaDataReader : IWireReader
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

    public sbyte ReadByte() => (sbyte)Take(1)[0];

    public int ReadUnsignedByte() => Take(1)[0];

    public short ReadShort() => BinaryPrimitives.ReadInt16BigEndian(Take(2));

    public int ReadUnsignedShort() => BinaryPrimitives.ReadUInt16BigEndian(Take(2));

    public int ReadInt() => BinaryPrimitives.ReadInt32BigEndian(Take(4));

    public int ReadInt32() => ReadInt();

    public long ReadLong() => BinaryPrimitives.ReadInt64BigEndian(Take(8));

    public long ReadInt64() => ReadLong();

    public float ReadFloat() => BitConverter.Int32BitsToSingle(ReadInt());

    public char ReadChar() => (char)BinaryPrimitives.ReadUInt16BigEndian(Take(2));

    public double ReadDouble() => BitConverter.Int64BitsToDouble(ReadLong());

    public ReadOnlySpan<byte> ReadBytes(int count) => Take(count);

    public string ReadString()
    {
        var length = ReadUnsignedShort();

        return JavaModifiedUtf8.Decode(Take(length));
    }

    public void Skip(int count) => Take(count);
}
