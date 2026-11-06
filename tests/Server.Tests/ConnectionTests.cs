using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using YPool.Common.Protocol;
using YPool.Common.Protocol.Wire;
using YPool.Server.Net;
using YPool.Server.Rooms;

namespace YPool.Server.Tests;

/// <summary>
/// How a connection reads, writes and ends, byte for byte over loopback TCP: how frames split across reads are
/// put together, the frame size limit, what ends a connection, and dropping a client that stopped reading.
/// </summary>
[Collection(nameof(WriteTimeoutCollection))]
public sealed class ConnectionTests : IAsyncLifetime
{
    /// <summary>The longest frame a client may send (its type byte, header and payload).</summary>
    private const int FrameLimit = 16 * 1024 * 1024;

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    private readonly FakePersistence _database = new();
    private GameServerService _server = null!;

    public async Task InitializeAsync()
    {
        var options = Options.Create(new ServerOptions { Port = 0, BindAddress = "127.0.0.1" });
        _server = new GameServerService(_database, options, TimeProvider.System, NullLoggerFactory.Instance);
        await _server.StartAsync(CancellationToken.None);
    }

    public async Task DisposeAsync() => await _server.StopAsync(CancellationToken.None);

    [Fact]
    public async Task FramesSentOneByteAtATimeArePutTogether()
    {
        await using var client = await RawClient.ConnectAsync(_server.BoundPort);
        var open = Frame(writer => YahooFrameCodec.WriteOpen(writer, "beginner_lounge"));

        for (var i = 0; i < open.Length; i++)
        {
            await client.SendAsync(open.AsMemory(i, 1));
            await Task.Delay(2);
        }

        var reply = await client.NextAsync();
        Assert.Equal((FrameKind.Open, "beginner_lounge", 33), (reply.Kind, reply.Name, reply.Port));
    }

    [Fact]
    public async Task SeveralFramesInOneWriteAreAllHandled()
    {
        await using var client = await RawClient.ConnectAsync(_server.BoundPort);
        var frames = Frame(writer =>
        {
            YahooFrameCodec.WriteOpen(writer, "nowhere");
            YahooFrameCodec.WriteOpen(writer, "beginner_lounge");
            YahooFrameCodec.WriteOpen(writer, "elsewhere");
        });

        await client.SendAsync(frames);

        Assert.Equal((FrameKind.Fail, "Room nowhere does not exist"), Brief(await client.NextAsync()));
        Assert.Equal((FrameKind.Open, "beginner_lounge"), Brief(await client.NextAsync()));
        await client.NextAsync(frame => frame.Kind != FrameKind.Data);
    }

    [Fact]
    public async Task AFrameAtTheSizeLimitIsAccepted()
    {
        await using var client = await RawClient.ConnectAsync(_server.BoundPort);

        // Data for a channel that isn't open is ignored; the connection carries on.
        await client.SendAsync(LargeData(99, FrameLimit));
        await client.SendAsync(Frame(writer => YahooFrameCodec.WriteOpen(writer, "beginner_lounge")));

        Assert.Equal((FrameKind.Open, "beginner_lounge"), Brief(await client.NextAsync()));
    }

    [Fact]
    public async Task TheLimitIsPerFrame()
    {
        await using var client = await RawClient.ConnectAsync(_server.BoundPort);
        var frame = LargeData(99, FrameLimit * 3 / 5);

        await client.SendAsync(frame.Concat(frame).ToArray());
        await client.SendAsync(Frame(writer => YahooFrameCodec.WriteOpen(writer, "beginner_lounge")));

        Assert.Equal((FrameKind.Open, "beginner_lounge"), Brief(await client.NextAsync()));
    }

    [Fact]
    public async Task AFrameOverTheLimitDropsTheConnection()
    {
        await using var client = await RawClient.ConnectAsync(_server.BoundPort);

        // All but the last byte of the frame: the limit is reached before the frame is complete.
        var frame = LargeData(99, FrameLimit + 1);
        await client.SendAsync(frame.AsMemory(0, FrameLimit));

        Assert.True(await client.ClosedAsync(Patience));
    }

