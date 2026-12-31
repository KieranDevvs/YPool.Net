using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using YPool.Client.Core.Accounts;
using YPool.Client.Core.Transport;
using YPool.Data.Tests;
using YPool.Server.Https;

namespace YPool.Server.Tests;

/// <summary>The whole server with encryption, on real ports: with a certificate it makes itself, and with one it orders.</summary>
public sealed class HttpsTests(SqliteFixture database) : IClassFixture<SqliteFixture>, IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"ypool-https-{Guid.NewGuid():N}");
    private readonly int _port = FreePort();
    private readonly int _plainPort = FreePort();

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();

        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private WebApplicationFactory<Program> Start(params (string Key, string Value)[] settings)
    {
        var server = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            (string, string)[] all =
            [
                ("Database:Provider", "Sqlite"), ("ConnectionStrings:YPool", database.ConnectionString), ("Server:Port", "0"), ("Server:BindAddress", "127.0.0.1"),
                ("Upnp:Enabled", "false"), ("WebClient:Enabled", "false"), ("Urls", $"http://127.0.0.1:{_plainPort}"), ("Https:Enabled", "true"),
                ("Https:Port", $"{_port}"), ("Https:Folder", _folder), .. settings,
            ];

            foreach (var (key, value) in all)
            {
                host.UseSetting(key, value);
            }
        });
        server.UseKestrel();
        server.StartServer();

        return server;
    }

    private static HttpClient Client(RemoteCertificateValidationCallback accept) =>
        new(new SocketsHttpHandler { AllowAutoRedirect = false, SslOptions = { RemoteCertificateValidationCallback = accept } });

    /// <summary>The certificate that the web side shows, and those it sends along.</summary>
    private async Task<(X509Certificate2 Certificate, X509Chain Chain)> ShownAsync(int port)
    {
        X509Certificate2? shown = null;
        X509Chain? with = null;
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, port);
        await using var tls = new SslStream(client.GetStream(), false, (_, certificate, chain, _) =>
        {
            shown = X509CertificateLoader.LoadCertificate(certificate!.GetRawCertData());
            with = new X509Chain();
            with.ChainPolicy.ExtraStore.AddRange(chain!.ChainPolicy.ExtraStore);

            return true;
        });
        await tls.AuthenticateAsClientAsync("whoever");

        return (shown!, with!);
    }

    private static async Task UntilAsync(Func<bool> isSo, string what)
    {
        for (var waited = 0; !isSo(); waited += 50)
        {
            Assert.True(waited < 20_000, $"never came: {what}");
            await Task.Delay(50);
        }
    }

    [SkippableFact]
    public async Task WithoutACertificateItMakesItsOwnWhichAFingerprintVouchesFor()
    {
        Skip.IfNot(database.Available, database.SkipReason);
        string fingerprint;

        await using (var server = Start(("Https:Name", "203.0.113.7")))
        {
            fingerprint = server.Services.GetRequiredService<ServerCertificates>().Fingerprint;
            var address = $"https://127.0.0.1:{_port}/";

            // Nobody vouches for it, so a client that isn't told anything refuses it, and so does one that expects another.
            using (var stranger = new HttpClient())
            {
                await Assert.ThrowsAsync<HttpRequestException>(() => stranger.GetStringAsync(address));
            }

            using (var misled = Client(CertificatePin.Accept(new string('0', 64))))
            {
                await Assert.ThrowsAsync<HttpRequestException>(() => misled.GetStringAsync(address));
            }

            using var friend = Client(CertificatePin.Accept(string.Join(':', fingerprint.Chunk(2).Select(pair => new string(pair).ToLowerInvariant()))));
            Assert.Contains("HTTPS: on port", await friend.GetStringAsync(address));

            // The browser client's socket, and the game port.
            using var socket = new ClientWebSocket();
            socket.Options.RemoteCertificateValidationCallback = CertificatePin.Accept(fingerprint);
            await socket.ConnectAsync(new Uri($"wss://127.0.0.1:{_port}/game"), CancellationToken.None);
            var game = server.Services.GetRequiredService<GameServerService>();
            Assert.True(game.UsesTls);
            await using var transport = await new TcpTransportFactory { UseTls = true, CertificateValidation = CertificatePin.Accept(fingerprint) }
                .ConnectAsync("127.0.0.1", game.BoundPort);

            // Whoever only wants encryption needs no fingerprint.
            using var trusting = Client(CertificatePin.Accept("any"));
            Assert.Contains("HTTPS: on port", await trusting.GetStringAsync(address));
            await using var anyServer = await new TcpTransportFactory { UseTls = true, CertificateValidation = CertificatePin.Accept(CertificatePin.Any) }
                .ConnectAsync("127.0.0.1", game.BoundPort);

            var (certificate, _) = await ShownAsync(_port);
            Assert.True(certificate.MatchesHostname("203.0.113.7", allowCommonName: false));
            Assert.True(certificate.MatchesHostname("localhost", allowCommonName: false));
        }

        // Another start, and another name: the same key, so players needn't be told anything new.
        await using (var server = Start(("Https:Name", "pool.example.com")))
        {
            Assert.Equal(fingerprint, server.Services.GetRequiredService<ServerCertificates>().Fingerprint);
            Assert.True((await ShownAsync(_port)).Certificate.MatchesHostname("pool.example.com", allowCommonName: false));
        }
    }

    /// <summary>The first server at an address is trusted, and from then on no other there, whether on the web side or the game port.</summary>
    [SkippableFact]
    public async Task ARememberedServerCantBeSwappedForAnother()
    {
        Skip.IfNot(database.Available, database.SkipReason);
        var file = Path.Combine(_folder, "client", "known-servers.txt");
        var said = new List<string>();
        var address = new Uri($"https://127.0.0.1:{_port}/");
        var gamePort = FreePort();
        var game = ("Server:Port", $"{gamePort}");

        // A new start of the client each time: all it has is the file.
        async Task ConnectAsync()
        {
            var servers = new KnownServers(file, said.Add);
            using var http = new HttpClient(servers.Handler(address));
            Assert.Contains("HTTPS: on port", await http.GetStringAsync(address));
            await using var transport = await new TcpTransportFactory { UseTls = true, CertificateValidation = servers.At("127.0.0.1", gamePort) }
                .ConnectAsync("127.0.0.1", gamePort);
        }

        await using (Start(game))
        {
            await ConnectAsync();
            Assert.Equal(2, File.ReadAllLines(file).Length);
            Assert.Equal(2, said.Count);
        }

        // The same server after a restart, with a new certificate for another name.
        await using (Start(game, ("Https:Name", "203.0.113.7")))
        {
            await ConnectAsync();
            Assert.Equal(2, said.Count);
        }

        var before = File.ReadAllText(file);
        var otherKey = ("Https:Folder", Path.Combine(_folder, "other"));

        await using (Start(game, otherKey))
        {
            var servers = new KnownServers(file, said.Add);
            using var http = new HttpClient(servers.Handler(address));
            var refused = await new AccountClient(http, new Uri(address, "login"), new Uri(address, "register"), new Uri(address, "change"), new Uri(address, "reset"))
                .LoginAsync("somebody", "their password");
            Assert.Equal((false, "This isn't the server from last time"), (refused.Success, refused.Message));
            await Assert.ThrowsAsync<AuthenticationException>(async () => await new TcpTransportFactory
            {
                UseTls = true, CertificateValidation = servers.At("127.0.0.1", gamePort),
            }.ConnectAsync("127.0.0.1", gamePort));
            Assert.Equal(before, File.ReadAllText(file));
            Assert.All(said.Skip(2), line => Assert.Contains("isn't the one from last time", line));

            // Its owner says that it is right.
            File.Delete(file);
            await ConnectAsync();
        }
    }

    [SkippableTheory]
    [InlineData("203.0.113.7", "ip", "shortlived")]
    [InlineData("Pool.Example.com", "dns", null)]
    public async Task ItOrdersACertificateForAnAddressOrADomain(string name, string kind, string? profile)
    {
        Skip.IfNot(database.Available, database.SkipReason);
        await using var authority = new FakeCertificateAuthority { Visits = new Uri($"http://127.0.0.1:{_plainPort}/"), BadNonces = 2 };
        await authority.StartAsync();
        (string, string)[] settings = [("Https:Name", name), ("Https:AcceptLetsEncryptTerms", "true"), ("Https:Directory", authority.Directory)];

        await using (var server = Start(settings))
        {
            var certificates = server.Services.GetRequiredService<ServerCertificates>();
            await UntilAsync(() => certificates.Status.Contains("Let's Encrypt", StringComparison.Ordinal), "a trusted certificate");
            Assert.Equal((kind, name.ToLowerInvariant(), profile), Assert.Single(authority.Orders));

            // The same on both ports, with the one in between that a client can't do without.
            foreach (var port in new[] { _port, server.Services.GetRequiredService<GameServerService>().BoundPort })
            {
                var (certificate, chain) = await ShownAsync(port);
                Assert.True(certificate.MatchesHostname(name, allowCommonName: false));
                Assert.True(authority.Trusts(certificate, chain));
            }

            // Half of its six days are left when the next is due.
            Assert.InRange(certificates.TrustedRenewal!.Value - DateTime.UtcNow, TimeSpan.FromHours(78), TimeSpan.FromHours(80));
        }

        // It is kept: another start orders nothing.
        await using (var server = Start(settings))
        {
            Assert.True(authority.Trusts((await ShownAsync(_port)).Certificate, (await ShownAsync(_port)).Chain));
            await server.Services.GetRequiredService<CertificateRenewal>().LookAsync(CancellationToken.None);
            Assert.Single(authority.Orders);
        }

        // One that is due is ordered again.
        authority.Lifetime = TimeSpan.FromHours(1.5);
        File.Delete(Path.Combine(_folder, "trusted.pem"));

        await using (var server = Start(settings))
        {
            await UntilAsync(() => server.Services.GetRequiredService<ServerCertificates>().Status.Contains("Let's Encrypt", StringComparison.Ordinal), "the short one");
            authority.Lifetime = TimeSpan.FromHours(160);
            await server.Services.GetRequiredService<CertificateRenewal>().LookAsync(CancellationToken.None);
            Assert.Equal(3, authority.Orders.Count);
        }
    }

    [SkippableFact]
    public async Task WhenNoneCanBeHadItGoesOnWithItsOwnAndDoesntAskAgainAtOnce()
    {
        Skip.IfNot(database.Available, database.SkipReason);
        await using var authority = new FakeCertificateAuthority();
        await authority.StartAsync();
        await using var server = Start(("Https:Name", "203.0.113.7"), ("Https:AcceptLetsEncryptTerms", "true"), ("Https:Directory", authority.Directory));
        await UntilAsync(() => !authority.Orders.IsEmpty, "an order");
        await Task.Delay(500);
        await server.Services.GetRequiredService<CertificateRenewal>().LookAsync(CancellationToken.None);

        Assert.Single(authority.Orders);
        Assert.Contains("of its own making", server.Services.GetRequiredService<ServerCertificates>().Status);
        Assert.NotNull((await ShownAsync(_port)).Certificate);
    }

    [SkippableTheory]
    [InlineData("203.0.113.7", "")]
    [InlineData("192.168.1.5", "true")]
    [InlineData("poolserver", "true")]
    public async Task NothingIsOrderedWithoutAWordOrForAPrivateName(string name, string accept)
    {
        Skip.IfNot(database.Available, database.SkipReason);
        await using var authority = new FakeCertificateAuthority { Visits = new Uri($"http://127.0.0.1:{_plainPort}/") };
        await authority.StartAsync();
        await using var server = Start([("Https:Name", name), ("Https:Directory", authority.Directory), .. accept == "true" ? new[] { ("Https:AcceptLetsEncryptTerms", accept) } : []]);
        await server.Services.GetRequiredService<CertificateRenewal>().LookAsync(CancellationToken.None);

        Assert.Empty(authority.Orders);
    }

    /// <summary>A certificate of the owner's, such as another program renews.</summary>
    [SkippableFact]
    public async Task TheSettingsCertificateIsReadAgainWhenItChanges()
    {
        Skip.IfNot(database.Available, database.SkipReason);
        using var first = new TestCertificate();
        using var second = new TestCertificate();
        await using var server = Start(("Server:CertificatePath", first.PfxPath), ("Server:CertificatePassword", TestCertificate.Password));
        Assert.Equal(first.Thumbprint, (await ShownAsync(_port)).Certificate.Thumbprint);

        File.Copy(second.PfxPath, first.PfxPath, overwrite: true);
        File.SetLastWriteTimeUtc(first.PfxPath, DateTime.UtcNow.AddMinutes(1));
        await server.Services.GetRequiredService<CertificateRenewal>().LookAsync(CancellationToken.None);
        Assert.Equal(second.Thumbprint, (await ShownAsync(_port)).Certificate.Thumbprint);

        // Half a file: the one from before goes on.
        File.WriteAllText(first.PfxPath, "half");
        File.SetLastWriteTimeUtc(first.PfxPath, DateTime.UtcNow.AddMinutes(2));
        await server.Services.GetRequiredService<CertificateRenewal>().LookAsync(CancellationToken.None);
        Assert.Equal(second.Thumbprint, (await ShownAsync(_port)).Certificate.Thumbprint);
        Assert.False(Directory.Exists(_folder));
    }

    /// <summary>
    /// A connection from another computer can't be made here, so this goes through the pipeline with an address made up.
    /// </summary>
    [SkippableTheory]
    [InlineData("198.51.100.9", "203.0.113.7:5080", false)]
    [InlineData("192.168.1.1", "203.0.113.7:5080", false)]
    [InlineData("192.168.1.1", "pool.example.com", false)]
    [InlineData("192.168.1.9", "192.168.1.5:5080", true)]
    [InlineData("127.0.0.1", "203.0.113.7", true)]
    public async Task WhoeverComesFromOutsideWithoutEncryptionIsSentToIt(string from, string host, bool mayGoOn)
    {
        Skip.IfNot(database.Available, database.SkipReason);
        await using var server = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            foreach (var (key, value) in new[]
            {
                ("Database:Provider", "Sqlite"), ("ConnectionStrings:YPool", database.ConnectionString), ("Server:Port", "0"), ("Server:BindAddress", "127.0.0.1"),
                ("Upnp:Enabled", "false"), ("WebClient:Enabled", "false"), ("Https:Enabled", "true"), ("Https:Name", "pool.example.com"),
                ("Https:Port", "8443"), ("Https:Folder", _folder),
            })
            {
                builder.UseSetting(key, value);
            }
        });

        async Task<(int Status, string? Location)> AskAsync(string method, string path)
        {
            var context = await server.Server.SendAsync(http =>
            {
                http.Connection.RemoteIpAddress = IPAddress.Parse(from);
                http.Request.Method = method;
                http.Request.Scheme = "http";
                http.Request.Host = new Microsoft.AspNetCore.Http.HostString(host);
                http.Request.Path = path;
                http.Request.QueryString = new Microsoft.AspNetCore.Http.QueryString("?a=b");
            });

            return (context.Response.StatusCode, context.Response.Headers.Location);
        }

        var (status, location) = await AskAsync("GET", "/");
        Assert.Equal(mayGoOn ? (200, null) : (302, $"https://{host.Split(':')[0]}:8443/?a=b"), (status, location));
        Assert.Equal(mayGoOn ? 400 : 403, (await AskAsync("POST", "/applet/login")).Status);

        // Let's Encrypt is answered whoever it is.
        server.Services.GetRequiredService<AcmeChallenges>().Add("token", "answer");
        Assert.Equal(200, (await AskAsync("GET", "/.well-known/acme-challenge/token")).Status);
        Assert.Equal(404, (await AskAsync("GET", "/.well-known/acme-challenge/other")).Status);
    }
}
