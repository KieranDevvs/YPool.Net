using System;

namespace YPool.Common.Protocol.Wire;

/// <summary>
/// Reads back what an <see cref="IWireWriter"/> wrote, in order. Running out of bytes throws
/// <see cref="System.IO.EndOfStreamException"/>; a malformed value throws <see cref="FormatException"/>.
/// </summary>
public interface IWireReader
{
    /// <summary>The bytes left.</summary>
    int Remaining { get; }

    bool ReadBoolean();

    /// <summary>One byte, signed.</summary>
    sbyte ReadByte();

    /// <summary>One byte, 0–255.</summary>
    int ReadUnsignedByte();

    /// <summary>A value written by <see cref="IWireWriter.WriteShort"/>.</summary>
    short ReadShort();

    /// <summary>A value written by <see cref="IWireWriter.WriteInt"/>.</summary>
    int ReadInt();

    /// <summary>A value written by <see cref="IWireWriter.WriteInt32"/>.</summary>
    int ReadInt32();

    /// <summary>A value written by <see cref="IWireWriter.WriteLong"/>.</summary>
    long ReadLong();

    /// <summary>A value written by <see cref="IWireWriter.WriteInt64"/>.</summary>
    long ReadInt64();

    float ReadFloat();

    string ReadString();

    /// <summary>The next <paramref name="count"/> bytes (valid until the reader's data is reused).</summary>
    ReadOnlySpan<byte> ReadBytes(int count);

    void Skip(int count);
}
