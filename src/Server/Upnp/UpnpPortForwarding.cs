using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using YPool.Server.Https;

namespace YPool.Server.Upnp;

/// <summary>
/// Forwards the server's ports on the router (UPnP), when <see cref="UpnpOptions.Enabled"/>: once the server is
/// listening, the game port and the web port are forwarded to this computer, renewed while the server runs, and
/// removed when it stops. A router without UPnP (or with it turned off) is reported, and the server carries on; it looks again every
/// minute.
/// </summary>
public sealed class UpnpPortForwarding(
    IOptions<UpnpOptions> options,
    GameServerService game,
    IServer server,
    IHostApplicationLifetime lifetime,
    ILogger<UpnpPortForwarding> log,
    IOptions<HttpsOptions>? https = null) : BackgroundService
{
    private const string Protocol = "TCP";

    /// <summary>The longest lease there is (a week).</summary>
    private const int LongestLease = 7 * 24 * 60 * 60;

    /// <summary>As if they had this lease, forwardings without an end are asked for again.</summary>
    private const int NoLease = 60 * 60;

    /// <summary>So many troubles go in the log before one is over.</summary>
    private const int MostTroubles = 10;

    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 1024 * 1024 };
    private readonly List<PortForward> _forwarded = []; // what the router has from us, as far as we know
    private readonly HashSet<string> _troubles = new(StringComparer.Ordinal); // since it last worked
    private string _working = ""; // as last written in the log
    private UpnpGateway? _gateway;
    private Task? _stopped;

    /// <summary>What happened, for the status page (null: off).</summary>
    public string? Status { get; private set; }

    /// <summary>The router's public address, once known.</summary>
    public IPAddress? ExternalAddress { get; private set; }

    /// <summary>When to renew a lease of the given seconds (half of it; tests make it shorter).</summary>
    internal Func<int, TimeSpan> RenewAfter { get; set; } = leaseSeconds => TimeSpan.FromSeconds(leaseSeconds / 2.0);

    /// <summary>When to try again what has failed, unless the lease has to be renewed before then.</summary>
    internal TimeSpan RetryAfter { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>The ports that the router forwards to us.</summary>
    public IReadOnlyList<PortForward> Forwarded
    {
        get
        {
            lock (_forwarded)
            {
                return [.. _forwarded];
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;

        if (!settings.Enabled)
        {
            return;
        }

        Status = "searching for the router";

        // The ports are known once everything is listening.
        await WhenStartedAsync(stoppingToken);

        if (Mistake(settings) is { } mistake)
        {
            Status = $"failed: {mistake}";
            log.LogWarning("Port forwarding failed: {Message}", mistake);

            return;
        }

        try
        {
            await KeepForwardedAsync(settings, stoppingToken);
        }
        catch (Exception) when (stoppingToken.IsCancellationRequested)
        {
            // Whatever it was busy with is cut short.
        }
    }

    /// <summary>What is wrong with the settings, if anything: trying again wouldn't help.</summary>
    private static string? Mistake(UpnpOptions settings)
    {
        if (settings.DescriptionAddress is { Length: > 0 } address)
        {
            return Uri.TryCreate(address, UriKind.Absolute, out var description) && UpnpDiscovery.CanReach(description)
                ? null
                : $"Upnp:DescriptionAddress '{address}' isn't an address such as http://192.168.1.1:5000/rootDesc.xml.";
        }

        return IPEndPoint.TryParse(settings.SearchAddress, out var search) && search.AddressFamily == AddressFamily.InterNetwork && search.Port != 0
            ? null
            : $"Upnp:SearchAddress '{settings.SearchAddress}' isn't an address and port such as 192.168.1.1:1900.";
    }

    /// <summary>
    /// Forwards the ports, and renews that for as long as the server runs. Whatever goes wrong is tried again: a router that has been
    /// started again has forgotten the forwardings, and may answer at another address.
    /// </summary>
    private async Task KeepForwardedAsync(UpnpOptions settings, CancellationToken stoppingToken)
    {
        var leaseSeconds = (int)Math.Clamp(settings.LeaseMinutes * 60L, 0, LongestLease);
        var isForwarded = false;

        while (true)
        {
            try
            {
                if (!isForwarded)
                {
                    // One that doesn't answer a search may still answer where it was.
                    _gateway = await FindRouterAsync(settings, stoppingToken) ?? _gateway;
                }

                if (_gateway is not null)
                {
                    (leaseSeconds, isForwarded) = await ForwardAsync(_gateway, settings, leaseSeconds, stoppingToken);
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // Whatever a router, or anything else on the network, may answer: the server carries on without it.
                isForwarded = false;
                Status = $"failed: {exception.Message}";

                if (IsNews(exception.Message))
                {
                    log.LogWarning("Port forwarding failed: {Message}. It is tried again until it works", exception.Message);
                }
            }

            // Renew at half the lease. One that never ends is asked for again too, in case the router has forgotten it.
            var renewAfter = RenewAfter(leaseSeconds == 0 ? NoLease : leaseSeconds);
            await Task.Delay(isForwarded || renewAfter < RetryAfter ? renewAfter : RetryAfter, stoppingToken);
        }
    }

    /// <summary>What is wrong goes in the log once until it is over, however often it is tried again.</summary>
    private bool IsNews(string trouble) => _troubles.Count < MostTroubles && _troubles.Add(trouble);

    private async Task<UpnpGateway?> FindRouterAsync(UpnpOptions settings, CancellationToken cancellationToken)
    {
        UpnpGateway? gateway;

        if (settings.DescriptionAddress is { Length: > 0 } descriptionAddress)
        {
            gateway = await UpnpDiscovery.ReadDescriptionAsync(_http, new Uri(descriptionAddress), cancellationToken);

            if (gateway is null)
            {
                Status = $"no port forwarding service in {descriptionAddress}";

                if (IsNews(Status))
                {
                    log.LogWarning("Port forwarding: {Address} (Upnp:DescriptionAddress) isn't a router's description with a port forwarding service", descriptionAddress);
                }

                return null;
            }
        }
        else
        {
            var found = await UpnpDiscovery.FindGatewayAsync(_http, IPEndPoint.Parse(settings.SearchAddress),
                TimeSpan.FromSeconds(Math.Clamp(settings.DiscoverySeconds, 1, 60)), cancellationToken);
            gateway = found.Gateway;

            if (gateway is null)
            {
                var answered = found.Answered.Count == 0 ? "nothing answered" : $"answered without port forwarding: {string.Join("; ", found.Answered)}";
                Status = $"no router found (searched from {string.Join(", ", found.SearchedFrom)}; {answered})";

                if (IsNews("no router found"))
                {
                    log.LogWarning("Port forwarding: no router found. Searched from {Interfaces}; {Answered}. Check UPnP is on in the router, set "
                        + "Upnp:SearchAddress to the router (e.g. 192.168.1.1:1900) or Upnp:DescriptionAddress to its description, or forward the ports yourself: {Ports}",
                        string.Join(", ", found.SearchedFrom), answered, string.Join(", ", PortsToForward().Select(port => $"TCP {port.Port} ({port.Purpose})")));
                }

                return null;
            }
        }

        if (gateway.ControlAddress != _gateway?.ControlAddress)
        {
            log.LogInformation("Port forwarding: found the router's {Service} at {Address}", gateway.ServiceType, gateway.ControlAddress);
        }

        return gateway;
    }

    /// <summary>
    /// Takes the forwardings away. Asked twice (by the application, and by whoever hosts it), it does so once, and both wait for that.
    /// </summary>
    public override Task StopAsync(CancellationToken cancellationToken)
    {
        lock (_forwarded)
        {
            return _stopped ??= StopOnceAsync(cancellationToken);
        }
    }

    private async Task StopOnceAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        PortForward[] forwards;

        lock (_forwarded)
        {
            forwards = [.. _forwarded];
            _forwarded.Clear();
        }

        if (_gateway is null || forwards.Length == 0)
        {
            return;
        }

        // Leave the router as it was.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));

        foreach (var forward in forwards)
        {
            try
            {
                await _gateway.DeletePortMappingAsync(forward.Port, Protocol, timeout.Token);
                log.LogInformation("Port forwarding: removed TCP {Port} ({Purpose})", forward.Port, forward.Purpose);
            }
            catch (Exception exception)
            {
                log.LogWarning("Port forwarding: couldn't remove TCP {Port}: {Message}", forward.Port, exception.Message);
            }
        }

        Status = "forwardings removed (the server stopped)";
    }

    public override void Dispose()
    {
        _http.Dispose();
        base.Dispose();
    }

    /// <summary>The ports to forward: the game port, and the web server's ports unless it only listens on this computer.</summary>
    public IReadOnlyList<PortForward> PortsToForward()
    {
        var ports = new List<PortForward> { new(game.BoundPort, "game") };

        if (!options.Value.ForwardWebPort)
        {
            return ports;
        }

        int? plain = null;

        foreach (var address in server.Features.Get<IServerAddressesFeature>()?.Addresses ?? [])
        {
            if (Uri.TryCreate(address.Replace("://+", "://0.0.0.0", StringComparison.Ordinal).Replace("://*", "://0.0.0.0", StringComparison.Ordinal),
                UriKind.Absolute, out var uri) && !uri.IsLoopback && ports.All(port => port.Port != uri.Port))
            {
                ports.Add(new PortForward(uri.Port, "web"));
                plain ??= uri.Scheme == Uri.UriSchemeHttp ? uri.Port : null;
            }
        }

        // Let's Encrypt comes to port 80 and no other. Whoever else does is sent on to HTTPS.
        if (https?.Value is { Enabled: true, AcceptLetsEncryptTerms: true } && plain is not null
            && ports.All(port => port.Port != CertificateRenewal.ChallengePort))
        {
            ports.Add(new PortForward(CertificateRenewal.ChallengePort, "certificate", plain));
        }

        return ports;
    }

    /// <summary>
    /// Forwards every port. Gives the lease used (0 if the router only keeps forwardings that never end), and whether that worked for all.
    /// </summary>
    private async Task<(int LeaseSeconds, bool IsForwarded)> ForwardAsync(UpnpGateway gateway, UpnpOptions settings, int leaseSeconds, CancellationToken cancellationToken)
    {
        var client = gateway.LocalAddress();
        var working = new List<PortForward>();
        var failures = new List<string>();

        foreach (var port in PortsToForward())
        {
            try
            {
                leaseSeconds = await AddAsync(gateway, port, client, $"{settings.Description} {port.Purpose}", leaseSeconds, cancellationToken);
                working.Add(port);
                Keep(port, isForwarded: true);
            }
            catch (UpnpException refused) when (refused.ErrorCode == UpnpException.ConflictInMappingEntry)
            {
                // Some refuse what they have already.
                var holder = await gateway.GetClientOfAsync(port.Port, Protocol, cancellationToken);

                if (holder == client.ToString())
                {
                    working.Add(port);
                    Keep(port, isForwarded: true);

                    continue;
                }

                if (holder is { Length: > 0 })
                {
                    Keep(port, isForwarded: false);
                }

                failures.Add($"TCP {port.Port} ({port.Purpose}): the router already forwards it to another computer");
            }
            catch (UpnpException refused)
            {
                // It may still have it from before.
                failures.Add($"TCP {port.Port} ({port.Purpose}): {refused.Message}");
            }
        }

        try
        {
            ExternalAddress = await gateway.GetExternalAddressAsync(cancellationToken) ?? ExternalAddress;
        }
        catch (UpnpException)
        {
            // Some routers don't say; the forwarding works anyway.
        }

        var outside = ExternalAddress?.ToString() ?? "the router's public address";
        var ports = string.Join(", ", working.Select(port => $"{port.Port} ({port.Purpose})"));
        var trouble = string.Join("; ", failures);
        Status = working.Count == 0 ? $"failed: {trouble}" : $"TCP {ports} forwarded to {client} on {outside}";

        if (failures.Count > 0 && IsNews(trouble))
        {
            log.LogWarning("Port forwarding: couldn't forward {Failures}", trouble);
        }

        // That it works goes in the log once too, and again once a trouble is over.
        if (working.Count > 0 && (ports != _working || (failures.Count == 0 && _troubles.Count > 0)))
        {
            _working = ports;
            log.LogInformation("Port forwarding: TCP {Ports} forwarded to {Client} by the router ({Service}); players outside this network connect to {Outside}",
                ports, client, gateway.ServiceType, outside);
        }

        if (failures.Count == 0)
        {
            _troubles.Clear();
        }

        return (leaseSeconds, failures.Count == 0);
    }

    /// <summary>Asks for one forwarding, without an end if the router has no others. Gives its lease.</summary>
    private static async Task<int> AddAsync(UpnpGateway gateway, PortForward port, IPAddress client, string description, int leaseSeconds,
        CancellationToken cancellationToken)
    {
        try
        {
            await gateway.AddPortMappingAsync(port.Port, port.Inside ?? port.Port, Protocol, client, description, leaseSeconds, cancellationToken);

            return leaseSeconds;
        }
        catch (UpnpException refused) when (refused.ErrorCode == UpnpException.OnlyPermanentLeasesSupported && leaseSeconds != 0)
        {
            await gateway.AddPortMappingAsync(port.Port, port.Inside ?? port.Port, Protocol, client, description, 0, cancellationToken);

            return 0;
        }
    }

    /// <summary>Notes at once what the router has from us, so that it is taken away when the server stops, whatever happens until then.</summary>
    private void Keep(PortForward port, bool isForwarded)
    {
        lock (_forwarded)
        {
            _forwarded.Remove(port);

            if (isForwarded)
            {
                _forwarded.Add(port);
            }
        }
    }

    private Task WhenStartedAsync(CancellationToken cancellationToken)
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lifetime.ApplicationStarted.Register(() => started.TrySetResult());

        return started.Task.WaitAsync(cancellationToken);
    }
}
