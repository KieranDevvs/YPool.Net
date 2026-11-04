using System;
using YPool.Common.Java;
using Xunit;

namespace YPool.Common.Tests;

/// <summary>Java <c>writeUTF</c>/<c>readUTF</c> encodings, on both the all-ASCII fast path and the general one.</summary>
public sealed class ModifiedUtf8Tests
{
    [Theory]
    [InlineData("", "")]
    [InlineData("cue_ball_kate", "63 75 65 5F 62 61 6C 6C 5F 6B 61 74 65")]
    [InlineData("a\0b", "61 C0 80 62")]
    [InlineData("é", "C3 A9")]
    [InlineData("߿", "DF BF")]
    [InlineData("€", "E2 82 AC")]
    [InlineData("x😀", "78 ED A0 BD ED B8 80")]
    public void EncodesLikeJava(string text, string hex)
    {
        var expected = hex.Length == 0 ? [] : Convert.FromHexString(hex.Replace(" ", ""));
        var encoded = new byte[ModifiedUtf8.GetByteCount(text)];

        Assert.Equal(encoded.Length, ModifiedUtf8.Encode(text, encoded));
        Assert.Equal(expected, encoded);
        Assert.Equal(text, ModifiedUtf8.Decode(expected));
    }

    [Fact]
    public void DecodesAPlainZeroByteAsZero()
    {
        // readUTF accepts a bare 0x00 (writeUTF never writes one).
        Assert.Equal("a\0", ModifiedUtf8.Decode([0x61, 0x00]));
    }

    [Theory]
    [InlineData("C3")]
    [InlineData("61 C3 41")]
    [InlineData("E2 82")]
    [InlineData("80")]
    [InlineData("F0 9F 98 80")]
    public void RejectsMalformedInput(string hex)
    {
        Assert.Throws<FormatException>(() => ModifiedUtf8.Decode(Convert.FromHexString(hex.Replace(" ", ""))));
    }
}
