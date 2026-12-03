using System;
using System.Buffers.Binary;
using System.IO;

namespace YPool.Client.Audio;

/// <summary>
/// Decodes RIFF WAVE files with PCM samples (8-bit unsigned or 16-bit little-endian). A multi-channel file plays its
/// first channel.
/// </summary>
public static class WavDecoder
{
    private const int PcmFormat = 1;

    public static SoundClip Decode(ReadOnlySpan<byte> data)
    {
        if (data.Length < 12 || !data[..4].SequenceEqual("RIFF"u8) || !data[8..12].SequenceEqual("WAVE"u8))
        {
            throw new InvalidDataException("not a WAV file");
        }

        var channels = 0;
        var rate = 0;
        var bits = 0;
        var position = 12;

        while (position + 8 <= data.Length)
        {
            var id = data.Slice(position, 4);
            var size = BinaryPrimitives.ReadInt32LittleEndian(data[(position + 4)..]);
            var body = data.Slice(position + 8, Math.Min(Math.Max(size, 0), data.Length - position - 8));

            if (id.SequenceEqual("fmt "u8))
            {
                if (body.Length < 16 || BinaryPrimitives.ReadInt16LittleEndian(body) != PcmFormat)
                {
                    throw new InvalidDataException("not a PCM WAV file");
                }

                channels = BinaryPrimitives.ReadInt16LittleEndian(body[2..]);
                rate = BinaryPrimitives.ReadInt32LittleEndian(body[4..]);
                bits = BinaryPrimitives.ReadInt16LittleEndian(body[14..]);
            }
            else if (id.SequenceEqual("data"u8))
            {
                return Samples(body, channels, rate, bits);
            }

            // Chunks are padded to an even size.
            position += 8 + size + (size & 1);
        }

        throw new InvalidDataException("WAV file without samples");
    }

    private static SoundClip Samples(ReadOnlySpan<byte> body, int channels, int rate, int bits)
    {
        if (channels <= 0 || rate <= 0)
        {
            throw new InvalidDataException("WAV samples before their format");
        }

        var frame = channels * bits / 8;
        var samples = new short[body.Length / frame];

        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = bits switch
            {
                16 => BinaryPrimitives.ReadInt16LittleEndian(body[(i * frame)..]),
                8 => (short)((body[i * frame] - 128) << 8),
                _ => throw new InvalidDataException($"unsupported WAV sample size {bits}"),
            };
        }

        return new SoundClip(samples, rate);
    }
}
