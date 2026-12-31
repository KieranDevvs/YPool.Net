using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using YPool.Server.Upnp;

namespace YPool.Server.Tests;

/// <summary>
/// A router with UPnP port forwarding, on this computer: it answers SSDP searches (UDP) and serves its device
/// description and the WANIPConnection service (HTTP), keeping the port mappings it's given.
/// </summary>
internal sealed class FakeRouter : IAsyncDisposable
{
    private const string ServiceType = "urn:schemas-upnp-org:service:WANIPConnection:1";

    private readonly UdpClient _ssdp = new(new IPEndPoint(IPAddress.Loopback, 0));
    private readonly CancellationTokenSource _stopping = new();
    private WebApplication _web = null!;
    private Task _answering = Task.CompletedTask;

    /// <summary>Where to send the search.</summary>
    public IPEndPoint SearchAddress => (IPEndPoint)_ssdp.Client.LocalEndPoint!;

    /// <summary>The device description's address.</summary>
    public Uri DescriptionAddress { get; private set; } = null!;

    /// <summary>The searches received.</summary>
    public ConcurrentQueue<string> Searches { get; } = new();

    /// <summary>Every SOAP call, in order: the action and its arguments.</summary>
    public ConcurrentQueue<(string Action, Dictionary<string, string> Arguments)> Calls { get; } = new();

    /// <summary>The mappings it holds: external port → (client, lease seconds, description).</summary>
    public ConcurrentDictionary<int, (string Client, int Lease, string Description)> Mappings { get; } = new();

    /// <summary>Refuse leases that end (error 725), as some routers do.</summary>
    public bool OnlyPermanentLeases { get; set; }

    /// <summary>Ports another computer already has (error 718).</summary>
    public HashSet<int> TakenPorts { get; } = [];

    /// <summary>Refuse to add what is there already, even from the same computer (error 718).</summary>
    public bool TakesEachOnlyOnce { get; set; }

    /// <summary>Hang up on whoever asks for this port.</summary>
    public int? PortItHangsUpOn { get; set; }

    /// <summary>It is starting again, or unplugged: it hears nothing, and hangs up on whoever has reached it.</summary>
    public bool IsDown { get; set; }

    /// <summary>The address that something else on the network answers every search with.</summary>
    public string? OddAnswer { get; set; }

    /// <summary>Where the description says that the service is.</summary>
    public string ControlAddress { get; set; } = "/ctl/IPConn";

    /// <summary>What it says the description is.</summary>
    public string ContentType { get; set; } = "text/xml";

    public string ExternalAddress { get; set; } = "203.0.113.7";

    public int AddCount(int port) => Calls.Count(call => call.Action == "AddPortMapping" && call.Arguments["NewExternalPort"] == $"{port}");

    public async Task StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        _web = builder.Build();
        _web.Use(HangUpWhenDownAsync);
        _web.MapGet("/rootDesc.xml", () => Results.Text($"""
            <?xml version="1.0"?>
            <root xmlns="urn:schemas-upnp-org:device-1-0">
              <device>
                <deviceType>urn:schemas-upnp-org:device:InternetGatewayDevice:1</deviceType>
                <deviceList><device>
                  <deviceType>urn:schemas-upnp-org:device:WANDevice:1</deviceType>
                  <deviceList><device>
                    <deviceType>urn:schemas-upnp-org:device:WANConnectionDevice:1</deviceType>
                    <serviceList>
                      <service>
                        <serviceType>{ServiceType}</serviceType>
                        <controlURL>{ControlAddress}</controlURL>
                      </service>
                    </serviceList>
                  </device></deviceList>
                </device></deviceList>
              </device>
            </root>
            """, ContentType));
        _web.MapPost("/ctl/IPConn", (Func<HttpContext, Task<IResult>>)ControlAsync);
        await _web.StartAsync();

