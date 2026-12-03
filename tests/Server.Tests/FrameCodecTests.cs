using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using YPool.Common.Protocol;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Tests;

/// <summary>The game protocol's frames, however the bytes are split across reads and buffers.</summary>
public class FrameCodecTests
{
    private static readonly (int Channel, byte[] Payload)[] Frames =
    [
        (0, [1, 2, 3]),
        (34, []),
        (34, Enumerable.Range(0, 200).Select(value => (byte)value).ToArray()),
        (127, [9]),
        (128, [8, 7]),
        (70_000, Enumerable.Repeat((byte)0xAB, 20_000).ToArray()),
    ];

    private static byte[] Stream()
    {
        var writer = new WireWriter();

        foreach (var (channel, payload) in Frames)
        {
            FrameCodec.Write(writer, channel, payload);
        }

        return writer.ToArray();
    }

    [Fact]
    public void FramedLengthIsWhatWriteWrites()
    {
        foreach (var (channel, payload) in Frames)
        {
            var writer = new WireWriter();
            FrameCodec.Write(writer, channel, payload);
            Assert.Equal(FrameCodec.FramedLength(channel, payload.Length), writer.Length);
        }
    }

    [Fact]
    public void EveryPrefixOfAFrameWaitsForTheRest()
    {
        var stream = Stream();
        var first = FrameCodec.FramedLength(Frames[0].Channel, Frames[0].Payload.Length);

        for (var length = 0; length < first; length++)
        {
            Assert.False(FrameCodec.TryRead(stream.AsSpan(0, length), GameProtocol.MaxServerFrameLength, out _, out _, out _));
            var reader = new SequenceReader<byte>(new ReadOnlySequence<byte>(stream, 0, length));
            Assert.False(FrameCodec.TryRead(ref reader, GameProtocol.MaxServerFrameLength, out _, out _));
            Assert.Equal(0, reader.Consumed); // nothing consumed: the caller waits for more
        }
    }

    [Fact]
    public void FramesReadBackFromOneBuffer()
    {
        var stream = Stream();
        var read = new List<(int, byte[])>();
        var used = 0;

        while (FrameCodec.TryRead(stream.AsSpan(used), GameProtocol.MaxServerFrameLength, out var consumed, out var channel, out var payload))
        {
            read.Add((channel, payload.ToArray()));
            used += consumed;
        }

        Assert.Equal(stream.Length, used);
        AssertFrames(read);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(7)]
    [InlineData(4096)]
    public void FramesReadBackFromBuffersOfAnySize(int segment)
    {
        var stream = Stream();
        var sequence = BufferChain.Split(stream, Enumerable.Range(1, (stream.Length - 1) / segment).Select(index => index * segment));
        var reader = new SequenceReader<byte>(sequence);
        var read = new List<(int, byte[])>();

        while (FrameCodec.TryRead(ref reader, GameProtocol.MaxServerFrameLength, out var channel, out var payload))
        {
            read.Add((channel, payload.ToArray()));
        }

        Assert.Equal(stream.Length, reader.Consumed);
        AssertFrames(read);
    }

    [Fact]
    public void FramesArrivingAByteAtATimeAllCome()
    {
        // As a read loop sees them: bytes accumulate, complete frames are taken from the front.
        var stream = Stream();
        var pending = new List<byte>();
        var read = new List<(int, byte[])>();

        foreach (var value in stream)
        {
            pending.Add(value);
            var buffer = pending.ToArray();
            var used = 0;

            while (FrameCodec.TryRead(buffer.AsSpan(used), GameProtocol.MaxServerFrameLength, out var consumed, out var channel, out var payload))
            {
                read.Add((channel, payload.ToArray()));
                used += consumed;
            }

            pending.RemoveRange(0, used);
        }

        Assert.Empty(pending);
        AssertFrames(read);
    }

    [Fact]
    public void TheLimitIsKnownFromTheLength()
    {
        var writer = new WireWriter();
        FrameCodec.Write(writer, 1, new byte[100]);
        var frame = writer.ToArray();

        // 101 bytes after the length field: refused at a limit of 100, from the length alone.
        Assert.Throws<InvalidDataException>(() => FrameCodec.TryRead(frame.AsSpan(0, 1), 100, out _, out _, out _));
        Assert.True(FrameCodec.TryRead(frame, 101, out _, out _, out _));
    }

    [Theory]
    [InlineData(ControlMessageId.Open, "beginner_lounge", -1)]
    [InlineData(ControlMessageId.Opened, "café lounge", 33)]
    [InlineData(ControlMessageId.Opened, "", 0)]
    [InlineData(ControlMessageId.Close, null, 255)]
    [InlineData(ControlMessageId.Failed, "Room x does not exist", -1)]
    [InlineData(ControlMessageId.Exit, null, -1)]
    public void ControlMessagesRoundTrip(ControlMessageId id, string? text, int port)
    {
        var message = new ControlMessage(id, text, port);
        var writer = new WireWriter();
        message.WriteFrame(writer);
        Assert.True(FrameCodec.TryRead(writer.WrittenSpan, GameProtocol.MaxServerFrameLength, out var consumed, out var channel, out var payload));
        Assert.Equal((writer.Length, GameProtocol.ControlChannel), (consumed, channel));
        var read = ControlMessage.Read(payload);
        Assert.Equal(message.Id, read.Id);
        Assert.Equal(id is ControlMessageId.Open or ControlMessageId.Opened or ControlMessageId.Failed ? text : null, read.Text);
        Assert.Equal(id is ControlMessageId.Opened or ControlMessageId.Close ? port : -1, read.Port);
    }

    [Theory]
    [InlineData("")]
    [InlineData("09")]
    [InlineData("0105")] // an open whose name is cut short
    [InlineData("0201")] // opened, but no port
    [InlineData("0300ff")] // close with a byte too many
    [InlineData("0580")] // exit with something after it
    public void MalformedControlMessagesAreRefused(string hex) =>
        Assert.Throws<InvalidDataException>(() => ControlMessage.Read(Convert.FromHexString(hex)));

    private static void AssertFrames(List<(int Channel, byte[] Payload)> read)
    {
        Assert.Equal(Frames.Length, read.Count);

        for (var i = 0; i < Frames.Length; i++)
        {
            Assert.Equal(Frames[i].Channel, read[i].Channel);
            Assert.Equal(Frames[i].Payload, read[i].Payload);
        }
    }
}
