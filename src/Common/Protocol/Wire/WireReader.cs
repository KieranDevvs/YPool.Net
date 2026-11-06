using System;
using System.Buffers.Binary;
using System.IO;
using System.Runtime.CompilerServices;

namespace YPool.Common.Protocol.Wire;

/// <summary>
/// Reads the game protocol's encoding (see <see cref="WireWriter"/>). Strict: a variable-length integer that is
/// overlong or out of range, a boolean other than 0 or 1, a short outside 16 bits, or malformed text throws
/// <see cref="FormatException"/>; running out of bytes throws <see cref="EndOfStreamException"/>.
/// </summary>
public sealed class WireReader : IWireReader
{
    private ReadOnlyMemory<byte> _data;
    private int _position;

    public WireReader(ReadOnlyMemory<byte> data) => _data = data;

    /// <summary>Starts again on other bytes (so one reader can serve many messages).</summary>
    public void Reset(ReadOnlyMemory<byte> data)
    {
        _data = data;
        _position = 0;
    }

    public int Position => _position;

    public int Remaining => _data.Length - _position;

    private ReadOnlySpan<byte> Take(int count)
    {
        if ((uint)count > (uint)Remaining)
        {
            throw count < 0 ? new FormatException($"negative length {count}") : new EndOfStreamException($"needed {count} bytes, {Remaining} remaining");
        }

        var span = _data.Span.Slice(_position, count);
        _position += count;

        return span;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private byte Next()
    {
        var span = _data.Span;

        if ((uint)_position >= (uint)span.Length)
        {
            throw new EndOfStreamException("needed 1 byte, 0 remaining");
        }

        return span[_position++];
    }

    public bool ReadBoolean() => Next() switch
    {
        0 => false,
        1 => true,
        var other => throw new FormatException($"boolean {other}"),
    };

    public sbyte ReadByte() => (sbyte)Next();

    public int ReadUnsignedByte() => Next();

    public short ReadShort()
    {
        var value = ReadInt();

        return value is >= short.MinValue and <= short.MaxValue ? (short)value : throw new FormatException($"short {value} out of range");
    }

    public int ReadInt() => WireWriter.UnZigZag(ReadVarUInt());

    public long ReadLong()
    {
        var value = ReadVarUInt64();

        return (long)(value >> 1) ^ -(long)(value & 1);
    }

    public int ReadInt32() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));

    public long ReadInt64() => BinaryPrimitives.ReadInt64LittleEndian(Take(8));

    public float ReadFloat() => BitConverter.Int32BitsToSingle(ReadInt32());

    /// <summary>An unsigned variable-length integer (at most 5 bytes, the last holding at most 4 bits).</summary>
    public uint ReadVarUInt()
    {
        uint value = 0;

        for (var shift = 0; shift < 35; shift += 7)
        {
            uint part = Next();

            if (shift == 28 && part > 0x0F)
            {
                throw new FormatException("variable-length integer overflows 32 bits");
            }

            value |= (part & 0x7F) << shift;

            if (part < 0x80)
            {
                // The shortest form only: a last byte of 0 after the first adds nothing.
                if (part == 0 && shift != 0)
                {
                    throw new FormatException("overlong variable-length integer");
                }

                return value;
            }
        }

        throw new FormatException("variable-length integer too long");
    }

    public ulong ReadVarUInt64()
    {
        ulong value = 0;

        for (var shift = 0; shift < 70; shift += 7)
        {
            ulong part = Next();

            if (shift == 63 && part > 0x01)
            {
                throw new FormatException("variable-length integer overflows 64 bits");
            }

            value |= (part & 0x7F) << shift;

            if (part < 0x80)
            {
                if (part == 0 && shift != 0)
                {
                    throw new FormatException("overlong variable-length integer");
                }

                return value;
            }
        }

        throw new FormatException("variable-length integer too long");
    }

    /// <summary>A count written by <see cref="WireWriter.WriteCount"/>, at most <paramref name="maximum"/>.</summary>
    public int ReadCount(int maximum)
    {
        var value = ReadVarUInt();

        return value <= (uint)maximum ? (int)value : throw new FormatException($"count {value} over {maximum}");
    }

    public string ReadString()
    {
        var length = ReadCount(WireWriter.MaxStringBytes);

        return WireUtf8.Decode(Take(length));
    }

    public ReadOnlySpan<byte> ReadBytes(int count) => Take(count);

    public void Skip(int count) => Take(count);

    /// <summary>Throws unless every byte has been read (a message with bytes left over is malformed).</summary>
    public void EnsureFinished()
    {
        if (Remaining != 0)
        {
            throw new FormatException($"{Remaining} unexpected bytes at the end");
        }
    }
}
