using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using YPool.Server.Rooms;
using YPool.Server.Https;
using YPool.Server.Upnp;

namespace YPool.Server.Tests;

/// <summary>Automatic port forwarding (UPnP) against a router on this computer.</summary>
public sealed class UpnpPortForwardingTests : IAsyncLifetime
{
    private readonly FakeRouter _router = new();
    private readonly WrittenLog _log = new();
    private GameServerService _game = null!;

    public async Task InitializeAsync()
    {
        await _router.StartAsync();
        _game = new GameServerService(new FakePersistence(), Options.Create(new ServerOptions { Port = 0, BindAddress = "127.0.0.1" }),
            TimeProvider.System, NullLoggerFactory.Instance);
        await _game.StartAsync(CancellationToken.None);
    }

    public async Task DisposeAsync()
    {
        await _game.StopAsync(CancellationToken.None);
        await _router.DisposeAsync();
    }

    private UpnpPortForwarding Forwarding(string[] webAddresses, Action<UpnpOptions>? configure = null, HttpsOptions? https = null)
    {
        var options = new UpnpOptions { Enabled = true, SearchAddress = _router.SearchAddress.ToString(), DiscoverySeconds = 2 };
        configure?.Invoke(options);

        return new UpnpPortForwarding(Options.Create(options), _game, new FakeWebServer(webAddresses), new StartedLifetime(), _log,
            https is null ? null : Options.Create(https));
    }

    private static async Task UntilAsync(Func<bool> done)
    {
        for (var waited = 0; !done(); waited += 20)
        {
            if (waited > 10_000)
            {
                throw new TimeoutException("condition not reached");
            }

            await Task.Delay(20);
        }
    }

