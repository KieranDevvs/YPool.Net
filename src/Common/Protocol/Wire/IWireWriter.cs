using System;

namespace YPool.Common.Protocol.Wire;

/// <summary>
/// Writes values one after another for an <see cref="IWireReader"/> to read back in the same order. What a value
/// costs is the encoding's business: <see cref="WireWriter"/> (the game protocol) writes the compact methods as
/// variable-length integers, <see cref="JavaDataWriter"/> (the original's <c>DataOutputStream</c> layout, kept for
/// stored data and the Java baselines) writes everything at its full width, big-endian.
/// </summary>
public interface IWireWriter
{
    void WriteBoolean(bool value);

    /// <summary>The low 8 bits, as one byte.</summary>
    void WriteByte(int value);

    /// <summary>The low 16 bits, as a signed value (compact in the game protocol).</summary>
    void WriteShort(int value);

    /// <summary>A signed 32-bit value (compact in the game protocol: small magnitudes take fewer bytes).</summary>
    void WriteInt(int value);

    /// <summary>A 32-bit value at its full width: for values with no small magnitude to exploit (bit patterns, seeds).</summary>
    void WriteInt32(int value);

    /// <summary>A signed 64-bit value (compact in the game protocol).</summary>
    void WriteLong(long value);

    /// <summary>A 64-bit value at its full width.</summary>
    void WriteInt64(long value);

    /// <summary>A float's bits at full width (every NaN as 0x7fc00000).</summary>
    void WriteFloat(float value);

    /// <summary>Text of at most 65,535 encoded bytes (longer throws <see cref="FormatException"/>).</summary>
    void WriteString(string value);

    void Write(ReadOnlySpan<byte> bytes);
}
