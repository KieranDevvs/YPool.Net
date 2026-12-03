using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using YPool.Common.Protocol;
using YPool.Common.Protocol.Messages;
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
        await using var client = new ProtocolClient();
        await client.ConnectAsync(_server.BoundPort);

        await client.OpenAsync("no_such_room");
        var fail = (await client.NextAsync()).Control;
        Assert.Equal(ControlMessageId.Failed, fail.Id);
        Assert.Contains("no_such_room", fail.Text);

        await client.OpenAsync("beginner_lounge");
        Assert.Equal(ControlMessage.Opened("beginner_lounge", 33), (await client.NextAsync()).Control);
        var ready = await client.NextAsync();
        Assert.Equal(33, ready.Port);
        Assert.Equal([(byte)ServerMessageId.RoomReady], ready.Payload);

        await client.DataAsync(33, Login("alice"));
        var welcome = await client.NextAsync();
        Assert.True(TestClient.Is(welcome.Payload, ServerMessageId.LoggedIn));
        Assert.Equal("alice", TestClient.Reader(welcome.Payload).ReadString());
        var snapshot = await client.NextAsync();
        Assert.True(TestClient.Is(snapshot.Payload, ServerMessageId.RoomSnapshot));

        await client.DataAsync(33, new ClientMessage.Exit().ToArray());
        Assert.Equal(ControlMessage.Close(33), (await client.NextAsync(frame => frame.IsControl)).Control);
        Assert.Contains("occupancy beginner_lounge 0", _database.Writes);
    }

    [Fact]
    public async Task DroppedConnectionsLeaveTheRoom()
    {
        _database.Add("bob");
        await using var alice = new ProtocolClient();
        await using var bob = new ProtocolClient();

        foreach (var (client, name) in new[] { (alice, "alice"), (bob, "bob") })
        {
            await client.ConnectAsync(_server.BoundPort);
            await client.OpenAsync("beginner_lounge");
            await client.DataAsync(33, Login(name));
            await client.NextAsync(frame => !frame.IsControl && TestClient.Is(frame.Payload, ServerMessageId.RoomSnapshot));
        }

        // A command sent right before disconnecting is still handled.
        await alice.DataAsync(33, new ClientMessage.Chat("bye").ToArray());
        await alice.DisposeAsync();
        var chat = await bob.NextAsync(frame => !frame.IsControl && TestClient.Is(frame.Payload, ServerMessageId.Chat));
        var chatReader = TestClient.Reader(chat.Payload);
        Assert.Equal(("alice", "bye"), (chatReader.ReadString(), chatReader.ReadString()));
        var exit = await bob.NextAsync(frame => !frame.IsControl && TestClient.Is(frame.Payload, ServerMessageId.PlayerLeft));
        Assert.Equal("alice", TestClient.Reader(exit.Payload).ReadString());
    }

    [Fact]
    public async Task AMalformedMessageClosesItsRoomButNotTheConnection()
    {
        await using var client = new ProtocolClient();
        await client.ConnectAsync(_server.BoundPort);
        await client.OpenAsync("beginner_lounge");
        await client.NextAsync(); // opened
        await client.NextAsync(); // ready
        await client.DataAsync(33, Login("alice"));
        await client.NextAsync(frame => !frame.IsControl && TestClient.Is(frame.Payload, ServerMessageId.RoomSnapshot));

        await client.DataAsync(33, [(byte)ClientMessageId.Chat, 9, (byte)'x']); // a chat whose text runs out

        Assert.Equal(ControlMessage.Close(33), (await client.NextAsync(frame => frame.IsControl)).Control);
        // The connection itself carries on: the room opens again.
        await client.OpenAsync("beginner_lounge");
        Assert.Equal(ControlMessage.Opened("beginner_lounge", 33), (await client.NextAsync(frame => frame.IsControl)).Control);
    }

    /// <summary>The login message.</summary>
    internal static byte[] Login(string name) => new ClientMessage.Login($"id={name}", "token", "agent", "us").ToArray();
}