    [Fact]
    public async Task ExitEndsTheConnectionAndWhatFollowsIsIgnored()
    {
        await using var client = await RawClient.ConnectAsync(_server.BoundPort);

        await client.SendAsync(Frame(writer =>
        {
            YahooFrameCodec.WriteOpen(writer, "nowhere");
            writer.WriteByte((byte)FrameKind.Exit);
            YahooFrameCodec.WriteOpen(writer, "beginner_lounge");
        }));

        // The connection closes at once, so a reply to what came before may or may not get out.
        Assert.True(await client.ClosedAsync(Patience));
        Assert.DoesNotContain(client.Unread, frame => frame.Kind == FrameKind.Open);
    }

    [Fact]
    public async Task AnUnknownFrameDropsTheConnection()
    {
        await using var client = await RawClient.ConnectAsync(_server.BoundPort);

        await client.SendAsync(new byte[] { 0x7a, 1, 2, 3 });

        Assert.True(await client.ClosedAsync(Patience));
    }

    [Fact]
    public async Task AWrongHelloDropsTheConnectionBeforeTheKeys()
    {
        using var tcp = new TcpClient();
        await tcp.ConnectAsync("127.0.0.1", _server.BoundPort);
        var stream = tcp.GetStream();
        var hello = new byte[6];
        await stream.ReadExactlyAsync(hello);
        Assert.Equal(YahooFrameCodec.ServerHello, hello);

        await stream.WriteAsync(new[] { (byte)'Z' });

        Assert.Equal(0, await ReadToEndAsync(stream));
    }

    [Fact]
    public async Task ClosingBeforeTheHelloEndsTheConnection()
    {
        using (var tcp = new TcpClient())
        {
            await tcp.ConnectAsync("127.0.0.1", _server.BoundPort);
            var hello = new byte[6];
            await tcp.GetStream().ReadExactlyAsync(hello);
        }

        // The server carries on.
        await using var client = await RawClient.ConnectAsync(_server.BoundPort);
        await client.SendAsync(Frame(writer => YahooFrameCodec.WriteOpen(writer, "beginner_lounge")));
        Assert.Equal((FrameKind.Open, "beginner_lounge"), Brief(await client.NextAsync()));
    }

