using System;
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
/// How a connection reads, writes and ends, byte for byte over loopback TCP: the handshake, how frames split across
/// reads are put together, the frame size limit, what ends a connection, and dropping a client that stopped reading.
/// </summary>
[Collection(nameof(WriteTimeoutCollection))]
public sealed class ConnectionTests : IAsyncLifetime
{
    private const int FrameLimit = GameProtocol.MaxClientFrameLength;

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

    private async Task<ProtocolClient> ConnectAsync()
    {
        var client = new ProtocolClient();
        await client.ConnectAsync(_server.BoundPort);

        return client;
    }

    private static byte[] Open(string room) => ProtocolClient.Control(ControlMessage.Open(room));

    /// <summary>A frame of <paramref name="length"/> bytes in all (its length field included) on a closed room's channel.</summary>
    private static byte[] Filler(int length)
    {
        const int channel = 200; // port 199: not open
        var payload = length - 1 - WireWriter.VarUIntLength(1 + (uint)length);

        // The length field's own size depends on the length: find the payload that makes the total exact.
        while (FrameCodec.FramedLength(channel, payload) > length)
        {
            payload--;
        }

        while (FrameCodec.FramedLength(channel, payload) < length)
        {
            payload++;
        }

        return ProtocolClient.Frame(channel, new byte[payload]);
    }

    [Fact]
    public async Task TheHandshakeIsAnsweredWithTheVersion()
    {
        await using var client = new ProtocolClient();
        await client.ConnectRawAsync(_server.BoundPort);
        await client.SendAsync(GameProtocol.ClientHello());
        var answer = new byte[GameProtocol.ServerHelloLength];
        await client.Stream.ReadExactlyAsync(answer);

        Assert.Equal("YPNET"u8.ToArray(), answer[..5]);
        Assert.Equal([GameProtocol.Version, GameProtocol.Accepted], answer[5..]);
    }

    [Fact]
    public async Task AnotherVersionIsToldSoAndDropped()
    {
        await using var client = new ProtocolClient();
        await client.ConnectRawAsync(_server.BoundPort);
        await client.SendAsync(GameProtocol.ClientHello(GameProtocol.Version + 1));
        var answer = new byte[GameProtocol.ServerHelloLength];
        await client.Stream.ReadExactlyAsync(answer);

        Assert.Equal(GameProtocol.ServerHello(GameProtocol.UnsupportedVersion), answer);
        Assert.True(await client.ClosedAsync(Patience));
    }

    [Theory]
    [InlineData("YAHOO!")] // the legacy server's hello, from a client that expects to speak second
    [InlineData("GET / HTTP/1.1\r\n\r\n")]
    [InlineData("YPNEt\u0001")]
    public async Task AnythingButTheProtocolIsDroppedUnanswered(string greeting)
    {
        await using var client = new ProtocolClient();
        await client.ConnectRawAsync(_server.BoundPort);
        await client.SendAsync(System.Text.Encoding.ASCII.GetBytes(greeting));

        Assert.Equal(0, await ReadToEndAsync(client.Stream));
    }

    [Fact]
    public async Task ASilentClientIsDropped()
    {
        var timeout = GameConnection.HandshakeTimeout;
        GameConnection.HandshakeTimeout = TimeSpan.FromMilliseconds(300);

        try
        {
            await using var client = new ProtocolClient();
            await client.ConnectRawAsync(_server.BoundPort);
            // Most of a hello, never finished.
            await client.SendAsync("YPN"u8.ToArray());

            Assert.True(await client.ClosedAsync(Patience));
        }
        finally
        {
            GameConnection.HandshakeTimeout = timeout;
        }
    }

    [Fact]
    public async Task ClosingBeforeTheHelloEndsTheConnection()
    {
        using (var tcp = new TcpClient())
        {
            await tcp.ConnectAsync("127.0.0.1", _server.BoundPort);
            await tcp.GetStream().WriteAsync("YP"u8.ToArray());
        }

        // The server carries on.
        await using var client = await ConnectAsync();
        await client.SendAsync(Open("beginner_lounge"));
        Assert.Equal(ControlMessage.Opened("beginner_lounge", 33), (await client.NextAsync()).Control);
    }

