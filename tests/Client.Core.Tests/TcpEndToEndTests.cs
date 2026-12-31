using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Client.Core.Transport;
using YPool.Common.Protocol.Messages;
using YPool.Server;
using YPool.Server.Rooms;
using YPool.Server.Tests;

namespace YPool.Client.Core.Tests;

/// <summary>The C# client's real connection stack (TCP, handshake, frames) against the real server.</summary>
public sealed class TcpEndToEndTests : IAsyncLifetime
{
    private readonly FakePersistence _database = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly List<GameClient> _clients = [];
    private GameServerService _server = null!;

    public async Task InitializeAsync()
    {
        _database.Add("alice", account => account.Token = "ta");
        _database.Add("bob", account => account.Token = "tb");
        var options = Options.Create(new ServerOptions { Port = 0, BindAddress = "127.0.0.1" });
        _server = new GameServerService(_database, options, TimeProvider.System, NullLoggerFactory.Instance);
        await _server.StartAsync(CancellationToken.None);
    }

    public async Task DisposeAsync()
    {
        foreach (var client in _clients)
        {
            await client.DisposeAsync();
        }

        await _server.StopAsync(CancellationToken.None);
    }

    private async Task<GameClient> ConnectAsync(string name, string token)
    {
        var client = await GameClient.ConnectAsync(new TcpTransportFactory(), "127.0.0.1", _server.BoundPort,
            "beginner_lounge", GameCredentials.For(name, token));
        _clients.Add(client);

        return client;
    }

    /// <summary>Polls every client every 15 ms, as the UI's timer would, until <paramref name="done"/> holds.</summary>
    private async Task PollUntilAsync(Func<bool> done, int timeoutMilliseconds = 10_000)
    {
        var end = _clock.ElapsedMilliseconds + timeoutMilliseconds;

        while (true)
        {
            foreach (var client in _clients)
            {
                client.Poll(_clock.ElapsedMilliseconds);
            }

            if (done())
            {
                return;
            }

            if (_clock.ElapsedMilliseconds > end)
            {
                throw new TimeoutException("condition not reached");
            }

            await Task.Delay(15);
        }
    }

    [Fact]
    public async Task TwoClientsMeetChatAndSitAtATable()
    {
        var alice = await ConnectAsync("alice", "ta");
        await PollUntilAsync(() => alice.Room.State == RoomState.InRoom);
        var bob = await ConnectAsync("bob", "tb");
        var heard = new List<string>();
        bob.Room.Chat += (player, text) => heard.Add($"{player.Name}: {text}");
        await PollUntilAsync(() => bob.Room.State == RoomState.InRoom && alice.Room.Players.ContainsKey("bob"));
        Assert.True(bob.Room.Players.ContainsKey("alice"));

        alice.Room.SendChat("hello bob");
        await PollUntilAsync(() => heard.Count > 0);
        Assert.Equal(["alice: hello bob"], heard);

        PoolTableClient? aliceTable = null;
        alice.Room.JoinedTable += tableClient => aliceTable = tableClient;
        alice.Room.CreateTable(new TableOptions { Rated = true });
        await PollUntilAsync(() => aliceTable is not null);
        aliceTable!.Sit(0);
        await PollUntilAsync(() => bob.Room.Tables[aliceTable.Number]?.Seats[0]?.Name == "alice");
        bob.Room.JoinAndSit(aliceTable.Number, 1);
        await PollUntilAsync(() => aliceTable.Seats[1]?.Name == "bob");

        Player? left = null;
        bob.Room.PlayerLeft += player => left = player;
        await alice.ExitAsync();
        await PollUntilAsync(() => left is not null);
        Assert.Equal("alice", left!.Name);
        Assert.False(alice.IsConnected);
    }

    [Fact]
    public async Task AWrongTokenIsRefusedWithTheServersReason()
    {
        var eve = await ConnectAsync("alice", "stolen");
        (RoomExit, string)? reason = null;
        eve.Room.ShownOut += (why, text) => reason = (why, text);
        await PollUntilAsync(() => reason is not null);
        Assert.Equal((RoomExit.SignInAgain, "Invalid login"), reason);
        Assert.Equal(RoomState.Closed, eve.Room.State);
    }
}
