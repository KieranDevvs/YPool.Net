using System;
using System.Text;

namespace YPool.Common.Protocol.Wire;

/// <summary>
/// Java's "modified UTF-8" strings (<c>DataOutputStream.writeUTF</c>), as the original's protocol and stored data used:
/// U+0000 is encoded as C0 80 and every UTF-16 code unit (including each half of a surrogate pair)
/// is encoded separately, so supplementary characters take 6 bytes.
/// </summary>
public static class JavaModifiedUtf8
{
    public static int GetByteCount(string value)
    {
        if (IsSingleByte(value))
        {
            return value.Length;
        }

        var count = 0;

        foreach (var character in value)
        {
            count += character is >= '\u0001' and <= '\u007f' ? 1 : character <= '߿' ? 2 : 3;
        }

        return count;
    }

    public static int Encode(string value, Span<byte> destination)
    {
        if (IsSingleByte(value))
        {
            return Encoding.ASCII.GetBytes(value, destination);
        }

        var offset = 0;

        foreach (var character in value)
        {
            if (character is >= '\u0001' and <= '\u007f')
            {
                destination[offset++] = (byte)character;
            }
            else if (character <= '߿')
            {
                destination[offset++] = (byte)(0xC0 | ((character >> 6) & 0x1F));
                destination[offset++] = (byte)(0x80 | (character & 0x3F));
            }
            else
            {
                destination[offset++] = (byte)(0xE0 | ((character >> 12) & 0x0F));
                destination[offset++] = (byte)(0x80 | ((character >> 6) & 0x3F));
                destination[offset++] = (byte)(0x80 | (character & 0x3F));
            }
        }

        return offset;
    }

    /// <summary>
    /// True when every char is encoded as one byte (U+0001-U+007F). U+0000 is not: it takes two bytes (C0 80).
    /// </summary>
    private static bool IsSingleByte(string value) => !value.AsSpan().ContainsAnyExceptInRange('', '');

    /// <summary>Decodes exactly like <c>DataInputStream.readUTF</c>; malformed input throws <see cref="FormatException"/>.</summary>
    public static string Decode(ReadOnlySpan<byte> bytes)
    {
        // Every byte below 0x80 (including 0) decodes to the same char, exactly as ASCII does: the usual case
        // (names, most chat) needs no per-character loop or builder.
        if (!bytes.ContainsAnyExceptInRange((byte)0x00, (byte)0x7F))
        {
            return Encoding.ASCII.GetString(bytes);
        }

        var builder = new StringBuilder(bytes.Length);
        var position = 0;

        while (position < bytes.Length)
        {
            int firstByte = bytes[position];

            switch (firstByte >> 4)
            {
                case <= 7:
                    builder.Append((char)firstByte);
                    position++;
                    break;
                case 12 or 13:
                    if (position + 2 > bytes.Length)
                    {
                        throw new FormatException("malformed input: partial character at end");
                    }

                    int secondByte = bytes[position + 1];

                    if ((secondByte & 0xC0) != 0x80)
                    {
                        throw new FormatException($"malformed input around byte {position + 1}");
                    }

                    builder.Append((char)(((firstByte & 0x1F) << 6) | (secondByte & 0x3F)));
                    position += 2;
                    break;
                case 14:
                    if (position + 3 > bytes.Length)
                    {
                        throw new FormatException("malformed input: partial character at end");
                    }

                    int middleByte = bytes[position + 1];
                    int lastByte = bytes[position + 2];

                    if ((middleByte & 0xC0) != 0x80 || (lastByte & 0xC0) != 0x80)
                    {
                        throw new FormatException($"malformed input around byte {position + 2}");
                    }

                    builder.Append((char)(((firstByte & 0x0F) << 12) | ((middleByte & 0x3F) << 6) | (lastByte & 0x3F)));
                    position += 3;
                    break;
                default:
                    throw new FormatException($"malformed input around byte {position}");
            }
        }

        return builder.ToString();
    }
}