    [Fact]
    public async Task TheHelloAndTheFirstFramesMayArriveTogether()
    {
        await using var client = new ProtocolClient();
        await client.ConnectRawAsync(_server.BoundPort);
        await client.SendAsync(GameProtocol.ClientHello().Concat(Open("beginner_lounge")).ToArray());
        var answer = new byte[GameProtocol.ServerHelloLength];
        await client.Stream.ReadExactlyAsync(answer);

        Assert.Equal(GameProtocol.ServerHello(GameProtocol.Accepted), answer);
        Assert.Equal(ControlMessage.Opened("beginner_lounge", 33), (await client.NextAsync()).Control);
    }

    [Fact]
    public async Task FramesSentOneByteAtATimeArePutTogether()
    {
        await using var client = await ConnectAsync();
        var open = Open("beginner_lounge");

        for (var i = 0; i < open.Length; i++)
        {
            await client.SendAsync(open.AsMemory(i, 1));
            await Task.Delay(2);
        }

        Assert.Equal(ControlMessage.Opened("beginner_lounge", 33), (await client.NextAsync()).Control);
    }

    [Fact]
    public async Task SeveralFramesInOneWriteAreAllHandled()
    {
        await using var client = await ConnectAsync();

        await client.SendAsync(Open("nowhere").Concat(Open("beginner_lounge")).Concat(Open("elsewhere")).ToArray());

        Assert.Equal(ControlMessage.Failed("Room nowhere does not exist"), (await client.NextAsync()).Control);
        Assert.Equal(ControlMessage.Opened("beginner_lounge", 33), (await client.NextAsync()).Control);
        Assert.Equal(ControlMessage.Failed("Room elsewhere does not exist"), (await client.NextAsync(frame => frame.IsControl)).Control);
    }

    [Fact]
    public async Task AnAbsurdlyLongRoomNameStillGetsAnAnswer()
    {
        await using var client = await ConnectAsync();
        await client.SendAsync(Open(new string('r', 65_535)));

        var failed = (await client.NextAsync()).Control;
        Assert.Equal(ControlMessageId.Failed, failed.Id);
        Assert.StartsWith("Room rrrr", failed.Text);
        Assert.True(failed.Text!.Length < 200);
    }

    [Fact]
    public async Task OpeningARoomTwiceFails()
    {
        await using var client = await ConnectAsync();
        await client.SendAsync(Open("beginner_lounge").Concat(Open("beginner_lounge")).ToArray());

        Assert.Equal(ControlMessage.Opened("beginner_lounge", 33), (await client.NextAsync()).Control);
        Assert.Equal(ControlMessage.Failed("Room beginner_lounge is already open"), (await client.NextAsync(frame => frame.IsControl)).Control);
    }

    [Fact]
    public async Task AFrameAtTheSizeLimitIsAccepted()
    {
        await using var client = await ConnectAsync();
        var frame = Filler(FrameLimit + WireWriter.VarUIntLength(FrameLimit));
        Assert.Equal(FrameLimit + WireWriter.VarUIntLength(FrameLimit), frame.Length);

        // Data for a channel that isn't open is ignored; the connection carries on.
        await client.SendAsync(frame);
        await client.SendAsync(Open("beginner_lounge"));

        Assert.Equal(ControlMessage.Opened("beginner_lounge", 33), (await client.NextAsync()).Control);
    }

    [Fact]
    public async Task TheLimitIsPerFrame()
    {
        await using var client = await ConnectAsync();
        var frame = Filler(FrameLimit * 3 / 5);

        await client.SendAsync(frame.Concat(frame).Concat(frame).ToArray());
        await client.SendAsync(Open("beginner_lounge"));

        Assert.Equal(ControlMessage.Opened("beginner_lounge", 33), (await client.NextAsync()).Control);
    }

    [Fact]
    public async Task AFrameOverTheLimitDropsTheConnectionAsSoonAsItsLengthArrives()
    {
        await using var client = await ConnectAsync();
        var length = new WireWriter();
        length.WriteVarUInt(FrameLimit + 1);

        // Just the length: nothing of the frame itself needs to arrive.
        await client.SendAsync(length.ToArray());

        Assert.True(await client.ClosedAsync(Patience));
    }

