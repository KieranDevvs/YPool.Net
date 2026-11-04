using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Xunit;
using YPool.Common.Protocol;
using YPool.Common.Protocol.Wire;
using static YPool.Common.Tests.TestData;

namespace YPool.Common.Tests;

/// <summary>
/// Decodes the reference session captured from the original client/server (baselines/protocol/*.ycap) with
/// the C# handshake, keystream and frame codec, and compares it frame-by-frame with the independent
/// Python decoder's output (*.frames.txt).
/// </summary>
public class ProtocolCaptureTests
{
    private const string Session = "pool_session_20261025_001243";

    private static Dictionary<int, (List<byte> Up, List<byte> Down)> LoadCapture()
    {
        var conns = new Dictionary<int, (List<byte>, List<byte>)>();

        foreach (var line in ReadLines(PathOf("protocol", Session + ".ycap")))
        {
            var parts = line.Split(' ');

            if (parts.Length != 4 || (parts[1] != "C>S" && parts[1] != "S>C"))
            {
                continue;
            }

            var id = int.Parse(parts[0], CultureInfo.InvariantCulture);

            if (!conns.TryGetValue(id, out var buffers))
            {
                conns[id] = buffers = ([], []);
            }

            (parts[1] == "C>S" ? buffers.Item1 : buffers.Item2).AddRange(Convert.FromHexString(parts[3]));
        }

        return conns;
    }

    [Fact]
    public void ReferenceSessionDecodesExactlyLikeThePythonDecoder()
    {
        var actual = new List<string>();

        foreach (var (id, (up, down)) in LoadCapture().OrderBy(pair => pair.Key))
        {
            byte[] s2c = [.. down];
            byte[] c2s = [.. up];
            Assert.True(s2c.AsSpan(0, 6).SequenceEqual(YahooFrameCodec.ServerHello));
            Assert.Equal(YahooFrameCodec.ClientHello, c2s[0]);
            var clientKey = BinaryPrimitives.ReadInt32BigEndian(s2c.AsSpan(6));
            var serverKey = BinaryPrimitives.ReadInt32BigEndian(s2c.AsSpan(10));
            actual.Add($"keys {id} {clientKey} {serverKey}");

            foreach (var (dir, data, key) in new[] { (FrameDirection.ClientToServer, c2s[1..], clientKey), (FrameDirection.ServerToClient, s2c[14..], serverKey) })
            {
                new Keystream(key).Apply(data);
                var frames = new List<YahooFrame>();
                var consumed = YahooFrameCodec.Parse(data, dir, frames);
                Assert.Equal(data.Length, consumed);
                var tag = dir == FrameDirection.ClientToServer ? "C>S" : "S>C";

                foreach (var frame in frames)
                {
                    actual.Add($"{id} {tag} {frame} {(frame.Payload.IsEmpty ? "-" : Convert.ToHexStringLower(frame.Payload.Span))}");
                }
            }
        }

        var expected = ReadLines(PathOf("protocol", Session + ".frames.txt")).Where(line => !line.StartsWith('#')).ToArray();
        Assert.Equal(expected.Length, actual.Count);

        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i], actual[i]);
        }
    }

    [Theory]
    [InlineData("63000400000021", 33)] // original server: stray short 4 before the port
    [InlineData("6300000021", 33)]     // C# server
    [InlineData("630000ffff", 65535)]
    public void ServerCloseFrameIsReadInBothForms(string hex, int port)
    {
        var frames = new List<YahooFrame>();
        var data = Convert.FromHexString(hex);
        Assert.Equal(data.Length, YahooFrameCodec.Parse(data, FrameDirection.ServerToClient, frames));
        Assert.Equal((FrameKind.Close, port), (frames.Single().Kind, frames.Single().Port));
    }

    [Fact]
    public void KeystreamRoundTripsAndIsChunkIndependent()
    {
        var plain = Enumerable.Range(0, 300).Select(index => (byte)(index * 7)).ToArray();
        var whole = (byte[])plain.Clone();
        new Keystream(94).Apply(whole);

        var chunked = (byte[])plain.Clone();
        var keystream = new Keystream(94);
        keystream.Apply(chunked.AsSpan(0, 1));
        keystream.Apply(chunked.AsSpan(1, 150));
        keystream.Apply(chunked.AsSpan(151));
        Assert.Equal(whole, chunked);

        new Keystream(94).Apply(whole);
        Assert.Equal(plain, whole);
    }

    [Fact]
    public void PartialFramesAreLeftUnconsumed()
    {
        var writer = new WireWriter();
        YahooFrameCodec.WriteOpen(writer, "beginner_lounge");
        YahooFrameCodec.WriteData(writer, 33, [1, 2, 3, 4]);
        var bytes = writer.ToArray();

        for (var cut = 0; cut < bytes.Length; cut++)
        {
            var frames = new List<YahooFrame>();
            var consumed = YahooFrameCodec.Parse(bytes.AsSpan(0, cut), FrameDirection.ClientToServer, frames);
            var openLength = 1 + 2 + "beginner_lounge".Length;
            Assert.Equal(cut >= openLength ? openLength : 0, consumed);
        }

        var all = new List<YahooFrame>();
        Assert.Equal(bytes.Length, YahooFrameCodec.Parse(bytes, FrameDirection.ClientToServer, all));
        Assert.Equal(2, all.Count);
        Assert.Equal("open 'beginner_lounge'", all[0].ToString());
        Assert.Equal([1, 2, 3, 4], all[1].Payload.ToArray());
    }
}
