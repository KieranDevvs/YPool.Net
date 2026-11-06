using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using YPool.Common.Protocol;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Tests;

/// <summary>Minimal legacy-protocol client: handshake, keystreams, frame parsing.</summary>
internal sealed class LegacyClient : IAsyncDisposable
{
    private readonly TcpClient _tcp = new();
    private NetworkStream _stream = null!;
    private Keystream _encoder = null!;
    private Keystream _decoder = null!;
    private readonly List<byte> _pending = [];
    private readonly Queue<YahooFrame> _frames = new();

    public async Task ConnectAsync(int port)
    {
        await _tcp.ConnectAsync("127.0.0.1", port);
        _stream = _tcp.GetStream();

        var hello = new byte[6];
        await _stream.ReadExactlyAsync(hello);
        Assert.Equal("YAHOO!"u8.ToArray(), hello);

        await _stream.WriteAsync(new[] { (byte)'Y' });

        var keys = new byte[8];
        await _stream.ReadExactlyAsync(keys);
        _encoder = new Keystream(BinaryPrimitives.ReadInt32BigEndian(keys));
        _decoder = new Keystream(BinaryPrimitives.ReadInt32BigEndian(keys.AsSpan(4)));
    }

    public async Task SendAsync(Action<JavaDataWriter> write)
    {
        var writer = new JavaDataWriter();
        write(writer);
        var bytes = writer.ToArray();
        _encoder.Apply(bytes);
        await _stream.WriteAsync(bytes);
    }

    public Task OpenAsync(string room) => SendAsync(writer => YahooFrameCodec.WriteOpen(writer, room));

    public Task DataAsync(int port, Action<JavaDataWriter> payload)
    {
        var payloadWriter = new JavaDataWriter();
        payload(payloadWriter);

        return SendAsync(writer => YahooFrameCodec.WriteData(writer, port, payloadWriter.WrittenSpan));
    }

    public async Task<YahooFrame> NextAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var buffer = new byte[4096];

        while (_frames.Count == 0)
        {
            var count = await _stream.ReadAsync(buffer, timeout.Token);

            if (count == 0)
            {
                throw new EndOfStreamException();
            }

            _decoder.Apply(buffer.AsSpan(0, count));
            _pending.AddRange(buffer.AsSpan(0, count).ToArray());
            var frames = new List<YahooFrame>();
            var used = YahooFrameCodec.Parse(_pending.ToArray(), FrameDirection.ServerToClient, frames);
            _pending.RemoveRange(0, used);

            foreach (var frame in frames)
            {
                _frames.Enqueue(frame);
            }
        }

        return _frames.Dequeue();
    }

    public async Task<YahooFrame> NextAsync(Func<YahooFrame, bool> match)
    {
        while (true)
        {
            var frame = await NextAsync();

            if (match(frame))
            {
                return frame;
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        _tcp.Dispose();
        await Task.CompletedTask;
    }
}