        var http = _web.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        DescriptionAddress = new Uri($"{http}/rootDesc.xml");
        _answering = AnswerSearchesAsync(DescriptionAddress);
    }

    public async ValueTask DisposeAsync()
    {
        await _stopping.CancelAsync();
        _ssdp.Dispose();
        await _answering.ContinueWith(_ => { }, TaskScheduler.Default);
        await _web.DisposeAsync();
    }

    private Task HangUpWhenDownAsync(HttpContext http, RequestDelegate next)
    {
        if (IsDown)
        {
            http.Abort();

            return Task.CompletedTask;
        }

        return next(http);
    }

    private async Task AnswerSearchesAsync(Uri location)
    {
        while (!_stopping.IsCancellationRequested)
        {
            UdpReceiveResult search;

            try
            {
                search = await _ssdp.ReceiveAsync(_stopping.Token);
            }
            catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }

            var text = Encoding.ASCII.GetString(search.Buffer);
            Searches.Enqueue(text);

            if (OddAnswer is { } odd)
            {
                await _ssdp.SendAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nLOCATION: {odd}\r\n\r\n"), search.RemoteEndPoint);
            }

            if (!IsDown && text.Contains($"ST: {ServiceType}", StringComparison.Ordinal))
            {
                var answer = $"HTTP/1.1 200 OK\r\nCACHE-CONTROL: max-age=120\r\nST: {ServiceType}\r\nUSN: uuid:fake::{ServiceType}\r\nLOCATION: {location}\r\n\r\n";
                await _ssdp.SendAsync(Encoding.ASCII.GetBytes(answer), search.RemoteEndPoint);
            }
        }
    }

    private async Task<IResult> ControlAsync(HttpContext http)
    {
        var soapAction = http.Request.Headers["SOAPAction"].ToString().Trim('"');
        var document = await XDocument.LoadAsync(http.Request.Body, LoadOptions.None, http.RequestAborted);
        var call = document.Descendants().First(element => element.Name.LocalName == "Body").Elements().First();
        var arguments = call.Elements().ToDictionary(element => element.Name.LocalName, element => element.Value);
        Calls.Enqueue((call.Name.LocalName, arguments));

        if (soapAction != $"{ServiceType}#{call.Name.LocalName}")
        {
            return Fault(401, "Invalid Action");
        }

        switch (call.Name.LocalName)
        {
            case "AddPortMapping":
                var port = int.Parse(arguments["NewExternalPort"]);
                var lease = int.Parse(arguments["NewLeaseDuration"]);

                if (port == PortItHangsUpOn)
                {
                    http.Abort();

                    return Results.Empty;
                }

                if (TakenPorts.Contains(port) || (TakesEachOnlyOnce && Mappings.ContainsKey(port)))
                {
                    return Fault(UpnpException.ConflictInMappingEntry, "ConflictInMappingEntry");
                }

                if (OnlyPermanentLeases && lease != 0)
                {
                    return Fault(UpnpException.OnlyPermanentLeasesSupported, "OnlyPermanentLeasesSupported");
                }

                Mappings[port] = (arguments["NewInternalClient"], lease, arguments["NewPortMappingDescription"]);

                return Reply("AddPortMapping", "");
            case "DeletePortMapping":
                return Mappings.TryRemove(int.Parse(arguments["NewExternalPort"]), out _)
                    ? Reply("DeletePortMapping", "")
                    : Fault(UpnpException.NoSuchEntryInArray, "NoSuchEntryInArray");
            case "GetSpecificPortMappingEntry":
                var asked = int.Parse(arguments["NewExternalPort"]);
                var holder = TakenPorts.Contains(asked) ? "192.168.1.77" : Mappings.TryGetValue(asked, out var mapping) ? mapping.Client : null;

                return holder is null
                    ? Fault(UpnpException.NoSuchEntryInArray, "NoSuchEntryInArray")
                    : Reply("GetSpecificPortMappingEntry", $"<NewInternalClient>{holder}</NewInternalClient>");
            case "GetExternalIPAddress":
                return Reply("GetExternalIPAddress", $"<NewExternalIPAddress>{ExternalAddress}</NewExternalIPAddress>");
            default:
                return Fault(401, "Invalid Action");
        }
    }

    private static IResult Reply(string action, string body) => Results.Text(
        $"""<?xml version="1.0"?><s:Envelope xmlns:s="http://schemas.xmlsoap.org/soap/envelope/"><s:Body><u:{action}Response xmlns:u="{ServiceType}">{body}</u:{action}Response></s:Body></s:Envelope>""",
        "text/xml");

    private static IResult Fault(int code, string description) => Results.Text(
        $"""<?xml version="1.0"?><s:Envelope xmlns:s="http://schemas.xmlsoap.org/soap/envelope/"><s:Body><s:Fault><faultcode>s:Client</faultcode><faultstring>UPnPError</faultstring><detail><UPnPError xmlns="urn:schemas-upnp-org:control-1-0"><errorCode>{code}</errorCode><errorDescription>{description}</errorDescription></UPnPError></detail></s:Fault></s:Body></s:Envelope>""",
        "text/xml", statusCode: 500);
}
