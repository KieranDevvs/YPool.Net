using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using YPool.Common.Protocol;
using YPool.Common.Protocol.Wire;
using YPool.Server.Rooms;

namespace YPool.Server.Tests;

/// <summary>The real listener and connection code, over loopback TCP, against an in-memory database.</summary>
public sealed class TcpServerTests : IAsyncLifetime
{
    private readonly FakePersistence _database = new();
    private GameServerService _server = null!;

    public async Task InitializeAsync()
    {
        _database.Add("alice");
        var options = Options.Create(new ServerOptions { Port = 0, BindAddress = "127.0.0.1" });
        _server = new GameServerService(_database, options, TimeProvider.System, NullLoggerFactory.Instance);
        await _server.StartAsync(CancellationToken.None);
    }

    public async Task DisposeAsync() => await _server.StopAsync(CancellationToken.None);

    [Fact]
    public async Task HandshakeOpenLoginAndExit()
    {
        await using var client = new LegacyClient();
        await client.ConnectAsync(_server.BoundPort);

        await client.OpenAsync("no_such_room");
        var fail = await client.NextAsync();
        Assert.Equal(FrameKind.Fail, fail.Kind);
        Assert.Contains("no_such_room", fail.Name);

        await client.OpenAsync("beginner_lounge");
        var open = await client.NextAsync();
        Assert.Equal((FrameKind.Open, "beginner_lounge", 33), (open.Kind, open.Name, open.Port));
        var banner = await client.NextAsync();
        Assert.Equal(FrameKind.Data, banner.Kind);
        Assert.Equal("GAMES", new JavaDataReader(banner.Payload).ReadString());

        await client.DataAsync(33, writer =>
        {
            writer.WriteByte(0);
            writer.WriteString("id=alice");
            writer.WriteString("token");
            writer.WriteString("agent");
            writer.WriteString("us");
        });
        var welcome = await client.NextAsync();
        var reader = new JavaDataReader(welcome.Payload);
        Assert.Equal(0, reader.ReadByte());
        Assert.Equal("alice", reader.ReadString());
        await client.NextAsync(frame => frame.Kind == FrameKind.Data && frame.Payload.Span[0] == 'f'); // flags: the last of the room state

        await client.DataAsync(33, writer => writer.WriteByte('X'));
        var closed = await client.NextAsync(frame => frame.Kind != FrameKind.Data);
        Assert.Equal((FrameKind.Close, 33), (closed.Kind, closed.Port));
        Assert.Contains("occupancy beginner_lounge 0", _database.Writes);
    }

    [Fact]
    public async Task DroppedConnectionsLeaveTheRoom()
    {
        _database.Add("bob");
        await using var alice = new LegacyClient();
        await using var bob = new LegacyClient();

        foreach (var (client, name) in new[] { (alice, "alice"), (bob, "bob") })
        {
            await client.ConnectAsync(_server.BoundPort);
            await client.OpenAsync("beginner_lounge");
            await client.DataAsync(33, writer =>
            {
                writer.WriteByte(0);
                writer.WriteString($"id={name}");
                writer.WriteString("token");
                writer.WriteString("agent");
                writer.WriteString("us");
            });
            await client.NextAsync(frame => frame.Kind == FrameKind.Data && frame.Payload.Span[0] == 'f');
        }

        // A command sent right before disconnecting is still handled.
        await alice.DataAsync(33, writer =>
        {
            writer.WriteByte('C');
            writer.WriteString("bye");
        });
        await alice.DisposeAsync();
        var chat = await bob.NextAsync(frame => frame.Kind == FrameKind.Data && frame.Payload.Span[0] == 'c');
        var chatReader = new JavaDataReader(chat.Payload[1..]);
        Assert.Equal(("alice", "bye"), (chatReader.ReadString(), chatReader.ReadString()));
        var exit = await bob.NextAsync(frame => frame.Kind == FrameKind.Data && frame.Payload.Span[0] == 'x');
        Assert.Equal("alice", new JavaDataReader(exit.Payload[1..]).ReadString());
    }
}
