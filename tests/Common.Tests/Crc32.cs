using System;
namespace YPool.Common.Tests;

/// <summary>CRC-32 (IEEE 802.3, reflected polynomial <c>0xEDB88320</c>), as zlib and PNG use it.</summary>
internal static class Crc32
{
    private static readonly uint[] Table = Build();

    private static uint[] Build()
    {
        var table = new uint[256];

        for (uint byteValue = 0; byteValue < 256; byteValue++)
        {
            var remainder = byteValue;

            for (var k = 0; k < 8; k++)
            {
                remainder = (remainder & 1) != 0 ? 0xEDB88320u ^ (remainder >> 1) : remainder >> 1;
            }

            table[byteValue] = remainder;
        }

        return table;
    }

    public static uint Compute(ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;

        foreach (var value in data)
        {
            crc = Table[(crc ^ value) & 0xFF] ^ (crc >> 8);
        }

        return crc ^ 0xFFFFFFFFu;
    }
}
