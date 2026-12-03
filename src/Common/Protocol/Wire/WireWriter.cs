using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;

namespace YPool.Common.Protocol.Wire;

/// <summary>
/// Writes the game protocol's encoding (read by <see cref="WireReader"/>):
/// <list type="bullet">
/// <item>bytes and booleans as one byte;</item>
/// <item>the compact integers (<see cref="WriteShort"/>, <see cref="WriteInt"/>, <see cref="WriteLong"/>) zig-zag
/// encoded (so small negative numbers stay small) as LEB128 variable-length integers: 7 bits a byte, the high bit set
/// on all but the last. A value under 64 in magnitude takes one byte, a 16.16 table coordinate at most four;</item>
/// <item>the fixed-width ones (<see cref="WriteInt32"/>, <see cref="WriteInt64"/>, <see cref="WriteFloat"/>)
/// little-endian;</item>
/// <item>text as its byte count (a variable-length integer) then <see cref="WireUtf8"/>.</item>
/// </list>
/// A writer is reused by clearing it; it is not thread-safe.
/// </summary>
public sealed class WireWriter : IWireWriter, IBufferWriter<byte>
{
    /// <summary>The most bytes one string may take.</summary>
    public const int MaxStringBytes = 0xFFFF;

    private byte[] _buffer;
    private int _length;

    public WireWriter(int capacity = 64) => _buffer = new byte[Math.Max(capacity, 16)];

    public int Length => _length;

    /// <summary>How many bytes fit before the writer grows.</summary>
    public int Capacity => _buffer.Length;

    public ReadOnlySpan<byte> WrittenSpan => _buffer.AsSpan(0, _length);

    /// <summary>The bytes written so far. Valid until the next write or <see cref="Clear"/>.</summary>
    public ReadOnlyMemory<byte> WrittenMemory => _buffer.AsMemory(0, _length);

    public byte[] ToArray() => WrittenSpan.ToArray();

    public void Clear() => _length = 0;

    /// <summary>Drops everything after the first <paramref name="length"/> bytes.</summary>
    public void Truncate(int length) => _length = Math.Clamp(length, 0, _length);

    /// <summary>Room for <paramref name="count"/> more bytes at <see cref="Length"/> (not yet counted as written).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Ensure(int count)
    {
        if (_buffer.Length - _length < count)
        {
            Grow(count);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Grow(int count) => Array.Resize(ref _buffer, Math.Max(_buffer.Length * 2, _length + count));

    public void WriteBoolean(bool value)
    {
        Ensure(1);
        _buffer[_length++] = value ? (byte)1 : (byte)0;
    }

    public void WriteByte(int value)
    {
        Ensure(1);
        _buffer[_length++] = (byte)value;
    }

    public void WriteShort(int value) => WriteVarUInt(ZigZag((short)value));

    public void WriteInt(int value) => WriteVarUInt(ZigZag(value));

    public void WriteLong(long value) => WriteVarUInt64((ulong)((value << 1) ^ (value >> 63)));

    public void WriteInt32(int value)
    {
        Ensure(4);
        BinaryPrimitives.WriteInt32LittleEndian(_buffer.AsSpan(_length), value);
        _length += 4;
    }

    public void WriteInt64(long value)
    {
        Ensure(8);
        BinaryPrimitives.WriteInt64LittleEndian(_buffer.AsSpan(_length), value);
        _length += 8;
    }

    public void WriteFloat(float value) => WriteInt32(FloatBits(value));

    public void Write(ReadOnlySpan<byte> bytes)
    {
        Ensure(bytes.Length);
        bytes.CopyTo(_buffer.AsSpan(_length));
        _length += bytes.Length;
    }

    /// <summary>An unsigned variable-length integer: 1 byte under 128, at most 5.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteVarUInt(uint value)
    {
        Ensure(5);
        var buffer = _buffer;
        var position = _length;

        while (value >= 0x80)
        {
            buffer[position++] = (byte)(value | 0x80);
            value >>= 7;
        }

        buffer[position++] = (byte)value;
        _length = position;
    }

    public void WriteVarUInt64(ulong value)
    {
        Ensure(10);
        var buffer = _buffer;
        var position = _length;

        while (value >= 0x80)
        {
            buffer[position++] = (byte)(value | 0x80);
            value >>= 7;
        }

        buffer[position++] = (byte)value;
        _length = position;
    }

    /// <summary>A count or index that can't be negative (written as an unsigned variable-length integer).</summary>
    public void WriteCount(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        WriteVarUInt((uint)value);
    }

    public void WriteString(string value)
    {
        var count = WireUtf8.GetByteCount(value);

        if (count > MaxStringBytes)
        {
            throw new FormatException($"encoded string too long: {count} bytes");
        }

        WriteVarUInt((uint)count);
        Ensure(count);
        WireUtf8.Encode(value, _buffer.AsSpan(_length, count));
        _length += count;
    }

    // ---- IBufferWriter ----

    public void Advance(int count) => _length += count;

    public Memory<byte> GetMemory(int sizeHint = 0)
    {
        Ensure(Math.Max(sizeHint, 1));

        return _buffer.AsMemory(_length);
    }

    public Span<byte> GetSpan(int sizeHint = 0)
    {
        Ensure(Math.Max(sizeHint, 1));

        return _buffer.AsSpan(_length);
    }

    /// <summary>The bytes written so far, writable in place. Valid until the next write or <see cref="Clear"/>.</summary>
    public Memory<byte> WrittenWritableMemory => _buffer.AsMemory(0, _length);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint ZigZag(int value) => (uint)((value << 1) ^ (value >> 31));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int UnZigZag(uint value) => (int)(value >> 1) ^ -(int)(value & 1);

    /// <summary>How many bytes <see cref="WriteVarUInt"/> takes for <paramref name="value"/>.</summary>
    public static int VarUIntLength(uint value) => value < 1u << 7 ? 1 : value < 1u << 14 ? 2 : value < 1u << 21 ? 3 : value < 1u << 28 ? 4 : 5;

    /// <summary>A float's bits as the wire carries them: the raw bits, except that every NaN is 0x7fc00000.</summary>
    public static int FloatBits(float value) => float.IsNaN(value) ? 0x7fc00000 : BitConverter.SingleToInt32Bits(value);
}
