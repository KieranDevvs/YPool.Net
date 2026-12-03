using System;
using System.Buffers.Binary;

namespace YPool.Common.Protocol.Wire;

/// <summary>
/// The original's <c>DataOutputStream</c> layout: every value at its full width, big-endian, strings in modified
/// UTF-8 (<see cref="JavaModifiedUtf8"/>). No longer the game protocol (<see cref="WireWriter"/> is); kept for data
/// stored in that layout (the database's game records) and for comparing with the Java baselines.
/// </summary>
public sealed class JavaDataWriter : IWireWriter
{
    private byte[] _buffer;
    private int _length;

    public JavaDataWriter(int capacity = 64) => _buffer = new byte[Math.Max(capacity, 16)];

    public int Length => _length;

    public ReadOnlySpan<byte> WrittenSpan => _buffer.AsSpan(0, _length);

    /// <summary>The bytes written so far, writable in place. Valid until the next write or <see cref="Clear"/>.</summary>
    public Memory<byte> WrittenMemory => _buffer.AsMemory(0, _length);

    public byte[] ToArray() => WrittenSpan.ToArray();

    public void Clear() => _length = 0;

    private Span<byte> Reserve(int count)
    {
        if (_length + count > _buffer.Length)
        {
            Array.Resize(ref _buffer, Math.Max(_buffer.Length * 2, _length + count));
        }

        var span = _buffer.AsSpan(_length, count);
        _length += count;

        return span;
    }

    public void WriteBoolean(bool value) => Reserve(1)[0] = value ? (byte)1 : (byte)0;

    public void WriteByte(int value) => Reserve(1)[0] = (byte)value;

    public void WriteShort(int value) => BinaryPrimitives.WriteInt16BigEndian(Reserve(2), (short)value);

    public void WriteInt(int value) => BinaryPrimitives.WriteInt32BigEndian(Reserve(4), value);

    public void WriteInt32(int value) => WriteInt(value);

    public void WriteLong(long value) => BinaryPrimitives.WriteInt64BigEndian(Reserve(8), value);

    public void WriteInt64(long value) => WriteLong(value);

    public void WriteFloat(float value) => WriteInt(WireWriter.FloatBits(value));

    public void WriteChar(int value) => BinaryPrimitives.WriteUInt16BigEndian(Reserve(2), (ushort)value);

    /// <summary>A double's bits (every NaN as 0x7ff8000000000000).</summary>
    public void WriteDouble(double value) => WriteLong(double.IsNaN(value) ? 0x7ff8000000000000L : BitConverter.DoubleToInt64Bits(value));

    public void Write(ReadOnlySpan<byte> bytes) => bytes.CopyTo(Reserve(bytes.Length));

    /// <summary>Unsigned 16-bit byte length, then modified UTF-8.</summary>
    public void WriteString(string value)
    {
        var count = JavaModifiedUtf8.GetByteCount(value);

        if (count > 0xFFFF)
        {
            throw new FormatException($"encoded string too long: {count} bytes");
        }

        var span = Reserve(2 + count);
        BinaryPrimitives.WriteUInt16BigEndian(span, (ushort)count);
        JavaModifiedUtf8.Encode(value, span[2..]);
    }
}
