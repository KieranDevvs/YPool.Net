namespace YPool.Server.Tests;

/// <summary>
/// Reads the big-endian fields of frames for <see cref="LegacyFrameCodec"/>, from one buffer or from several. A read
/// that fails (too few bytes) may leave the cursor anywhere: the parser goes back to the frame's start.
/// </summary>
internal interface ILegacyFrameCursor
{
    /// <summary>The bytes read so far.</summary>
    long Consumed { get; }

    /// <summary>The bytes left.</summary>
    long Remaining { get; }

    /// <summary>The next byte; there is at least one left.</summary>
    byte ReadByte();

    bool TryReadInt(out int value);

    /// <summary>An unsigned 16-bit field.</summary>
    bool TryReadShort(out int value);

    /// <summary>The next unsigned 16-bit field, without reading it.</summary>
    bool TryPeekShort(out int value);

    void Skip(int count);

    /// <summary>A copy of the next <paramref name="length"/> bytes; there are that many left.</summary>
    byte[] ReadBytes(int length);

    /// <summary>The next <paramref name="length"/> bytes as wire text; there are that many left.</summary>
    string ReadText(int length);
}
