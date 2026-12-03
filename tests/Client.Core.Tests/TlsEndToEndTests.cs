using System;
using System.Diagnostics;
using System.Security.Authentication;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Client.Core.Transport;
using YPool.Server;
using YPool.Server.Rooms;
using YPool.Server.Tests;

namespace YPool.Client.Core.Tests;

/// <summary>The C# client over TLS against a server with a certificate.</summary>
public sealed class TlsEndToEndTests : IAsyncLifetime, IDisposable
{
    private readonly TestCertificate _certificate = new();
    private readonly FakePersistence _database = new();
    private GameServerService _server = null!;

    public async Task InitializeAsync()
    {
        _database.Add("alice", account => account.Token = "ta");
        var options = Options.Create(new ServerOptions
        {
            Port = 0,
            BindAddress = "127.0.0.1",
            CertificatePath = _certificate.PemPath,
            CertificateKeyPath = _certificate.KeyPath,
        });
        _server = new GameServerService(_database, options, TimeProvider.System, NullLoggerFactory.Instance);
        await _server.StartAsync(CancellationToken.None);
    }

    public async Task DisposeAsync() => await _server.StopAsync(CancellationToken.None);

    public void Dispose() => _certificate.Dispose();

    [Fact]
    public async Task AClientLogsInOverTls()
    {
        var transports = new TcpTransportFactory { UseTls = true, TargetHost = "localhost", CertificateValidation = _certificate.Accepts };
        await using var client = await GameClient.ConnectAsync(transports, "127.0.0.1", _server.BoundPort, "beginner_lounge", GameCredentials.For("alice", "ta"));
        var clock = Stopwatch.StartNew();

        while (client.Room.State != RoomState.InRoom)
        {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), "never got into the room");
            Assert.True(client.Poll(clock.ElapsedMilliseconds), "disconnected");
            await Task.Delay(15);
        }

        Assert.Equal("alice", client.Room.MyName);
    }

    [Fact]
    public async Task ClientsCheckTheCertificate()
    {
        // Self-signed, so not trusted: a real client refuses it.
        await Assert.ThrowsAsync<AuthenticationException>(async () =>
            await new TcpTransportFactory { UseTls = true }.ConnectAsync("127.0.0.1", _server.BoundPort));

        // Trusted, but issued to another name.
        await Assert.ThrowsAsync<AuthenticationException>(async () =>
            await new TcpTransportFactory { UseTls = true, TargetHost = "games.example.com", CertificateValidation = (_, _, _, errors) => errors == 0 }
                .ConnectAsync("127.0.0.1", _server.BoundPort));
    }

    [Fact]
    public async Task APlainClientCantTalkToATlsServer() =>
        await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            await using var client = await GameClient.ConnectAsync(new TcpTransportFactory(), "127.0.0.1", _server.BoundPort, "beginner_lounge",
                GameCredentials.For("alice", "ta"));
        });
}
