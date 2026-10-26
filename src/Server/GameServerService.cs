using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using YPool.Server.Net;
using YPool.Server.Persistence;
using YPool.Server.Rooms;

namespace YPool.Server;

/// <summary>Loads the rooms, starts the game loop and accepts legacy-protocol connections.</summary>
public sealed class GameServerService(
    IPoolPersistence database,
    IOptions<ServerOptions> options,
    TimeProvider clock,
    ILoggerFactory loggers) : BackgroundService
{
    private readonly ILogger _log = loggers.CreateLogger<GameServerService>();
    private GameLoop? _loop;
    private Lobby? _lobby;
    private TcpListener? _listener;
    private readonly CancellationTokenSource _stopping = new();

    /// <summary>The port actually listened on (useful when configured as 0).</summary>
    public int BoundPort { get; private set; }

    public Lobby? Lobby => _lobby;

    public GameLoop? Loop => _loop;

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        var serverOptions = options.Value;
        _loop = new GameLoop(loggers.CreateLogger<GameLoop>());
        _lobby = new Lobby(_loop, database, clock, serverOptions, loggers.CreateLogger<Lobby>());
        var rooms = await database.LoadRoomsAsync();
        _lobby.LoadRooms(rooms);
        _loop.Start(_lobby.Tick);

        _listener = new TcpListener(IPAddress.Parse(serverOptions.BindAddress), serverOptions.Port);
        _listener.Start();
        BoundPort = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _log.LogInformation("Pool server listening on {Address}:{Port}", serverOptions.BindAddress, BoundPort);

        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var connections = new List<Task>();

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var client = await _listener!.AcceptTcpClientAsync(stoppingToken);
                client.NoDelay = true;
                var remote = (client.Client.RemoteEndPoint as IPEndPoint)?.Address.ToString() ?? "0.0.0.0";
                var connection = new LegacyConnection(client.GetStream(), remote, _lobby!, _loop!, _log);
                _log.LogDebug("Connection from {Remote}", remote);
                connections.RemoveAll(task => task.IsCompleted);

                var connectionTask = Task.Run(async () =>
                {
                    using (client)
                    {
                        await connection.RunAsync(stoppingToken);
                    }
                }, CancellationToken.None);

                connections.Add(connectionTask);
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _listener!.Stop();
            await Task.WhenAll(connections);
        }
    }

    /// <summary>
    /// Runs one game connection over <paramref name="stream"/> until it closes or the server stops: the same
    /// protocol as the TCP port (the browser client's WebSocket).
    /// </summary>
    public async Task RunConnectionAsync(Stream stream, string remoteAddress, CancellationToken cancellationToken)
    {
        if (_lobby is null || _loop is null)
        {
            throw new InvalidOperationException("The game server hasn't started.");
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stopping.Token);
        var connection = new LegacyConnection(stream, remoteAddress, _lobby, _loop, _log);
        _log.LogDebug("WebSocket connection from {Remote}", remoteAddress);

        await connection.RunAsync(linked.Token);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await _stopping.CancelAsync();
        await base.StopAsync(cancellationToken);

        if (_loop is not null && _lobby is not null)
        {
            await _loop.InvokeAsync(_lobby.Close)
                .WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None)
                .ContinueWith(_ => { }, TaskScheduler.Default);

            _loop.Stop();
        }
    }
}
