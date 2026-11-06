using System;
using System.IO;
using System.IO.Pipelines;
using System.Net;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Transport.Sockets;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using YPool.Common.Protocol;
using YPool.Server.Net;
using YPool.Server.Persistence;
using YPool.Server.Rooms;

namespace YPool.Server;

/// <summary>
/// Loads the rooms, starts the game loop and accepts game protocol connections on the game port (TLS when a certificate is configured). The port is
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
    private const long ReadAhead = 2L * GameProtocol.MaxClientFrameLength;

    private readonly ILogger _log = loggers.CreateLogger<GameServerService>();
    private GameLoop? _loop;
    private Lobby? _lobby;
    private KestrelServer? _kestrel;
    private readonly CancellationTokenSource _stopping = new();

    /// <summary>The port actually listened on (useful when configured as 0).</summary>
    public int BoundPort { get; private set; }

    /// <summary>The game port speaks TLS (a certificate is configured).</summary>
    public bool UsesTls { get; private set; }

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
        var certificate = LoadCertificate(serverOptions);
        UsesTls = certificate is not null;
        var kestrelOptions = new KestrelServerOptions();
        kestrelOptions.Listen(IPAddress.Parse(serverOptions.BindAddress), serverOptions.Port, listen =>
        {
            endpoint = listen;
            // The certificate's chain, built once rather than at every handshake.
            var context = certificate is null ? null : SslStreamCertificateContext.Create(certificate, null);
            listen.Run(context is null ? RunTcpConnectionAsync : connection => RunTlsConnectionAsync(connection, context));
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
        _log.LogInformation("Pool server listening on {Address}:{Port}{Tls}", serverOptions.BindAddress, BoundPort, UsesTls ? " (TLS)" : "");
    }

    /// <summary>The game port's certificate (<see cref="ServerOptions.CertificatePath"/>), or null for plain TCP.</summary>
    internal static X509Certificate2? LoadCertificate(ServerOptions options)
    {
        var path = options.CertificatePath;

        if (path.Length == 0)
        {
            return null;
        }

        var password = options.CertificatePassword.Length == 0 ? null : options.CertificatePassword;

        X509Certificate2 certificate;

        if (Path.GetExtension(path).ToLowerInvariant() is ".pfx" or ".p12")
        {
            certificate = X509CertificateLoader.LoadPkcs12FromFile(path, password);
        }
        else
        {
            var keyPath = options.CertificateKeyPath.Length == 0 ? null : options.CertificateKeyPath;
            using var pem = password is null ? X509Certificate2.CreateFromPemFile(path, keyPath) : X509Certificate2.CreateFromEncryptedPemFile(path, password, keyPath);

            // A PEM key is ephemeral, which Windows' TLS can't use: give it the key as a PKCS#12 blob would.
            certificate = X509CertificateLoader.LoadPkcs12(pem.Export(X509ContentType.Pkcs12), null);
        }

        // Without its key it could never complete a handshake: refuse it now, not at every connection.
        if (!certificate.HasPrivateKey)
        {
            certificate.Dispose();

            throw new InvalidOperationException($"The game port's certificate {path} has no private key.");
        }

        return certificate;
    }

    /// <summary>One connection to the game port.</summary>
    private async Task RunTcpConnectionAsync(ConnectionContext connection)
    {
        var remote = RemoteOf(connection);
        _log.LogDebug("Connection from {Remote}", remote);

        await new GameConnection(connection.Transport, () => connection.Abort(), remote, _lobby!, _loop!, _log).RunAsync(_stopping.Token);
    }

    /// <summary>One connection to the game port, inside TLS.</summary>
    private async Task RunTlsConnectionAsync(ConnectionContext connection, SslStreamCertificateContext certificate)
    {
        var remote = RemoteOf(connection);
        await using var tls = new SslStream(new PipeStream(connection.Transport), leaveInnerStreamOpen: false);

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stopping.Token);
            timeout.CancelAfter(GameConnection.HandshakeTimeout);
            await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificateContext = certificate,
                ClientCertificateRequired = false,
                EnabledSslProtocols = SslProtocols.None, // the platform's choice: TLS 1.2 or 1.3
            }, timeout.Token);
        }
        catch (Exception exception) when (exception is AuthenticationException or IOException or OperationCanceledException)
        {
            _log.LogDebug("TLS handshake with {Remote} failed: {Reason}", remote, exception.Message);

            return;
        }

        _log.LogDebug("TLS connection from {Remote} ({Protocol})", remote, tls.SslProtocol);
        await new GameConnection(new StreamTransport(tls), () => connection.Abort(), remote, _lobby!, _loop!, _log).RunAsync(_stopping.Token);
    }

    private static string RemoteOf(ConnectionContext connection) => (connection.RemoteEndPoint as IPEndPoint)?.Address.ToString() ?? "0.0.0.0";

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
        var connection = new GameConnection(transport, abort, remoteAddress, _lobby, _loop, _log);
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
