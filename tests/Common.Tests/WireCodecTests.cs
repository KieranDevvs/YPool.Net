using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Tests;

/// <summary>The game protocol's encoding (<see cref="WireWriter"/>, <see cref="WireReader"/>, <see cref="WireUtf8"/>).</summary>
public class WireCodecTests
{
    private static byte[] Bytes(Action<WireWriter> write)
    {
        var writer = new WireWriter(1);
        write(writer);

        return writer.ToArray();
    }

    private static WireReader Reader(params byte[] bytes) => new(bytes);

    [Theory]
    [InlineData(0, "00")]
    [InlineData(-1, "01")]
    [InlineData(1, "02")]
    [InlineData(63, "7e")]
    [InlineData(-64, "7f")]
    [InlineData(64, "8001")]
    [InlineData(-65, "8101")]
    [InlineData(8191, "fe7f")]
    [InlineData(8192, "808001")]
    [InlineData(int.MaxValue, "feffffff0f")]
    [InlineData(int.MinValue, "ffffffff0f")]
    public void IntsAreZigZagVarints(int value, string hex)
    {
        var bytes = Bytes(writer => writer.WriteInt(value));
        Assert.Equal(hex, Convert.ToHexStringLower(bytes));
        var reader = new WireReader(bytes);
        Assert.Equal(value, reader.ReadInt());
        Assert.Equal(0, reader.Remaining);
    }

    [Fact]
    public void EveryIntRoundTripsAtTheLengthItShould()
    {
        var random = new Random(1);

        for (var i = 0; i < 200_000; i++)
        {
            var value = (i % 4) switch
            {
                0 => random.Next(int.MinValue, int.MaxValue),
                1 => random.Next(-300, 300),
                2 => random.Next() >> random.Next(31),
                _ => -(random.Next() >> random.Next(31)),
            };
            var bytes = Bytes(writer => writer.WriteInt(value));
            Assert.Equal(WireWriter.VarUIntLength(WireWriter.ZigZag(value)), bytes.Length);
            Assert.Equal(value, new WireReader(bytes).ReadInt());
        }
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(long.MaxValue)]
    [InlineData(long.MinValue)]
    [InlineData(0x0000_0110_F1E7_4C51L)]
    [InlineData(-4_000_000_000L)]
    public void LongsRoundTrip(long value)
    {
        var bytes = Bytes(writer => writer.WriteLong(value));
        Assert.InRange(bytes.Length, 1, 10);
        Assert.Equal(value, new WireReader(bytes).ReadLong());
        Assert.Equal(value, new WireReader(Bytes(writer => writer.WriteInt64(value))).ReadInt64());
        Assert.Equal(8, Bytes(writer => writer.WriteInt64(value)).Length);
    }

    [Theory]
    [InlineData(short.MinValue)]
    [InlineData(short.MaxValue)]
    [InlineData(-1)]
    [InlineData(0)]
    public void ShortsRoundTrip(short value) => Assert.Equal(value, new WireReader(Bytes(writer => writer.WriteShort(value))).ReadShort());

    [Fact]
    public void ShortsKeepTheLowSixteenBitsAsTheOriginalDid() =>
        Assert.Equal(unchecked((short)0x12345), new WireReader(Bytes(writer => writer.WriteShort(0x12345))).ReadShort());

    [Fact]
    public void FixedWidthValuesAreLittleEndian()
    {
        Assert.Equal("78563412", Convert.ToHexStringLower(Bytes(writer => writer.WriteInt32(0x12345678))));
        Assert.Equal("0807060504030201", Convert.ToHexStringLower(Bytes(writer => writer.WriteInt64(0x0102030405060708))));
        Assert.Equal(-7, new WireReader(Bytes(writer => writer.WriteInt32(-7))).ReadInt32());
        Assert.Equal(0x7fc00000, BitConverter.SingleToInt32Bits(new WireReader(Bytes(writer => writer.WriteFloat(float.NaN))).ReadFloat()));
        Assert.Equal(1.5f, new WireReader(Bytes(writer => writer.WriteFloat(1.5f))).ReadFloat());
    }

    [Theory]
    [InlineData("8000")] // overlong 0
    [InlineData("ff00")] // overlong 127
    [InlineData("ffffffff1f")] // a fifth byte with more than 4 bits
    [InlineData("ffffffff8f01")] // six bytes
    public void MalformedVarintsAreRefused(string hex) => Assert.Throws<FormatException>(() => new WireReader(Convert.FromHexString(hex)).ReadInt());

    [Theory]
    [InlineData("")]
    [InlineData("80")]
    [InlineData("ffff")]
    public void TruncatedVarintsRunOut(string hex) => Assert.Throws<EndOfStreamException>(() => new WireReader(Convert.FromHexString(hex)).ReadInt());

