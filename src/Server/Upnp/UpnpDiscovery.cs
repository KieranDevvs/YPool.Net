using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace YPool.Server.Upnp;

/// <summary>
/// Finds the router's port forwarding service: an SSDP search, then the description each answering device serves,
/// for its <c>WANIPConnection</c> or <c>WANPPPConnection</c> service. A multicast search goes out of every network
/// interface (a computer with virtual adapters, such as Hyper-V's or WSL's, would otherwise send it to one of
/// those) and straight to each interface's gateway; if nothing answers, the description addresses common routers
/// use are tried on each gateway.
/// </summary>
public static class UpnpDiscovery
{
    /// <summary>The services that forward ports, preferred first.</summary>
    private static readonly string[] ServiceTypes =
    [
        "urn:schemas-upnp-org:service:WANIPConnection:2",
        "urn:schemas-upnp-org:service:WANIPConnection:1",
        "urn:schemas-upnp-org:service:WANPPPConnection:1",
    ];

    /// <summary>What the search asks for: routers answer one or other of these.</summary>
    private static readonly string[] SearchTargets =
    [
        "urn:schemas-upnp-org:device:InternetGatewayDevice:1",
        "urn:schemas-upnp-org:device:InternetGatewayDevice:2",
        .. ServiceTypes,
        "upnp:rootdevice",
    ];

    /// <summary>Where common routers keep their description, tried on each gateway when the search finds nothing.</summary>
    private static readonly string[] CommonDescriptions =
    [
        "http://{0}:5000/rootDesc.xml", // miniupnpd (most home routers)
        "http://{0}:49000/igddesc.xml", // AVM FRITZ!Box
        "http://{0}:1900/rootDesc.xml",
        "http://{0}:1780/InternetGatewayDevice.xml",
    ];

    /// <summary>
    /// The first gateway found within <paramref name="timeout"/>, or none. The search goes to
    /// <paramref name="searchAddress"/>: the SSDP multicast address (then from every interface, and to their
    /// gateways), or one router's address.
    /// </summary>
    public static async Task<UpnpDiscoveryResult> FindGatewayAsync(HttpClient http, IPEndPoint searchAddress, TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var multicast = IsMulticast(searchAddress.Address);
        var interfaces = multicast ? LocalInterfaces() : [];
        var sockets = new List<UdpClient>();
        var searchedFrom = new List<string>();
        var answered = new List<string>();

        try
        {
            if (multicast && interfaces.Count > 0)
            {
                foreach (var (name, address, _) in interfaces)
                {
                    try
                    {
                        var socket = new UdpClient(new IPEndPoint(address, 0));
                        socket.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, address.GetAddressBytes());
                        sockets.Add(socket);
                        searchedFrom.Add($"{address} ({name})");
                    }
                    catch (SocketException)
                    {
                        // An interface that can't be used (it went down, or doesn't take multicast).
                    }
                }
            }
            else
            {
                sockets.Add(new UdpClient(AddressFamily.InterNetwork));
                searchedFrom.Add("the default interface");
            }

            var waitSeconds = Math.Clamp((int)timeout.TotalSeconds, 1, 5);

            for (var index = 0; index < sockets.Count; index++)
            {
                var destinations = new List<IPEndPoint> { searchAddress };

                // Routers also answer a search sent straight to them.
                if (multicast && index < interfaces.Count)
                {
                    destinations.AddRange(interfaces[index].Gateways.Select(gateway => new IPEndPoint(gateway, 1900)));
                }

                foreach (var destination in destinations)
                {
                    foreach (var target in SearchTargets)
                    {
                        var search = Encoding.ASCII.GetBytes($"M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: {waitSeconds}\r\nST: {target}\r\n\r\n");

                        try
                        {
                            await sockets[index].SendAsync(search, destination, cancellationToken);
                        }
                        catch (SocketException)
                        {
                            // No route from this interface; the others may reach it.
                        }
                    }
                }
            }

            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(timeout);
            var answers = Channel.CreateUnbounded<Uri>();
            var listening = sockets.Select(socket => ListenAsync(socket, answers.Writer, deadline.Token)).ToArray();
            _ = Task.WhenAll(listening).ContinueWith(_ => answers.Writer.TryComplete(), TaskScheduler.Default);
            var seen = new HashSet<Uri>();

            // Try each new device's description as its answer arrives.
            try
            {
                await foreach (var location in answers.Reader.ReadAllAsync(deadline.Token))
                {
                    if (!seen.Add(location))
                    {
                        continue;
                    }

                    if (await ReadDescriptionAsync(http, location, deadline.Token) is { } gateway)
                    {
                        return new UpnpDiscoveryResult(gateway, searchedFrom, answered);
                    }

                    answered.Add($"{location} (no port forwarding service)");
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // The time's up.
            }

            // Nothing answered with a gateway: try where common routers keep their description.
            foreach (var gateway in interfaces.SelectMany(item => item.Gateways).Distinct())
            {
                foreach (var pattern in CommonDescriptions)
                {
                    using var probeTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    probeTimeout.CancelAfter(TimeSpan.FromSeconds(2));
                    var location = new Uri(string.Format(System.Globalization.CultureInfo.InvariantCulture, pattern, gateway));

                    try
                    {
                        if (await ReadDescriptionAsync(http, location, probeTimeout.Token) is { } found)
                        {
                            return new UpnpDiscoveryResult(found, searchedFrom, answered);
                        }
                    }
                    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                    {
                        // Nothing there.
                    }
                }
            }

            return new UpnpDiscoveryResult(null, searchedFrom, answered);
        }
        finally
        {
            foreach (var socket in sockets)
            {
                socket.Dispose();
            }
        }
    }