    [Theory]
    [InlineData("00")] // an empty frame (no channel)
    [InlineData("8000")] // an overlong length
    [InlineData("ffffffff7f")] // a length over 32 bits
    [InlineData("02ff80")] // a channel that runs past the frame's end
    [InlineData("0200ff")] // an unknown control message
    [InlineData("020001")] // an open without its room name
    [InlineData("0100")] // a control frame with no message
    public async Task AMalformedFrameDropsTheConnection(string hex)
    {
        await using var client = await ConnectAsync();

        await client.SendAsync(Convert.FromHexString(hex));

        Assert.True(await client.ClosedAsync(Patience));
    }

    [Fact]
    public async Task DataOnAChannelNotOpenIsIgnored()
    {
        await using var client = await ConnectAsync();
        await client.DataAsync(33, [1, 2, 3]);
        await client.DataAsync(0x7FFFFFFE, [1]);
        await client.SendAsync(Open("beginner_lounge"));

        Assert.Equal(ControlMessage.Opened("beginner_lounge", 33), (await client.NextAsync()).Control);
    }

    [Fact]
    public async Task ExitEndsTheConnectionAndWhatFollowsIsIgnored()
    {
        await using var client = await ConnectAsync();

        await client.SendAsync(Open("nowhere").Concat(ProtocolClient.Control(ControlMessage.Exit())).Concat(Open("beginner_lounge")).ToArray());

        // The connection closes at once, so a reply to what came before may or may not get out.
        Assert.True(await client.ClosedAsync(Patience));
        Assert.DoesNotContain(client.Unread, frame => frame.IsControl && frame.Control.Id == ControlMessageId.Opened);
    }

    [Fact]
    public async Task AClientMayCloseItsRoom()
    {
        _database.Add("alice");
        await using var client = await ConnectAsync();
        await client.SendAsync(Open("beginner_lounge"));
        Assert.Equal(ControlMessage.Opened("beginner_lounge", 33), (await client.NextAsync()).Control);

        await client.SendAsync(ProtocolClient.Control(ControlMessage.Close(33)));

        Assert.Equal(ControlMessage.Close(33), (await client.NextAsync(frame => frame.IsControl)).Control);
        // And open it again.
        await client.SendAsync(Open("beginner_lounge"));
        Assert.Equal(ControlMessage.Opened("beginner_lounge", 33), (await client.NextAsync(frame => frame.IsControl)).Control);
    }

    [Fact]
    public async Task StoppingTheServerClosesConnections()
    {
        await using var client = await ConnectAsync();
        await client.SendAsync(Open("beginner_lounge"));
        Assert.Equal(ControlMessage.Opened("beginner_lounge", 33), (await client.NextAsync()).Control);
        var watch = Stopwatch.StartNew();

        await _server.StopAsync(CancellationToken.None);

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"stopping took {watch.Elapsed}");
        Assert.True(await client.ClosedAsync(Patience));
    }

    [Fact]
    public async Task AClientThatStopsReadingIsDropped()
    {
        var timeout = GameConnection.WriteTimeout;
        GameConnection.WriteTimeout = TimeSpan.FromSeconds(1);

        try
        {
            _database.Add("alice");
            await using var client = await ConnectAsync();
            await client.SendAsync(Open("beginner_lounge"));
            await client.DataAsync(33, TcpServerTests.Login("alice"));

            // Each preference comes back as an echo: far more than the socket buffers hold (under the flood limit).
            var value = new string('v', 60_000);
            var preference = ProtocolClient.Frame(GameProtocol.ChannelOf(33), new YPool.Common.Protocol.Messages.ClientMessage.SetPreference("pool_table_color", value).ToArray());
            var burst = Enumerable.Repeat(preference, 10).SelectMany(frame => frame).ToArray();
            using var sending = new CancellationTokenSource(Patience);

            try
            {
                for (var i = 0; i < 28; i++)
                {
                    await client.SendAsync(burst, sending.Token);
                }
            }
            catch (IOException)
            {
                // Dropped while sending.
            }

            // Not reading for a while: the server's writes stall, and it gives up on the client.
            await Task.Delay(GameConnection.WriteTimeout * 3);

            Assert.True(await client.ClosedAsync(Patience), "the server kept a client that stopped reading");
            Assert.True(client.Unread.Count < 250, "the server sent everything");
        }
        finally
        {
            GameConnection.WriteTimeout = timeout;
        }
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
}