    [Fact]
    public void LongVarintsAreCheckedToo()
    {
        Assert.Throws<FormatException>(() => Reader(0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0x02).ReadLong());
        Assert.Throws<FormatException>(() => Reader(0x80, 0x00).ReadLong());
        Assert.Equal(long.MinValue, Reader(0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0x01).ReadLong());
    }

    [Fact]
    public void BooleansAreZeroOrOne()
    {
        Assert.False(Reader(0).ReadBoolean());
        Assert.True(Reader(1).ReadBoolean());
        Assert.Throws<FormatException>(() => Reader(2).ReadBoolean());
        Assert.Throws<EndOfStreamException>(() => Reader().ReadBoolean());
    }

    [Fact]
    public void ShortsOutOfRangeAreRefused() =>
        Assert.Throws<FormatException>(() => new WireReader(Bytes(writer => writer.WriteInt(40_000))).ReadShort());

    [Fact]
    public void BytesAreSignedOrUnsignedAsAsked()
    {
        var bytes = Bytes(writer => writer.WriteByte(0x1FF));
        Assert.Equal("ff", Convert.ToHexStringLower(bytes));
        Assert.Equal(-1, new WireReader(bytes).ReadByte());
        Assert.Equal(255, new WireReader(bytes).ReadUnsignedByte());
    }

    [Fact]
    public void CountsAreBounded()
    {
        var bytes = Bytes(writer => writer.WriteCount(300));
        Assert.Equal(300, new WireReader(bytes).ReadCount(300));
        Assert.Throws<FormatException>(() => new WireReader(bytes).ReadCount(299));
        Assert.Throws<ArgumentOutOfRangeException>(() => Bytes(writer => writer.WriteCount(-1)));
    }

    public static TheoryData<string> Texts() => new()
    {
        "",
        "plain ascii",
        "\0",
        "nul\0inside",
        "café",
        "中文",
        "🎱 8-ball",
        "lone high \ud800",
        "lone low \udc00 here",
        "\udbff",
        "\udc00\ud800", // a low then a high: two lone halves, not a pair
        "\ud800🎱", // a lone high, then a pair
        "🎱\udc00", // a pair, then a lone low
        "￿￾﻿",
        "\u007f\u0080߿ࠀ",
        new string('é', 2_000), // longer than the stack buffer
        $"{new string('x', 30_000)}\ud800",
    };

    [Theory]
    [MemberData(nameof(Texts))]
    public void TextRoundTripsExactly(string text)
    {
        var bytes = Bytes(writer => writer.WriteString(text));
        var reader = new WireReader(bytes);
        Assert.Equal(text, reader.ReadString());
        Assert.Equal(0, reader.Remaining);
        Assert.Equal(WireUtf8.GetByteCount(text), bytes.Length - WireWriter.VarUIntLength((uint)WireUtf8.GetByteCount(text)));
    }

    [Fact]
    public void WellFormedTextIsPlainUtf8()
    {
        foreach (var text in new[] { "café", "🎱", "nul\0", "中" })
        {
            var bytes = Bytes(writer => writer.WriteString(text));
            Assert.Equal(Encoding.UTF8.GetBytes(text), bytes[1..]);
        }
    }

    [Fact]
    public void LoneSurrogatesGetTheirOwnThreeBytes()
    {
        Assert.Equal("03eda080", Convert.ToHexStringLower(Bytes(writer => writer.WriteString("\ud800"))));
        Assert.Equal("03edb080", Convert.ToHexStringLower(Bytes(writer => writer.WriteString("\udc00"))));
    }

    [Fact]
    public void RandomTextRoundTrips()
    {
        var random = new Random(7);

        for (var i = 0; i < 20_000; i++)
        {
            var characters = new char[random.Next(0, 40)];

            for (var j = 0; j < characters.Length; j++)
            {
                characters[j] = (random.Next(4)) switch
                {
                    0 => (char)random.Next(0, 0x80),
                    1 => (char)random.Next(0xD800, 0xE000), // surrogates, paired or not
                    2 => (char)random.Next(0x80, 0x800),
                    _ => (char)random.Next(0, 0x10000),
                };
            }

            var text = new string(characters);
            Assert.Equal(text, new WireReader(Bytes(writer => writer.WriteString(text))).ReadString());
        }
    }

    [Fact]
    public void RandomBytesEitherDecodeCanonicallyOrAreRefused()
    {
        var random = new Random(11);

        for (var i = 0; i < 50_000; i++)
        {
            var body = new byte[random.Next(0, 12)];
            random.NextBytes(body);

            // Bias towards the interesting lead bytes.
            if (body.Length > 0 && random.Next(3) == 0)
            {
                body[0] = 0xED;
            }

            string text;

            try
            {
                text = WireUtf8.Decode(body);
            }
            catch (FormatException)
            {
                continue;
            }

            var again = new byte[WireUtf8.GetByteCount(text)];
            WireUtf8.Encode(text, again);
            Assert.Equal(body, again);
        }
    }

