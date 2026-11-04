using System.IO;

namespace YPool.Client.Audio;

/// <summary>Decodes Sun <c>.au</c> files (the applet's sounds: 8-bit µ-law, mono).</summary>
public static class AuDecoder
{
    /// <summary>ITU-T G.711 µ-law expansion, as the original's sound engine did it.</summary>
    public static short MuLawToLinear(byte encoded)
    {
        var inverted = ~encoded & 0xff;
        var sign = inverted & 0x80;
        var exponent = (inverted >> 4) & 0x07;
        var mantissa = inverted & 0x0f;
        var sample = ((mantissa << 3) + 0x84) << exponent;
        sample -= 0x84;

        return (short)(sign != 0 ? -sample : sample);
    }

    public static SoundClip Decode(byte[] data)
    {
        if (data.Length < 24 || data[0] != '.' || data[1] != 's' || data[2] != 'n' || data[3] != 'd')
        {
            throw new InvalidDataException("not an .au file");
        }

        var offset = BigEndian(data, 4);
        var size = BigEndian(data, 8);
        var encoding = BigEndian(data, 12);
        var rate = BigEndian(data, 16);
        var channels = BigEndian(data, 20);

        if (size < 0 || offset + size > data.Length)
        {
            size = data.Length - offset;
        }

        short[] samples;

        switch (encoding)
        {
            case 1: // 8-bit µ-law
                samples = new short[size / channels];

                for (var i = 0; i < samples.Length; i++)
                {
                    samples[i] = MuLawToLinear(data[offset + i * channels]);
                }

                break;
            case 2: // 8-bit linear
                samples = new short[size / channels];

                for (var i = 0; i < samples.Length; i++)
                {
                    samples[i] = (short)((sbyte)data[offset + i * channels] << 8);
                }

                break;
            case 3: // 16-bit linear, big-endian
                samples = new short[size / 2 / channels];

                for (var i = 0; i < samples.Length; i++)
                {
                    samples[i] = (short)(data[offset + i * 2 * channels] << 8 | data[offset + i * 2 * channels + 1]);
                }

                break;
            default:
                throw new InvalidDataException($"unsupported .au encoding {encoding}");
        }

        return new SoundClip(samples, rate);
    }

    private static int BigEndian(byte[] data, int offset) => data[offset] << 24 | data[offset + 1] << 16 | data[offset + 2] << 8 | data[offset + 3];
}
