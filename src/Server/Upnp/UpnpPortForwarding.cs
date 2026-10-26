using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace YPool.Server.Upnp;

/// <summary>
/// Forwards the server's ports on the router (UPnP), when <see cref="UpnpOptions.Enabled"/>: once the server is
/// listening, the game port and the web port are forwarded to this computer, renewed while the server runs, and
/// removed when it stops. A router without UPnP (or with it turned off) is reported, and the server carries on.
/// </summary>
public sealed class UpnpPortForwarding(
    IOptions<UpnpOptions> options,
    GameServerService game,
    IServer server,
    IHostApplicationLifetime lifetime,
    ILogger<UpnpPortForwarding> log) : BackgroundService
{
    private const string Protocol = "TCP";

    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly List<PortForward> _forwarded = [];
    private UpnpGateway? _gateway;

    /// <summary>What happened, for the status page (null: off).</summary>
    public string? Status { get; private set; }

    /// <summary>The router's public address, once known.</summary>
    public IPAddress? ExternalAddress { get; private set; }

    /// <summary>When to renew a lease of the given seconds (half of it; tests make it shorter).</summary>
    internal Func<int, TimeSpan> RenewAfter { get; set; } = leaseSeconds => TimeSpan.FromSeconds(leaseSeconds / 2.0);

    /// <summary>The ports forwarded now.</summary>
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

        try
        {
            if (!IPEndPoint.TryParse(settings.SearchAddress, out var searchAddress))
            {
                throw new FormatException($"Upnp:SearchAddress '{settings.SearchAddress}' isn't an address and port.");
            }

            if (settings.DescriptionAddress is { Length: > 0 } descriptionAddress)
            {
                _gateway = await UpnpDiscovery.ReadDescriptionAsync(_http, new Uri(descriptionAddress), stoppingToken);

                if (_gateway is null)
                {
                    Status = $"no port forwarding service in {descriptionAddress}";
                    log.LogWarning("Port forwarding: {Address} (Upnp:DescriptionAddress) isn't a router's description with a port forwarding service", descriptionAddress);

                    return;
                }
            }
            else
            {
                var found = await UpnpDiscovery.FindGatewayAsync(_http, searchAddress, TimeSpan.FromSeconds(Math.Max(1, settings.DiscoverySeconds)), stoppingToken);
                _gateway = found.Gateway;

                if (_gateway is null)
                {
                    var answered = found.Answered.Count == 0 ? "nothing answered" : $"answered without port forwarding: {string.Join("; ", found.Answered)}";
                    Status = $"no router found (searched from {string.Join(", ", found.SearchedFrom)}; {answered})";
                    log.LogWarning("Port forwarding: no router found. Searched from {Interfaces}; {Answered}. Check UPnP is on in the router, set "
                        + "Upnp:SearchAddress to the router (e.g. 192.168.1.1:1900) or Upnp:DescriptionAddress to its description, or forward the ports yourself: {Ports}",
                        string.Join(", ", found.SearchedFrom), answered, string.Join(", ", PortsToForward().Select(port => $"TCP {port.Port} ({port.Purpose})")));

                    return;
                }
            }

            log.LogInformation("Port forwarding: found the router's {Service} at {Address}", _gateway.ServiceType, _gateway.ControlAddress);

            var leaseSeconds = Math.Max(0, settings.LeaseMinutes) * 60;

            while (true)
            {
                leaseSeconds = await ForwardAsync(_gateway, settings, leaseSeconds, stoppingToken);

                // Renew at half the lease; a lease that never ends needs no renewing.
                if (leaseSeconds == 0)
                {
                    break;
                }

                await Task.Delay(RenewAfter(leaseSeconds), stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is HttpRequestException or UpnpException or System.Net.Sockets.SocketException or FormatException
            or TaskCanceledException)
        {
            Status = $"failed: {exception.Message}";
            log.LogWarning("Port forwarding failed: {Message}", exception.Message);
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);

        // Taken once: stopping twice (or at once) removes each forwarding once.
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
            catch (Exception exception) when (exception is HttpRequestException or UpnpException or OperationCanceledException)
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

        foreach (var address in server.Features.Get<IServerAddressesFeature>()?.Addresses ?? [])
        {
            if (Uri.TryCreate(address.Replace("://+", "://0.0.0.0", StringComparison.Ordinal).Replace("://*", "://0.0.0.0", StringComparison.Ordinal),
                UriKind.Absolute, out var uri) && !uri.IsLoopback && ports.All(port => port.Port != uri.Port))
            {
                ports.Add(new PortForward(uri.Port, "web"));
            }
        }

        return ports;
    }

    /// <summary>Forwards every port; returns the lease used (0 if the router only keeps forwardings that never end).</summary>
    private async Task<int> ForwardAsync(UpnpGateway gateway, UpnpOptions settings, int leaseSeconds, CancellationToken cancellationToken)
    {
        var client = gateway.LocalAddress();
        var forwarded = new List<PortForward>();
        var failures = new List<string>();

        foreach (var port in PortsToForward())
        {
            try
            {
                try
                {
                    await gateway.AddPortMappingAsync(port.Port, Protocol, client, $"{settings.Description} {port.Purpose}", leaseSeconds, cancellationToken);
                }
                catch (UpnpException refused) when (refused.ErrorCode == UpnpException.OnlyPermanentLeasesSupported && leaseSeconds != 0)
                {
                    leaseSeconds = 0;
                    await gateway.AddPortMappingAsync(port.Port, Protocol, client, $"{settings.Description} {port.Purpose}", leaseSeconds, cancellationToken);
                }

                forwarded.Add(port);
            }
            catch (UpnpException refused)
            {
                var reason = refused.ErrorCode == UpnpException.ConflictInMappingEntry
                    ? "the router already forwards it to another computer"
                    : refused.Message;
                failures.Add($"TCP {port.Port} ({port.Purpose}): {reason}");
            }
        }

        bool firstTime;

        lock (_forwarded)
        {
            firstTime = _forwarded.Count == 0;
            _forwarded.Clear();
            _forwarded.AddRange(forwarded);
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
        var ports = string.Join(", ", forwarded.Select(port => $"{port.Port} ({port.Purpose})"));
        Status = forwarded.Count == 0 ? $"failed: {string.Join("; ", failures)}" : $"TCP {ports} forwarded to {client} on {outside}";

        foreach (var failure in failures)
        {
            log.LogWarning("Port forwarding: couldn't forward {Failure}", failure);
        }

        if (firstTime && forwarded.Count > 0)
        {
            log.LogInformation("Port forwarding: TCP {Ports} forwarded to {Client} by the router ({Service}); players outside this network connect to {Outside}",
                ports, client, gateway.ServiceType, outside);
        }

        return leaseSeconds;
    }

    private Task WhenStartedAsync(CancellationToken cancellationToken)
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lifetime.ApplicationStarted.Register(() => started.TrySetResult());

        return started.Task.WaitAsync(cancellationToken);
    }
}