    [Theory]
    [InlineData("c328")] // a lead byte without its continuation
    [InlineData("c080")] // overlong U+0000
    [InlineData("e080af")] // overlong '/'
    [InlineData("eda080edb080")] // a surrogate pair as two 3-byte halves
    [InlineData("e4b8")] // truncated
    [InlineData("f4908080")] // beyond U+10FFFF
    [InlineData("f888808080")] // five bytes
    [InlineData("ff")]
    [InlineData("80")]
    [InlineData("eda0")] // a truncated lone surrogate
    public void MalformedTextIsRefused(string hex) => Assert.Throws<FormatException>(() => WireUtf8.Decode(Convert.FromHexString(hex)));

    [Fact]
    public void TextIsLimitedTo65535Bytes()
    {
        var longest = new string('a', WireWriter.MaxStringBytes);
        Assert.Equal(longest, new WireReader(Bytes(writer => writer.WriteString(longest))).ReadString());
        Assert.Throws<FormatException>(() => Bytes(writer => writer.WriteString($"{longest}a")));
        Assert.Throws<FormatException>(() => Bytes(writer => writer.WriteString(new string('é', 32_768))));

        // A reader refuses a longer one before looking for its bytes.
        var tooLong = Bytes(writer => writer.WriteVarUInt(WireWriter.MaxStringBytes + 1));
        Assert.Throws<FormatException>(() => new WireReader(tooLong).ReadString());
    }

    [Fact]
    public void TruncatedTextRunsOut() =>
        Assert.Throws<EndOfStreamException>(() => new WireReader(Bytes(writer => writer.WriteString("hello")).AsMemory(0, 4)).ReadString());

    [Fact]
    public void LeftoverBytesCanBeRefused()
    {
        var reader = new WireReader(Bytes(writer =>
        {
            writer.WriteInt(5);
            writer.WriteByte(1);
        }));
        reader.ReadInt();
        Assert.Throws<FormatException>(reader.EnsureFinished);
        reader.ReadByte();
        reader.EnsureFinished();
    }

    [Fact]
    public void ReadersCanBeReused()
    {
        var reader = new WireReader(Bytes(writer => writer.WriteInt(9)));
        Assert.Equal(9, reader.ReadInt());
        reader.Reset(Bytes(writer => writer.WriteString("again")));
        Assert.Equal("again", reader.ReadString());
    }

    [Fact]
    public void WritersGrowAndClear()
    {
        var writer = new WireWriter(1);

        for (var i = 0; i < 10_000; i++)
        {
            writer.WriteInt(i);
        }

        var reader = new WireReader(writer.ToArray());
        Assert.All(Enumerable.Range(0, 10_000), value => Assert.Equal(value, reader.ReadInt()));
        writer.Clear();
        Assert.Equal(0, writer.Length);
        writer.WriteString("x");
        writer.Truncate(1);
        Assert.Equal("01", Convert.ToHexStringLower(writer.WrittenSpan));
    }

    /// <summary>Both encodings read back what they wrote, value for value, through the shared interfaces.</summary>
    [Fact]
    public void BothEncodingsRoundTripTheSameValues()
    {
        static void Write(IWireWriter output)
        {
            output.WriteBoolean(true);
            output.WriteByte(-3);
            output.WriteShort(-12345);
            output.WriteInt(int.MinValue);
            output.WriteInt32(0x7EADBEEF);
            output.WriteLong(long.MaxValue);
            output.WriteInt64(-2);
            output.WriteFloat(-0.25f);
            output.WriteString("café 🎱");
            output.Write([1, 2, 3]);
        }

        static void Check(IWireReader input)
        {
            Assert.True(input.ReadBoolean());
            Assert.Equal(-3, input.ReadByte());
            Assert.Equal(-12345, input.ReadShort());
            Assert.Equal(int.MinValue, input.ReadInt());
            Assert.Equal(0x7EADBEEF, input.ReadInt32());
            Assert.Equal(long.MaxValue, input.ReadLong());
            Assert.Equal(-2, input.ReadInt64());
            Assert.Equal(-0.25f, input.ReadFloat());
            Assert.Equal("café 🎱", input.ReadString());
            Assert.Equal([1, 2, 3], input.ReadBytes(3).ToArray());
            Assert.Equal(0, input.Remaining);
        }

        var compact = new WireWriter();
        Write(compact);
        Check(new WireReader(compact.ToArray()));

        var java = new JavaDataWriter();
        Write(java);
        Check(new JavaDataReader(java.ToArray()));
    }
}
