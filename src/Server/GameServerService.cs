using System;
using System.IO.Pipelines;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Transport.Sockets;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using YPool.Server.Net;
using YPool.Server.Persistence;
using YPool.Server.Rooms;

namespace YPool.Server;

/// <summary>
/// Loads the rooms, starts the game loop and accepts legacy-protocol connections on the game port. The port is
/// served by a Kestrel server of its own, whose connections are pipes: the web side's Kestrel serves the addresses
/// in <c>Urls</c>, which an extra endpoint there would replace.
/// </summary>
public sealed class GameServerService(
    IPoolPersistence database,
    IOptions<ServerOptions> options,
    TimeProvider clock,
    ILoggerFactory loggers) : IHostedService, IDisposable
{
    /// <summary>
    /// How much a connection's transport reads ahead of the parser: more than a frame may hold, so a frame at the
    /// limit can always arrive in full.
    /// </summary>
    private const long ReadAhead = 2L * LegacyConnection.MaxFrameLength;

    private readonly ILogger _log = loggers.CreateLogger<GameServerService>();
    private GameLoop? _loop;
    private Lobby? _lobby;
    private KestrelServer? _kestrel;
    private readonly CancellationTokenSource _stopping = new();

    /// <summary>The port actually listened on (useful when configured as 0).</summary>
    public int BoundPort { get; private set; }

    public Lobby? Lobby => _lobby;

    public GameLoop? Loop => _loop;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var serverOptions = options.Value;
        _loop = new GameLoop(loggers.CreateLogger<GameLoop>());
        _lobby = new Lobby(_loop, database, clock, serverOptions, loggers.CreateLogger<Lobby>());
        var rooms = await database.LoadRoomsAsync();
        _lobby.LoadRooms(rooms);
        _loop.Start(_lobby.Tick);

        ListenOptions? endpoint = null;
        var kestrelOptions = new KestrelServerOptions();
        kestrelOptions.Listen(IPAddress.Parse(serverOptions.BindAddress), serverOptions.Port, listen =>
        {
            endpoint = listen;
            listen.Run(RunTcpConnectionAsync);
        });
        var socketOptions = new SocketTransportOptions
        {
            NoDelay = true,
            MaxReadBufferSize = ReadAhead,
            // What a client sends just before resetting the connection is still handled: a read is always waiting
            // with a buffer (a reset discards what is still in the socket), and the connection's reader runs as each
            // read completes, before the next (a pipe completed by a reset discards what is in it). The read loop
            // doesn't block, so running it there is safe.
            WaitForDataBeforeAllocatingBuffer = false,
            UnsafePreferInlineScheduling = true,
        };
        var transport = new SocketTransportFactory(Options.Create(socketOptions), loggers);
        _kestrel = new KestrelServer(Options.Create(kestrelOptions), transport, loggers);
        await _kestrel.StartAsync(new NoHttpApplication(), cancellationToken);
        BoundPort = endpoint!.IPEndPoint!.Port;
        _log.LogInformation("Pool server listening on {Address}:{Port}", serverOptions.BindAddress, BoundPort);
    }

    /// <summary>One connection to the game port.</summary>
    private async Task RunTcpConnectionAsync(ConnectionContext connection)
    {
        var remote = (connection.RemoteEndPoint as IPEndPoint)?.Address.ToString() ?? "0.0.0.0";
        _log.LogDebug("Connection from {Remote}", remote);

        await new LegacyConnection(connection.Transport, () => connection.Abort(), remote, _lobby!, _loop!, _log).RunAsync(_stopping.Token);
    }

    /// <summary>
    /// Runs one game connection over <paramref name="transport"/> until it closes or the server stops: the same
    /// protocol as the TCP port (the browser client's WebSocket).
    /// </summary>
    /// <param name="transport">The connection's bytes.</param>
    /// <param name="abort">Closes the connection at once.</param>
    /// <param name="remoteAddress">The client's address.</param>
    /// <param name="cancellationToken">Ends the connection.</param>
    public async Task RunConnectionAsync(IDuplexPipe transport, Action abort, string remoteAddress, CancellationToken cancellationToken)
    {
        if (_lobby is null || _loop is null)
        {
            throw new InvalidOperationException("The game server hasn't started.");
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stopping.Token);
        var connection = new LegacyConnection(transport, abort, remoteAddress, _lobby, _loop, _log);
        _log.LogDebug("WebSocket connection from {Remote}", remoteAddress);

        await connection.RunAsync(linked.Token);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _stopping.CancelAsync();

        if (_kestrel is not null)
        {
            // The connections end with the cancellation; Kestrel waits for them.
            await _kestrel.StopAsync(cancellationToken);
        }

        if (_loop is not null && _lobby is not null)
        {
            await _loop.InvokeAsync(_lobby.Close)
                .WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None)
                .ContinueWith(_ => { }, TaskScheduler.Default);

            _loop.Stop();
        }
    }

    public void Dispose()
    {
        _kestrel?.Dispose();
        _stopping.Dispose();
    }
}
