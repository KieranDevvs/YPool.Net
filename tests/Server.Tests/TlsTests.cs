using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using YPool.Common.Protocol;
using YPool.Server.Rooms;

namespace YPool.Server.Tests;

/// <summary>The game port with a certificate: TLS, or nothing.</summary>
public sealed class TlsTests : IAsyncLifetime, IDisposable
{
    private readonly TestCertificate _certificate = new();
    private readonly FakePersistence _database = new();
    private GameServerService _server = null!;

    public async Task InitializeAsync()
    {
        var options = Options.Create(new ServerOptions
        {
            Port = 0,
            BindAddress = "127.0.0.1",
            CertificatePath = _certificate.PfxPath,
            CertificatePassword = TestCertificate.Password,
        });
        _server = new GameServerService(_database, options, TimeProvider.System, NullLoggerFactory.Instance);
        await _server.StartAsync(CancellationToken.None);
    }

    public async Task DisposeAsync() => await _server.StopAsync(CancellationToken.None);

    public void Dispose() => _certificate.Dispose();

    [Fact]
    public async Task TheGameProtocolRunsInsideTls()
    {
        Assert.True(_server.UsesTls);
        await using var client = new ProtocolClient();
        await client.ConnectAsync(_server.BoundPort, _certificate.Accepts);
        await client.OpenAsync("beginner_lounge");

        Assert.Equal(ControlMessage.Opened("beginner_lounge", 33), (await client.NextAsync()).Control);
    }

    [Fact]
    public async Task APlainClientGetsNoGameHello()
    {
        using var tcp = new TcpClient();
        await tcp.ConnectAsync("127.0.0.1", _server.BoundPort);
        var stream = tcp.GetStream();
        await stream.WriteAsync(GameProtocol.ClientHello());
        var received = new MemoryStream();
        var buffer = new byte[4096];
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        try
        {
            int count;

            while ((count = await stream.ReadAsync(buffer, timeout.Token)) > 0)
            {
                received.Write(buffer, 0, count);
            }
        }
        catch (IOException)
        {
            // Reset.
        }

        Assert.False(received.ToArray().AsSpan().IndexOf(GameProtocol.Magic) >= 0, "the server answered a plain hello");
    }

    [Fact]
    public void CertificatesLoadFromPkcs12AndPem()
    {
        Assert.Null(GameServerService.LoadCertificate(new ServerOptions()));

        foreach (var options in new[]
        {
            new ServerOptions { CertificatePath = _certificate.PfxPath, CertificatePassword = TestCertificate.Password },
            new ServerOptions { CertificatePath = _certificate.PemPath, CertificateKeyPath = _certificate.KeyPath },
            new ServerOptions { CertificatePath = _certificate.PemPath, CertificateKeyPath = _certificate.EncryptedKeyPath, CertificatePassword = TestCertificate.Password },
        })
        {
            using var loaded = GameServerService.LoadCertificate(options)!;
            Assert.Equal(_certificate.Thumbprint, loaded.Thumbprint);
            Assert.True(loaded.HasPrivateKey);
        }

        Assert.ThrowsAny<Exception>(() => GameServerService.LoadCertificate(new ServerOptions { CertificatePath = _certificate.PfxPath, CertificatePassword = "wrong" }));
    }

    [Fact]
    public void ACertificateWithoutItsKeyIsRefusedAtStartup()
    {
        // A PKCS#12 file holding only the certificate.
        var path = System.IO.Path.ChangeExtension(_certificate.PfxPath, ".nokey.pfx");

        using (var publicOnly = System.Security.Cryptography.X509Certificates.X509CertificateLoader.LoadCertificateFromFile(_certificate.PemPath))
        {
            System.IO.File.WriteAllBytes(path, publicOnly.Export(System.Security.Cryptography.X509Certificates.X509ContentType.Pkcs12));
        }

        Assert.Throws<InvalidOperationException>(() => GameServerService.LoadCertificate(new ServerOptions { CertificatePath = path }));
    }

    [Fact]
    public void RelativeCertificatePathsAreFromTheContentRoot()
    {
        var root = System.IO.Path.GetTempPath();
        Assert.Equal(System.IO.Path.Combine(root, "certs", "game.pfx"), ServerOptions.Resolve(System.IO.Path.Combine("certs", "game.pfx"), root));
        Assert.Equal(_certificate.PfxPath, ServerOptions.Resolve(_certificate.PfxPath, root));
        Assert.Equal("", ServerOptions.Resolve("", root));
    }

    [Fact]
    public void WithoutItsOwnCertificateTheGamePortUsesTheWebOne()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new System.Collections.Generic.Dictionary<string, string?>
        {
            ["Kestrel:Certificates:Default:Path"] = "web.pfx",
            ["Kestrel:Certificates:Default:Password"] = "web-password",
        }).Build();

        var fallback = new ServerOptions();
        ServerOptions.UseWebCertificate(fallback, configuration);
        Assert.Equal(("web.pfx", "", "web-password"), (fallback.CertificatePath, fallback.CertificateKeyPath, fallback.CertificatePassword));

        var own = new ServerOptions { CertificatePath = "game.pem", CertificateKeyPath = "game.key" };
        ServerOptions.UseWebCertificate(own, configuration);
        Assert.Equal(("game.pem", "game.key", ""), (own.CertificatePath, own.CertificateKeyPath, own.CertificatePassword));

        var none = new ServerOptions();
        ServerOptions.UseWebCertificate(none, new ConfigurationBuilder().Build());
        Assert.Equal("", none.CertificatePath);
    }
}
