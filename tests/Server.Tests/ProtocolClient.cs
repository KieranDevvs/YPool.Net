using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Security;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using YPool.Common.Protocol;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Tests;

/// <summary>
/// A game protocol client with byte-level control: the handshake, raw writes, and every frame the server sends
/// (<see cref="ReceivedFrame"/>), kept in order.
/// </summary>
internal sealed class ProtocolClient : IAsyncDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    private readonly TcpClient _tcp = new() { NoDelay = true };
    private Stream _stream = null!;
    private readonly List<byte> _pending = [];
    private readonly Queue<ReceivedFrame> _frames = new();

    /// <summary>A frame from the server: its channel and payload.</summary>
    public sealed record ReceivedFrame(int Channel, byte[] Payload)
    {
        public bool IsControl => Channel == GameProtocol.ControlChannel;

        public ControlMessage Control => ControlMessage.Read(Payload);

        /// <summary>The room port of a message frame.</summary>
        public int Port => GameProtocol.PortOf(Channel);

        public override string ToString() => IsControl ? Control.ToString() : $"port {Port}: {Convert.ToHexStringLower(Payload)}";
    }

    /// <summary>Frames received but not yet taken.</summary>
    public IReadOnlyCollection<ReceivedFrame> Unread => _frames;

    /// <summary>Connects and completes the handshake (over TLS if <paramref name="tls"/> validates the certificate).</summary>
    public async Task ConnectAsync(int port, RemoteCertificateValidationCallback? tls = null)
    {
        await ConnectRawAsync(port, tls);
        await SendAsync(GameProtocol.ClientHello());
        var hello = new byte[GameProtocol.ServerHelloLength];
        await _stream.ReadExactlyAsync(hello);
        Assert.Equal(GameProtocol.ServerHello(GameProtocol.Accepted), hello);
    }

    /// <summary>Connects without the handshake.</summary>
    public async Task ConnectRawAsync(int port, RemoteCertificateValidationCallback? tls = null)
    {
        await _tcp.ConnectAsync("127.0.0.1", port);
        _stream = _tcp.GetStream();

        if (tls is not null)
        {
            var secure = new SslStream(_stream, false, tls);
            await secure.AuthenticateAsClientAsync("localhost");
            _stream = secure;
        }
    }

    public Stream Stream => _stream;

    public async Task SendAsync(ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default)
    {
        await _stream.WriteAsync(bytes, cancellationToken);
        await _stream.FlushAsync(cancellationToken);
    }

    public static byte[] Frame(int channel, ReadOnlySpan<byte> payload)
    {
        var writer = new WireWriter();
        FrameCodec.Write(writer, channel, payload);

        return writer.ToArray();
    }

    public static byte[] Control(ControlMessage message)
    {
        var writer = new WireWriter();
        message.WriteFrame(writer);

        return writer.ToArray();
    }

    public Task OpenAsync(string room) => SendAsync(Control(ControlMessage.Open(room)));

    /// <summary>Sends a room message on <paramref name="port"/>.</summary>
    public Task DataAsync(int port, ReadOnlySpan<byte> message) => SendAsync(Frame(GameProtocol.ChannelOf(port), message));

    public async Task<ReceivedFrame> NextAsync()
    {
        using var timeout = new CancellationTokenSource(Patience);
        var buffer = new byte[64 * 1024];

        while (_frames.Count == 0)
        {
            var count = await _stream.ReadAsync(buffer, timeout.Token);

            if (count == 0)
            {
                throw new EndOfStreamException();
            }

            Received(buffer.AsSpan(0, count));
        }

        return _frames.Dequeue();
    }

    public async Task<ReceivedFrame> NextAsync(Func<ReceivedFrame, bool> match)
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

    /// <summary>Reads (keeping any frames) until the server closes the connection; false if it doesn't.</summary>
    public async Task<bool> ClosedAsync(TimeSpan? within = null)
    {
        using var timeout = new CancellationTokenSource(within ?? Patience);
        var buffer = new byte[64 * 1024];

        try
        {
            while (true)
            {
                var count = await _stream.ReadAsync(buffer, timeout.Token);

                if (count == 0)
                {
                    return true;
                }

                Received(buffer.AsSpan(0, count));
            }
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (IOException)
        {
            return true;
        }
    }

    private void Received(ReadOnlySpan<byte> bytes)
    {
        _pending.AddRange(bytes.ToArray());
        var data = _pending.ToArray();
        var used = 0;

        while (FrameCodec.TryRead(data.AsSpan(used), GameProtocol.MaxServerFrameLength, out var consumed, out var channel, out var payload))
        {
            _frames.Enqueue(new ReceivedFrame(channel, payload.ToArray()));
            used += consumed;
        }

        _pending.RemoveRange(0, used);
    }

    /// <summary>Everything received so far that hasn't been taken, as text (for failure messages).</summary>
    public string Describe() => string.Join("\n", _frames.Select(frame => frame.ToString()));

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_stream is { } stream)
            {
                await stream.DisposeAsync();
            }
        }
        catch (IOException)
        {
        }

        _tcp.Dispose();
    }
}