    /// <summary>The port forwarding service in the device description at <paramref name="location"/>, if it has one.</summary>
    public static async Task<UpnpGateway?> ReadDescriptionAsync(HttpClient http, Uri location, CancellationToken cancellationToken)
    {
        XDocument description;

        if (!CanReach(location))
        {
            return null;
        }

        try
        {
            description = UpnpGateway.Parse(await http.GetByteArrayAsync(location, cancellationToken));
        }
        catch (Exception exception) when (exception is HttpRequestException or System.Xml.XmlException)
        {
            return null;
        }

        var services = description.Descendants().Where(element => element.Name.LocalName == "service").ToArray();
        var baseAddress = description.Descendants().FirstOrDefault(element => element.Name.LocalName == "URLBase")?.Value is { Length: > 0 } urlBase
            && Uri.TryCreate(urlBase, UriKind.Absolute, out var parsedBase) ? parsedBase : location;

        foreach (var serviceType in ServiceTypes)
        {
            var service = services.FirstOrDefault(element => Child(element, "serviceType") == serviceType);

            if (service is not null && Child(service, "controlURL") is { Length: > 0 } control && Uri.TryCreate(baseAddress, control, out var address)
                && CanReach(address))
            {
                return new UpnpGateway(http, address, serviceType);
            }
        }

        return null;
    }

    /// <summary>Anything on the network can answer a search, with any address: routers are asked over HTTP, and IPv4.</summary>
    internal static bool CanReach(Uri address) =>
        (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps) && address.HostNameType is UriHostNameType.IPv4 or UriHostNameType.Dns;

    /// <summary>The interfaces that are up (not loopback), with their IPv4 address and gateways.</summary>
    private static List<(string Name, IPAddress Address, IPAddress[] Gateways)> LocalInterfaces()
    {
        var result = new List<(string, IPAddress, IPAddress[])>();

        foreach (var networkInterface in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (networkInterface.OperationalStatus != OperationalStatus.Up || networkInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback)
            {
                continue;
            }

            IPInterfaceProperties properties;

            try
            {
                properties = networkInterface.GetIPProperties();
            }
            catch (NetworkInformationException)
            {
                continue;
            }

            var gateways = properties.GatewayAddresses.Select(gateway => gateway.Address)
                .Where(gateway => gateway.AddressFamily == AddressFamily.InterNetwork && !gateway.Equals(IPAddress.Any)).ToArray();

            foreach (var unicast in properties.UnicastAddresses.Where(unicast => unicast.Address.AddressFamily == AddressFamily.InterNetwork))
            {
                result.Add((networkInterface.Name, unicast.Address, gateways));
            }
        }

        // Interfaces with a gateway (the ones that reach a router) first.
        return [.. result.OrderBy(item => item.Item3.Length == 0)];
    }

    private static async Task ListenAsync(UdpClient socket, ChannelWriter<Uri> answers, CancellationToken cancellationToken)
    {
        while (true)
        {
            UdpReceiveResult answer;

            try
            {
                answer = await socket.ReceiveAsync(cancellationToken);
            }
            catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException)
            {
                return;
            }

            if (Header(Encoding.ASCII.GetString(answer.Buffer), "LOCATION") is { } location && Uri.TryCreate(location, UriKind.Absolute, out var address))
            {
                await answers.WriteAsync(address, cancellationToken);
            }
        }
    }

    private static bool IsMulticast(IPAddress address) =>
        address.AddressFamily == AddressFamily.InterNetwork && (address.GetAddressBytes()[0] & 0xF0) == 0xE0;

    private static string? Child(XElement element, string name) =>
        element.Elements().FirstOrDefault(child => child.Name.LocalName == name)?.Value.Trim();

    private static string? Header(string response, string name) =>
        response.Split("\r\n").Select(line => line.Split(':', 2))
            .FirstOrDefault(parts => parts.Length == 2 && parts[0].Trim().Equals(name, StringComparison.OrdinalIgnoreCase))?[1].Trim();
}