    [Fact]
    public async Task TheRouterIsFoundBySearching()
    {
        using var http = new HttpClient();

        var gateway = (await UpnpDiscovery.FindGatewayAsync(http, _router.SearchAddress, TimeSpan.FromSeconds(2), CancellationToken.None)).Gateway;

        Assert.NotNull(gateway);
        Assert.Equal("urn:schemas-upnp-org:service:WANIPConnection:1", gateway.ServiceType);
        Assert.EndsWith("/ctl/IPConn", gateway.ControlAddress.AbsoluteUri, StringComparison.Ordinal);
        Assert.Equal(IPAddress.Loopback, gateway.LocalAddress());
        Assert.Equal(IPAddress.Parse("203.0.113.7"), await gateway.GetExternalAddressAsync(CancellationToken.None));
        Assert.Contains(_router.Searches, search => search.StartsWith("M-SEARCH * HTTP/1.1\r\n", StringComparison.Ordinal)
            && search.Contains("MAN: \"ssdp:discover\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheGameAndWebPortsAreForwardedWhileTheServerRuns()
    {
        using var forwarding = Forwarding(["http://0.0.0.0:5080"]);
        await forwarding.StartAsync(CancellationToken.None);
        await UntilAsync(() => forwarding.Forwarded.Count == 2);

        var game = _router.Mappings[_game.BoundPort];
        var web = _router.Mappings[5080];

        Assert.Equal(("127.0.0.1", 3600, "YPool game"), game);
        Assert.Equal(("127.0.0.1", 3600, "YPool web"), web);
        Assert.Equal(IPAddress.Parse("203.0.113.7"), forwarding.ExternalAddress);
        Assert.Equal($"TCP {_game.BoundPort} (game), 5080 (web) forwarded to 127.0.0.1 on 203.0.113.7", forwarding.Status);

        // Stopping leaves the router as it was.
        await forwarding.StopAsync(CancellationToken.None);

        Assert.Empty(_router.Mappings);
        Assert.Empty(forwarding.Forwarded);
    }

    [Fact]
    public async Task ForwardingsAreRenewedBeforeTheyRunOut()
    {
        using var forwarding = Forwarding(["http://0.0.0.0:5080"]);
        forwarding.RenewAfter = _ => TimeSpan.FromMilliseconds(100);
        await forwarding.StartAsync(CancellationToken.None);

        await UntilAsync(() => _router.AddCount(_game.BoundPort) >= 3 && _router.AddCount(5080) >= 3);
        await forwarding.StopAsync(CancellationToken.None);

        Assert.Empty(_router.Mappings);
    }

    /// <summary>A router that is away for a while, and has forgotten everything, gets the forwardings again once it is back.</summary>
    [Fact]
    public async Task ForwardingsComeBackWithTheRouter()
    {
        using var forwarding = Forwarding(["http://0.0.0.0:5080"], options => options.DiscoverySeconds = 1);
        forwarding.RenewAfter = _ => TimeSpan.FromMilliseconds(50);
        await forwarding.StartAsync(CancellationToken.None);
        await UntilAsync(() => _router.Mappings.Count == 2);

        _router.IsDown = true;
        await UntilAsync(() => forwarding.Status?.StartsWith("failed: ", StringComparison.Ordinal) == true);
        _router.Mappings.Clear();
        _router.IsDown = false;
        await UntilAsync(() => _router.Mappings.Count == 2 && forwarding.Status?.StartsWith("TCP ", StringComparison.Ordinal) == true);
        await forwarding.StopAsync(CancellationToken.None);

        Assert.Empty(_router.Mappings);
    }

    /// <summary>The server may be up before the router is, or before port forwarding is turned on there.</summary>
    [Fact]
    public async Task ARouterThatWasNotThereAtFirstIsFoundLater()
    {
        _router.IsDown = true;
        using var forwarding = Forwarding([], options => options.DiscoverySeconds = 1);
        forwarding.RenewAfter = _ => TimeSpan.FromMilliseconds(50);
        await forwarding.StartAsync(CancellationToken.None);
        await UntilAsync(() => forwarding.Status?.StartsWith("no router found", StringComparison.Ordinal) == true);

        _router.IsDown = false;
        await UntilAsync(() => forwarding.Forwarded.Count == 1);
        await forwarding.StopAsync(CancellationToken.None);

        Assert.Empty(_router.Mappings);
    }

    [Fact]
    public async Task ARouterThatOnlyKeepsPermanentForwardingsGetsThem()
    {
        _router.OnlyPermanentLeases = true;
        using var forwarding = Forwarding([]);
        forwarding.RenewAfter = _ => TimeSpan.FromMilliseconds(50);
        await forwarding.StartAsync(CancellationToken.None);
        await UntilAsync(() => forwarding.Forwarded.Count == 1);
        Assert.Equal(0, _router.Mappings[_game.BoundPort].Lease);

        // It is asked for again now and then all the same: the router may have been started again.
        _router.Mappings.Clear();
        await UntilAsync(() => _router.Mappings.Count == 1);
        await forwarding.StopAsync(CancellationToken.None);

        Assert.Empty(_router.Mappings);
    }

    /// <summary>What has been forwarded is taken away in the end, also if something went wrong after it.</summary>
    [Fact]
    public async Task NothingIsLeftOnARouterThatHangsUpHalfway()
    {
        _router.PortItHangsUpOn = 5080;
        using var forwarding = Forwarding(["http://0.0.0.0:5080"]);
        await forwarding.StartAsync(CancellationToken.None);
        await UntilAsync(() => forwarding.Status?.StartsWith("failed: ", StringComparison.Ordinal) == true);
        Assert.Equal([_game.BoundPort], _router.Mappings.Keys);

        await forwarding.StopAsync(CancellationToken.None);
        Assert.Empty(_router.Mappings);
    }

    [Fact]
    public async Task ARouterThatRefusesWhatItHasFromUsAlreadyIsNoTrouble()
    {
        _router.OnlyPermanentLeases = true;
        _router.TakesEachOnlyOnce = true;
        _router.TakenPorts.Add(5080);
        using var forwarding = Forwarding(["http://0.0.0.0:5080"]);
        forwarding.RenewAfter = _ => TimeSpan.FromMilliseconds(50);
        await forwarding.StartAsync(CancellationToken.None);
        await UntilAsync(() => _router.AddCount(_game.BoundPort) >= 5);
        Assert.StartsWith($"TCP {_game.BoundPort} (game) forwarded", forwarding.Status, StringComparison.Ordinal);

        await forwarding.StopAsync(CancellationToken.None);
        Assert.Empty(_router.Mappings);
        Assert.DoesNotContain(_router.Calls, call => call.Action == "DeletePortMapping" && call.Arguments["NewExternalPort"] == "5080");
    }

    /// <summary>However long the router is away, and whichever way it fails each time.</summary>
    [Fact]
    public async Task ATroubleGoesInTheLogOnce()
    {
        using var forwarding = Forwarding([], options => options.DiscoverySeconds = 1);
        forwarding.RenewAfter = _ => TimeSpan.FromMilliseconds(20);
        await forwarding.StartAsync(CancellationToken.None);
        await UntilAsync(() => forwarding.Forwarded.Count == 1);

        _router.IsDown = true;
        var searches = _router.Searches.Count;
        await UntilAsync(() => _router.Searches.Count >= searches + 4 * 6);
        Assert.Single(_log.Entries, entry => entry.Contains("no router found", StringComparison.Ordinal));
        Assert.InRange(_log.Entries.Count(entry => entry.StartsWith("Port forwarding failed", StringComparison.Ordinal)), 1, 2);

        _router.IsDown = false;
        await UntilAsync(() => _log.Entries.Count(entry => entry.Contains(" forwarded to ", StringComparison.Ordinal)) == 2);
        await forwarding.StopAsync(CancellationToken.None);
    }

    /// <summary>Anything on the network can answer a search. The server neither stops for it, nor misses the router.</summary>
    [Theory]
    [InlineData("ftp://10.0.0.9/x")]
    [InlineData("urn:x")]
    [InlineData("http://[::1]:9/x")]
    [InlineData("file:///c:/x")]
    public async Task OddAnswersToTheSearchArePassedOver(string address)
    {
        _router.OddAnswer = address;
        using var forwarding = Forwarding([]);
        await forwarding.StartAsync(CancellationToken.None);
        await UntilAsync(() => forwarding.Forwarded.Count == 1);
        await forwarding.StopAsync(CancellationToken.None);
        Assert.True(forwarding.ExecuteTask!.IsCompletedSuccessfully);
    }

    [Theory]
    [InlineData("http://")]
    [InlineData("ftp://127.0.0.1/ctl")]
    [InlineData("http://[::1]:9/ctl")]
    [InlineData("http://127.0.0.1:9/ctl")]
    [InlineData("http://router.invalid/ctl")]
    public async Task ARouterWithAnOddServiceIsTriedAgain(string control)
    {
        _router.ControlAddress = control;
        using var forwarding = Forwarding([], options => options.DescriptionAddress = $"{_router.DescriptionAddress}");
        forwarding.RetryAfter = TimeSpan.FromMilliseconds(50);
        await forwarding.StartAsync(CancellationToken.None);
        await UntilAsync(() => forwarding.Status?.StartsWith("searching", StringComparison.Ordinal) == false);
        Assert.False(forwarding.ExecuteTask!.IsCompleted);

        _router.ControlAddress = "/ctl/IPConn";
        await UntilAsync(() => forwarding.Forwarded.Count == 1);
        await forwarding.StopAsync(CancellationToken.None);
    }

    /// <summary>Many routers name an encoding that doesn't exist.</summary>
    [Fact]
    public async Task ARouterThatMisspellsItsEncodingIsUnderstood()
    {
        _router.ContentType = "text/xml; charset=utf8";
        using var forwarding = Forwarding([]);
        await forwarding.StartAsync(CancellationToken.None);
        await UntilAsync(() => forwarding.Forwarded.Count == 1);
        await forwarding.StopAsync(CancellationToken.None);
    }

    [Theory]
    [InlineData(525_600)]
    [InlineData(int.MaxValue)]
    public async Task ALeaseIsAWeekAtMost(int minutes)
    {
        using var forwarding = Forwarding([], options => options.LeaseMinutes = minutes);
        await forwarding.StartAsync(CancellationToken.None);
        await UntilAsync(() => forwarding.ExternalAddress is not null);
        Assert.Equal(7 * 24 * 60 * 60, _router.Mappings[_game.BoundPort].Lease);
        Assert.False(forwarding.ExecuteTask!.IsCompleted);

        await forwarding.StopAsync(CancellationToken.None);
        Assert.True(forwarding.ExecuteTask!.IsCompletedSuccessfully);
    }

    /// <summary>Settings that can't work are said to be wrong, once: the server runs without port forwarding.</summary>
    [Theory]
    [InlineData("127.0.0.1", "")]
    [InlineData("[ff02::c]:1900", "")]
    [InlineData("239.255.255.250:1900", "fritz.box:49000/igddesc.xml")]
    [InlineData("239.255.255.250:1900", "router")]
    public async Task WrongSettingsAreReported(string search, string description)
    {
        using var forwarding = Forwarding([], options =>
        {
            options.SearchAddress = search;
            options.DescriptionAddress = description;
        });
        await forwarding.StartAsync(CancellationToken.None);
        await forwarding.ExecuteTask!;
        Assert.StartsWith("failed: Upnp:", forwarding.Status, StringComparison.Ordinal);
        Assert.Single(_log.Entries);
        await forwarding.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task APortAnotherComputerHasIsReportedAndTheRestForwarded()
    {
        _router.TakenPorts.Add(5080);
        using var forwarding = Forwarding(["http://0.0.0.0:5080"]);
        await forwarding.StartAsync(CancellationToken.None);
        await UntilAsync(() => forwarding.Forwarded.Count == 1);

        Assert.Equal([_game.BoundPort], _router.Mappings.Keys);
        Assert.DoesNotContain("5080", forwarding.Status);

        await forwarding.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task WithoutARouterTheServerCarriesOn()
    {
        using var nobody = new System.Net.Sockets.UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        using var forwarding = Forwarding([], options =>
        {
            options.SearchAddress = nobody.Client.LocalEndPoint!.ToString()!;
            options.DiscoverySeconds = 1;
        });
        await forwarding.StartAsync(CancellationToken.None);
        await UntilAsync(() => forwarding.Status?.StartsWith("no router found", StringComparison.Ordinal) == true);

        Assert.Contains("nothing answered", forwarding.Status);

        Assert.Empty(forwarding.Forwarded);

        await forwarding.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task TheRouterCanBeGivenByItsDescription()
    {
        using var forwarding = Forwarding([], options =>
        {
            options.SearchAddress = "127.0.0.1:9";
            options.DescriptionAddress = $"{_router.DescriptionAddress}";
        });
        await forwarding.StartAsync(CancellationToken.None);
        await UntilAsync(() => forwarding.Forwarded.Count == 1);

        // No search: straight to the description.
        Assert.Empty(_router.Searches);
        Assert.Equal([_game.BoundPort], _router.Mappings.Keys);

        await forwarding.StopAsync(CancellationToken.None);
    }

    [Fact]
    public void OnlyPortsReachableFromOutsideAreForwarded()
    {
        using var forwarding = Forwarding(["http://localhost:5080", "http://127.0.0.1:5081", "http://[::1]:5082", "http://+:5083", "https://0.0.0.0:5443"]);

        Assert.Equal([new PortForward(_game.BoundPort, "game"), new PortForward(5083, "web"), new PortForward(5443, "web")],
            forwarding.PortsToForward());

        using var gameOnly = Forwarding(["http://0.0.0.0:5080"], options => options.ForwardWebPort = false);

        Assert.Equal([new PortForward(_game.BoundPort, "game")], gameOnly.PortsToForward());
    }

    /// <summary>Let's Encrypt only comes to port 80: the router sends that to the web port, whichever it is.</summary>
    [Fact]
    public async Task Port80IsForwardedToTheWebPortForACertificate()
    {
        using var forwarding = Forwarding(["http://0.0.0.0:5080", "https://0.0.0.0:443"], https: new HttpsOptions { Enabled = true, AcceptLetsEncryptTerms = true });
        await forwarding.StartAsync(CancellationToken.None);
        await UntilAsync(() => forwarding.Forwarded.Count == 4);

        var asked = _router.Calls.Where(call => call.Action == "AddPortMapping")
            .ToDictionary(call => call.Arguments["NewExternalPort"], call => call.Arguments["NewInternalPort"]);
        Assert.Equal(("5080", "5080", "443"), (asked["80"], asked["5080"], asked["443"]));

        await forwarding.StopAsync(CancellationToken.None);
        Assert.Empty(_router.Mappings);

        // Not without a word for Let's Encrypt.
        using var own = Forwarding(["http://0.0.0.0:5080"], https: new HttpsOptions { Enabled = true });
        Assert.Equal([_game.BoundPort, 5080], own.PortsToForward().Select(port => port.Port));
    }

    [Fact]
    public async Task OffByDefault()
    {
        using var forwarding = new UpnpPortForwarding(Options.Create(new UpnpOptions { SearchAddress = _router.SearchAddress.ToString() }), _game,
            new FakeWebServer([]), new StartedLifetime(), NullLogger<UpnpPortForwarding>.Instance);
        await forwarding.StartAsync(CancellationToken.None);
        await Task.Delay(300);

        Assert.Null(forwarding.Status);
        Assert.Empty(_router.Searches);

        await forwarding.StopAsync(CancellationToken.None);
    }
}

/// <summary>The web server's addresses, as Kestrel reports them.</summary>
file sealed class FakeWebServer : IServer
{
    public FakeWebServer(string[] addresses)
    {
        var feature = new ServerAddressesFeature();

        foreach (var address in addresses)
        {
            feature.Addresses.Add(address);
        }

        Features.Set<IServerAddressesFeature>(feature);
    }

    public IFeatureCollection Features { get; } = new FeatureCollection();

    public Task StartAsync<TContext>(IHttpApplication<TContext> application, CancellationToken cancellationToken)
        where TContext : notnull => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public void Dispose()
    {
    }
}

/// <summary>A host that has started.</summary>
file sealed class StartedLifetime : IHostApplicationLifetime
{
    public CancellationToken ApplicationStarted { get; } = new(canceled: true);

    public CancellationToken ApplicationStopping => CancellationToken.None;

    public CancellationToken ApplicationStopped => CancellationToken.None;

    public void StopApplication()
    {
    }
}
