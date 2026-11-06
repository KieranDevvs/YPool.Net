using System;
using System.Buffers;
using System.Text;
using System.Text.Unicode;

namespace YPool.Common.Protocol.Wire;

/// <summary>
/// The game protocol's text: UTF-8, except that a lone surrogate (half of a surrogate pair, which .NET strings may
/// hold) is written as its own 3-byte sequence instead of being replaced (the "WTF-8" convention). Every string
/// therefore comes back exactly as it was sent, as it did with the original's modified UTF-8, while ordinary text
/// is plain UTF-8: supplementary characters take 4 bytes rather than 6, and U+0000 one byte rather than two.
/// <para>Decoding is strict: malformed UTF-8, overlong forms, and a surrogate pair written as two 3-byte halves
/// (which this encoder never writes) throw <see cref="FormatException"/>.</para>
/// </summary>
public static class WireUtf8
{
    /// <summary>How many bytes <paramref name="value"/> encodes to.</summary>
    public static int GetByteCount(string value) =>
        // UTF8Encoding replaces a lone surrogate with U+FFFD, which is 3 bytes: the same as its own 3-byte form.
        Ascii.IsValid(value) ? value.Length : Encoding.UTF8.GetByteCount(value);

    /// <summary>Encodes <paramref name="value"/> into <paramref name="destination"/> (sized with <see cref="GetByteCount"/>).</summary>
    public static int Encode(string value, Span<byte> destination)
    {
        ReadOnlySpan<char> source = value;
        var written = 0;

        while (true)
        {
            var status = Utf8.FromUtf16(source, destination[written..], out var charactersRead, out var bytesWritten, replaceInvalidSequences: false);
            written += bytesWritten;

            if (status == OperationStatus.Done)
            {
                return written;
            }

            if (status != OperationStatus.InvalidData)
            {
                throw new ArgumentException("destination too small", nameof(destination));
            }

            // A lone surrogate: its own 3 bytes, 1110xxxx 10xxxxxx 10xxxxxx (ED A0–BF xx).
            int surrogate = source[charactersRead];
            destination[written++] = (byte)(0xE0 | (surrogate >> 12));
            destination[written++] = (byte)(0x80 | ((surrogate >> 6) & 0x3F));
            destination[written++] = (byte)(0x80 | (surrogate & 0x3F));
            source = source[(charactersRead + 1)..];
        }
    }

    /// <summary>Decodes what <see cref="Encode"/> wrote.</summary>
    public static string Decode(ReadOnlySpan<byte> bytes)
    {
        if (Ascii.IsValid(bytes))
        {
            return Encoding.ASCII.GetString(bytes);
        }

        // Never more chars than bytes.
        char[]? rented = null;
        var buffer = bytes.Length <= 512 ? stackalloc char[bytes.Length] : (rented = ArrayPool<char>.Shared.Rent(bytes.Length));

        try
        {
            var written = 0;
            var position = 0;
            var lastWasLoneHigh = false;

            while (true)
            {
                var status = Utf8.ToUtf16(bytes[position..], buffer[written..], out var bytesRead, out var charactersWritten, replaceInvalidSequences: false,
                    isFinalBlock: true);

                if (charactersWritten > 0)
                {
                    lastWasLoneHigh = false;
                }

                position += bytesRead;
                written += charactersWritten;

                if (status == OperationStatus.Done)
                {
                    return new string(buffer[..written]);
                }

                // The only invalid UTF-8 allowed: a lone surrogate's own 3 bytes.
                if (position + 3 > bytes.Length || bytes[position] != 0xED || (bytes[position + 1] & 0xE0) != 0xA0 || (bytes[position + 2] & 0xC0) != 0x80)
                {
                    throw new FormatException($"malformed text around byte {position}");
                }

                var surrogate = (char)(0xD000 | ((bytes[position + 1] & 0x3F) << 6) | (bytes[position + 2] & 0x3F));

                // A high half followed by a low half is a pair, which has a 4-byte form of its own.
                if (lastWasLoneHigh && char.IsLowSurrogate(surrogate))
                {
                    throw new FormatException($"surrogate pair written as two halves around byte {position}");
                }

                buffer[written++] = surrogate;
                lastWasLoneHigh = char.IsHighSurrogate(surrogate);
                position += 3;
            }
        }
        finally
        {
            if (rented is not null)
            {
                ArrayPool<char>.Shared.Return(rented);
            }
        }
    }
}