    [Fact]
    public async Task StoppingTheServerClosesConnections()
    {
        await using var client = await RawClient.ConnectAsync(_server.BoundPort);
        await client.SendAsync(Frame(writer => YahooFrameCodec.WriteOpen(writer, "beginner_lounge")));
        Assert.Equal((FrameKind.Open, "beginner_lounge"), Brief(await client.NextAsync()));
        var watch = Stopwatch.StartNew();

        await _server.StopAsync(CancellationToken.None);

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"stopping took {watch.Elapsed}");
        Assert.True(await client.ClosedAsync(Patience));
    }

    [Fact]
    public async Task AClientThatStopsReadingIsDropped()
    {
        var timeout = LegacyConnection.WriteTimeout;
        LegacyConnection.WriteTimeout = TimeSpan.FromSeconds(1);

        try
        {
            await using var client = await RawClient.ConnectAsync(_server.BoundPort);

            // Each unknown room comes back as a failure quoting its name: far more than the socket buffers hold.
            var name = new string('r', 60_000);
            var opens = Frame(writer =>
            {
                for (var i = 0; i < 20; i++)
                {
                    YahooFrameCodec.WriteOpen(writer, name);
                }
            });
            using var sending = new CancellationTokenSource(Patience);

            try
            {
                for (var i = 0; i < 40; i++)
                {
                    await client.SendAsync(opens, sending.Token);
                }
            }
            catch (IOException)
            {
                // Dropped while sending.
            }

            // Not reading for a while: the server's writes stall, and it gives up on the client.
            await Task.Delay(LegacyConnection.WriteTimeout * 3);

            Assert.True(await client.ClosedAsync(Patience), "the server kept a client that stopped reading");
            Assert.True(client.Unread.Count < 800, "the server sent everything");
        }
        finally
        {
            LegacyConnection.WriteTimeout = timeout;
        }
    }

    private static (FrameKind Kind, string? Name) Brief(YahooFrame frame) => (frame.Kind, frame.Name);

    private static byte[] Frame(Action<JavaDataWriter> write)
    {
        var writer = new JavaDataWriter();
        write(writer);

        return writer.ToArray();
    }

    /// <summary>An <c>'e'</c> frame of <paramref name="length"/> bytes in all.</summary>
    private static byte[] LargeData(int port, int length)
    {
        var frame = new byte[length];
        frame[0] = (byte)FrameKind.LargeData;
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(1), port);
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(5), length - 9);

        return frame;
    }

    private static async Task<int> ReadToEndAsync(Stream stream)
    {
        using var timeout = new CancellationTokenSource(Patience);
        var buffer = new byte[64 * 1024];
        var total = 0;

        try
        {
            while (true)
            {
                var count = await stream.ReadAsync(buffer, timeout.Token);

                if (count == 0)
                {
                    return total;
                }

                total += count;
            }
        }
        catch (IOException)
        {
            return total;
        }
    }

    /// <summary>A client with byte-level control of what it sends.</summary>
    private sealed class RawClient : IAsyncDisposable
    {
        private readonly TcpClient _tcp;
        private readonly NetworkStream _stream;
        private readonly Keystream _encoder;
        private readonly Keystream _decoder;
        private readonly List<byte> _pending = [];
        private readonly Queue<YahooFrame> _frames = new();

        private RawClient(TcpClient tcp, Keystream encoder, Keystream decoder)
        {
            _tcp = tcp;
            _stream = tcp.GetStream();
            _encoder = encoder;
            _decoder = decoder;
        }

        /// <summary>Frames received but not yet taken.</summary>
        public IReadOnlyCollection<YahooFrame> Unread => _frames;

        public static async Task<RawClient> ConnectAsync(int port)
        {
            var tcp = new TcpClient { NoDelay = true };
            await tcp.ConnectAsync("127.0.0.1", port);
            var stream = tcp.GetStream();
            var hello = new byte[6];
            await stream.ReadExactlyAsync(hello);
            Assert.Equal(YahooFrameCodec.ServerHello, hello);
            await stream.WriteAsync(new[] { YahooFrameCodec.ClientHello });
            var keys = new byte[8];
            await stream.ReadExactlyAsync(keys);

            return new RawClient(tcp, new Keystream(BinaryPrimitives.ReadInt32BigEndian(keys)),
                new Keystream(BinaryPrimitives.ReadInt32BigEndian(keys.AsSpan(4))));
        }

        public async Task SendAsync(ReadOnlyMemory<byte> plain, CancellationToken cancellationToken = default)
        {
            var bytes = plain.ToArray();
            _encoder.Apply(bytes);
            await _stream.WriteAsync(bytes, cancellationToken);
        }

        public async Task<YahooFrame> NextAsync()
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

        /// <summary>Reads (keeping any frames) until the server closes the connection; false if it doesn't.</summary>
        public async Task<bool> ClosedAsync(TimeSpan within)
        {
            using var timeout = new CancellationTokenSource(within);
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

        private void Received(Span<byte> bytes)
        {
            _decoder.Apply(bytes);
            _pending.AddRange(bytes.ToArray());
            var frames = new List<YahooFrame>();
            var used = YahooFrameCodec.Parse(_pending.ToArray(), FrameDirection.ServerToClient, frames);
            _pending.RemoveRange(0, used);

            foreach (var frame in frames)
            {
                _frames.Enqueue(frame);
            }
        }

        public ValueTask DisposeAsync()
        {
            _tcp.Dispose();

            return ValueTask.CompletedTask;
        }
    }
}
