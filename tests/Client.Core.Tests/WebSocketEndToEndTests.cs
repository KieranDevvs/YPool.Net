using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Client.Core.Transport;
using YPool.Common.Protocol;
using YPool.Server;
using YPool.Server.Http;
using YPool.Server.Rooms;
using YPool.Server.Tests;

namespace YPool.Client.Core.Tests;

/// <summary>
/// The browser client's connection: the game protocol over the server's <c>/game</c> WebSocket (Kestrel on a real
/// port), with the real client stack on top. Desktop (TCP) and browser players share one lobby.
/// </summary>
public sealed class WebSocketEndToEndTests : IAsyncLifetime
{
    private readonly FakePersistence _database = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly List<GameClient> _clients = [];
    private GameServerService _server = null!;
    private WebApplication _web = null!;
    private Uri _socket = null!;

    public async Task InitializeAsync()
    {
        _database.Add("alice", account => account.Token = "ta");
        _database.Add("bob", account => account.Token = "tb");
        _server = new GameServerService(_database, Options.Create(new ServerOptions { Port = 0, BindAddress = "127.0.0.1" }),
            TimeProvider.System, NullLoggerFactory.Instance);
        await _server.StartAsync(CancellationToken.None);

        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton(_server);
        builder.Services.Configure<WebClientOptions>(options => options.AllowedOrigins = ["https://pool.example.com"]);
        _web = builder.Build();
        _web.UseWebSockets();
        _web.MapGameSocket();
        await _web.StartAsync();

        var address = _web.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        _socket = new Uri($"{address.Replace("http://", "ws://", StringComparison.Ordinal)}/game");
    }

    public async Task DisposeAsync()
    {
        foreach (var client in _clients)
        {
            await client.DisposeAsync();
        }

        await _web.DisposeAsync();
        await _server.StopAsync(CancellationToken.None);
    }

    private async Task<GameClient> ConnectAsync(ITransportFactory transports, string name, string token)
    {
        // The TCP port for the desktop client; the WebSocket transport ignores it and goes to its endpoint.
        var client = await GameClient.ConnectAsync(transports, "127.0.0.1", _server.BoundPort, "beginner_lounge", GameCredentials.For(name, token));
        _clients.Add(client);

        return client;
    }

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
    public async Task BrowserPlayersMeetChatAndSitAtATable()
    {
        var alice = await ConnectAsync(new WebSocketTransportFactory(_socket), "alice", "ta");
        await PollUntilAsync(() => alice.Room.State == RoomState.InRoom);
        var bob = await ConnectAsync(new WebSocketTransportFactory(_socket), "bob", "tb");
        var heard = new List<string>();
        bob.Room.Chat += (player, text) => heard.Add($"{player.Name}: {text}");
        await PollUntilAsync(() => bob.Room.State == RoomState.InRoom && alice.Room.Players.ContainsKey("bob"));

        alice.Room.SendChat("hello bob");
        await PollUntilAsync(() => heard.Count > 0);

        Assert.Equal(["alice: hello bob"], heard);

        PoolTableClient? aliceTable = null;
        alice.Room.JoinedTable += tableClient => aliceTable = tableClient;
        alice.Room.CreateTable(new TableOptions { Rated = true });
        await PollUntilAsync(() => aliceTable is not null);
        aliceTable!.Sit(0);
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
    public async Task DesktopAndBrowserPlayersShareTheRoom()
    {
        var desktop = await ConnectAsync(new TcpTransportFactory(), "alice", "ta");
        var browser = await ConnectAsync(new WebSocketTransportFactory(_socket), "bob", "tb");
        var heard = new List<string>();
        desktop.Room.Chat += (player, text) => heard.Add($"{player.Name}: {text}");

        await PollUntilAsync(() => browser.Room.State == RoomState.InRoom && desktop.Room.Players.ContainsKey("bob"));
        browser.Room.SendChat("from the browser");
        await PollUntilAsync(() => heard.Count > 0);

        Assert.Equal(["bob: from the browser"], heard);
    }

    [Theory]
    [InlineData("https://pool.example.com", true)]
    [InlineData("https://elsewhere.example.com", false)]
    public async Task OnlyAllowedPagesMayConnect(string origin, bool allowed)
    {
        using var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Origin", origin);

        var connect = socket.ConnectAsync(_socket, CancellationToken.None);

        if (allowed)
        {
            await connect;

            // The handshake: the client's hello, and the server's answer.
            await socket.SendAsync(GameProtocol.ClientHello(), WebSocketMessageType.Binary, true, CancellationToken.None);
            var hello = new byte[GameProtocol.ServerHelloLength];
            var received = 0;

            while (received < hello.Length)
            {
                received += (await socket.ReceiveAsync(hello.AsMemory(received), CancellationToken.None)).Count;
            }

            Assert.Equal(GameProtocol.ServerHello(GameProtocol.Accepted), hello);
        }
        else
        {
            var refused = await Assert.ThrowsAsync<WebSocketException>(() => connect);

            Assert.Contains("403", refused.Message);
        }
    }
}
