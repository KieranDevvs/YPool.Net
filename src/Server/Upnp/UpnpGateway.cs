using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace YPool.Server.Upnp;

/// <summary>
/// A router's port forwarding service (UPnP IGD <c>WANIPConnection</c> or <c>WANPPPConnection</c>): adds and
/// removes port mappings and reports the router's public address, through SOAP calls to its control address.
/// </summary>
public sealed class UpnpGateway(HttpClient http, Uri controlAddress, string serviceType)
{
    private static readonly XNamespace Soap = "http://schemas.xmlsoap.org/soap/envelope/";
    private static readonly XNamespace Control = "urn:schemas-upnp-org:control-1-0";

    /// <summary>Where the service takes its calls.</summary>
    public Uri ControlAddress { get; } = controlAddress;

    /// <summary>The service's type, e.g. <c>urn:schemas-upnp-org:service:WANIPConnection:1</c>.</summary>
    public string ServiceType { get; } = serviceType;

    /// <summary>This computer's address on the router's network (where forwarded connections should arrive).</summary>
    public IPAddress LocalAddress()
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);

        // A datagram socket "connected" to the router picks the interface that reaches it (nothing is sent).
        socket.Connect(ControlAddress.Host, ControlAddress.Port);

        return ((IPEndPoint)socket.LocalEndPoint!).Address;
    }

    /// <summary>The router's public (internet) address, or null if it doesn't say.</summary>
    public async Task<IPAddress?> GetExternalAddressAsync(CancellationToken cancellationToken)
    {
        var response = await CallAsync("GetExternalIPAddress", [], cancellationToken);
        var address = response.Descendants().FirstOrDefault(element => element.Name.LocalName == "NewExternalIPAddress")?.Value;

        return IPAddress.TryParse(address, out var parsed) ? parsed : null;
    }

    /// <summary>
    /// Forwards <paramref name="port"/> to <paramref name="inside"/> on <paramref name="client"/>, for
    /// <paramref name="leaseSeconds"/> (0: until it's removed).
    /// </summary>
    public Task AddPortMappingAsync(int port, int inside, string protocol, IPAddress client, string description, int leaseSeconds,
        CancellationToken cancellationToken) =>
        CallAsync("AddPortMapping",
        [
            ("NewRemoteHost", ""),
            ("NewExternalPort", port.ToString(CultureInfo.InvariantCulture)),
            ("NewProtocol", protocol),
            ("NewInternalPort", inside.ToString(CultureInfo.InvariantCulture)),
            ("NewInternalClient", client.ToString()),
            ("NewEnabled", "1"),
            ("NewPortMappingDescription", description),
            ("NewLeaseDuration", leaseSeconds.ToString(CultureInfo.InvariantCulture)),
        ], cancellationToken);

    public Task DeletePortMappingAsync(int port, string protocol, CancellationToken cancellationToken) =>
        CallAsync("DeletePortMapping",
        [
            ("NewRemoteHost", ""),
            ("NewExternalPort", port.ToString(CultureInfo.InvariantCulture)),
            ("NewProtocol", protocol),
        ], cancellationToken);

    /// <summary>The address of the computer that the router forwards <paramref name="port"/> to, or null if it doesn't say.</summary>
    public async Task<string?> GetClientOfAsync(int port, string protocol, CancellationToken cancellationToken)
    {
        try
        {
            var response = await CallAsync("GetSpecificPortMappingEntry",
            [
                ("NewRemoteHost", ""),
                ("NewExternalPort", port.ToString(CultureInfo.InvariantCulture)),
                ("NewProtocol", protocol),
            ], cancellationToken);

            return response.Descendants().FirstOrDefault(element => element.Name.LocalName == "NewInternalClient")?.Value.Trim();
        }
        catch (UpnpException)
        {
            return null;
        }
    }

    /// <summary>A router's answer. It says itself how it is written: what routers say of that in HTTP isn't always a name that exists.</summary>
    internal static XDocument Parse(byte[] answer)
    {
        using var stream = new MemoryStream(answer);

        return XDocument.Load(stream);
    }

    /// <summary>One SOAP call; returns the response, or throws <see cref="UpnpException"/> with the router's error.</summary>
    private async Task<XDocument> CallAsync(string action, (string Name, string Value)[] arguments, CancellationToken cancellationToken)
    {
        var body = new StringBuilder();
        body.Append("""<?xml version="1.0"?><s:Envelope xmlns:s="http://schemas.xmlsoap.org/soap/envelope/" s:encodingStyle="http://schemas.xmlsoap.org/soap/encoding/"><s:Body>""");
        body.Append($"""<u:{action} xmlns:u="{SecurityElement.Escape(ServiceType)}">""");

        foreach (var (name, value) in arguments)
        {
            body.Append($"<{name}>{SecurityElement.Escape(value)}</{name}>");
        }

        body.Append($"</u:{action}></s:Body></s:Envelope>");

        using var request = new HttpRequestMessage(HttpMethod.Post, ControlAddress)
        {
            Content = new StringContent(body.ToString(), Encoding.UTF8, "text/xml"),
        };
        request.Headers.TryAddWithoutValidation("SOAPAction", $"\"{ServiceType}#{action}\"");

        using var response = await http.SendAsync(request, cancellationToken);
        var answer = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        XDocument document;

        try
        {
            document = Parse(answer);
        }
        catch (System.Xml.XmlException)
        {
            throw new UpnpException((int)response.StatusCode, $"{action} failed: HTTP {(int)response.StatusCode}");
        }

        if (!response.IsSuccessStatusCode || document.Descendants(Soap + "Fault").Any())
        {
            var error = document.Descendants(Control + "UPnPError").FirstOrDefault();
            var code = int.TryParse(error?.Element(Control + "errorCode")?.Value, out var parsed) ? parsed : (int)response.StatusCode;

            throw new UpnpException(code, error?.Element(Control + "errorDescription")?.Value ?? $"{action} failed");
        }

        return document;
    }
}
