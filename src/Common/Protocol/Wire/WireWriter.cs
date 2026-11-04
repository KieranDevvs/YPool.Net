using System;
using System.Buffers.Binary;

namespace YPool.Common.Protocol.Wire;

/// <summary>Big-endian writer with the same encodings as <c>java.io.DataOutputStream</c>.</summary>
public sealed class WireWriter
{
    private byte[] _buffer;
    private int _length;

    public WireWriter(int capacity = 64) => _buffer = new byte[Math.Max(capacity, 16)];

    public int Length => _length;

    public ReadOnlySpan<byte> WrittenSpan => _buffer.AsSpan(0, _length);

    /// <summary>
    /// The bytes written so far, writable in place (for encrypting a finished batch before sending it). Valid
    /// until the next write or <see cref="Clear"/>.
    /// </summary>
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

    /// <summary>Writes the low 8 bits, like Java <c>writeByte(int)</c>.</summary>
    public void WriteByte(int value) => Reserve(1)[0] = (byte)value;

    /// <summary>Writes the low 16 bits, like Java <c>writeShort(int)</c>.</summary>
    public void WriteShort(int value) => BinaryPrimitives.WriteInt16BigEndian(Reserve(2), (short)value);

    public void WriteChar(int value) => BinaryPrimitives.WriteUInt16BigEndian(Reserve(2), (ushort)value);

    public void WriteInt(int value) => BinaryPrimitives.WriteInt32BigEndian(Reserve(4), value);

    public void WriteLong(long value) => BinaryPrimitives.WriteInt64BigEndian(Reserve(8), value);

    public void WriteFloat(float value) => WriteInt(FloatBits(value));

    public void WriteDouble(double value) => WriteLong(DoubleBits(value));

    public void Write(ReadOnlySpan<byte> bytes) => bytes.CopyTo(Reserve(bytes.Length));

    /// <summary>Java <c>writeUTF</c>: unsigned 16-bit byte length, then modified UTF-8.</summary>
    public void WriteString(string value)
    {
        var count = WireText.GetByteCount(value);

        if (count > 0xFFFF)
        {
            throw new FormatException($"encoded string too long: {count} bytes");
        }

        var span = Reserve(2 + count);
        BinaryPrimitives.WriteUInt16BigEndian(span, (ushort)count);
        WireText.Encode(value, span[2..]);
    }

    public void Write(IWireSerializable value) => value.Write(this);

    /// <summary>A float's bits as the wire carries them: the raw bits, except that every NaN is 0x7fc00000.</summary>
    public static int FloatBits(float value) => float.IsNaN(value) ? 0x7fc00000 : BitConverter.SingleToInt32Bits(value);

    /// <summary>A double's bits as the wire carries them: the raw bits, except that every NaN is 0x7ff8000000000000.</summary>
    public static long DoubleBits(double value) => double.IsNaN(value) ? 0x7ff8000000000000L : BitConverter.DoubleToInt64Bits(value);
}
