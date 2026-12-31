using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using YPool.Server.Net;
using YPool.Server.Upnp;

namespace YPool.Server.Https;

/// <summary>
/// Looks after the certificate while the server runs: orders one from Let's Encrypt when there is none for the server's name or address, or it is due for
/// another, and follows the router's address when that changes.
/// </summary>
public sealed class CertificateRenewal(
    ServerCertificates certificates,
    AcmeChallenges challenges,
    UpnpPortForwarding forwarding,
    IOptions<HttpsOptions> options,
    IOptions<UpnpOptions> upnp,
    IHostApplicationLifetime lifetime,
    TimeProvider clock,
    ILogger<CertificateRenewal> log) : BackgroundService
{
    /// <summary>The port that Let's Encrypt comes to.</summary>
    internal const int ChallengePort = 80;

    private static readonly TimeSpan LongestWait = TimeSpan.FromHours(3);

    private readonly HttpClient _http = NewClient();
    private readonly SemaphoreSlim _oneAtATime = new(1);
    private readonly long _start = clock.GetTimestamp();
    private string _triedFor = "";
    private DateTimeOffset _nextTry;
    private int _failures;
    private bool _hasSaidWhyNot;

    /// <summary>How often it looks.</summary>
    internal TimeSpan LookEvery { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>How long the router gets to forward port 80 before an order goes out all the same: it may have been forwarded by hand.</summary>
    internal TimeSpan RouterPatience { get; set; } = TimeSpan.FromMinutes(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!certificates.IsOn)
        {
            return;
        }

        // Let's Encrypt can only come once the server listens.
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var registration = lifetime.ApplicationStarted.Register(() => started.TrySetResult());
        await started.Task.WaitAsync(stoppingToken);

        while (true)
        {
            try
            {
                await LookAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogWarning("Looking after the certificate failed, and is tried again: {Message}", exception.Message);
            }

            await Task.Delay(LookEvery, stoppingToken);
        }
    }

    internal async Task LookAsync(CancellationToken cancellationToken)
    {
        await _oneAtATime.WaitAsync(cancellationToken);

        try
        {
            await LookAloneAsync(cancellationToken);
        }
        finally
        {
            _oneAtATime.Release();
        }
    }

    private async Task LookAloneAsync(CancellationToken cancellationToken)
    {
        var name = options.Value.Name.Length > 0 ? options.Value.Name
            : forwarding.ExternalAddress is { } outside && NetworkAddress.IsPublic(outside) ? outside.ToString()
            : certificates.Name;
        certificates.Refresh(name);

        if (certificates.IsFromFile || !options.Value.AcceptLetsEncryptTerms)
        {
            return;
        }

        if (WhyNot(name) is { } reason)
        {
            // The router may still say its address.
            if (!_hasSaidWhyNot && clock.GetElapsedTime(_start) >= RouterPatience)
            {
                _hasSaidWhyNot = true;
                log.LogWarning("No certificate can be had from Let's Encrypt: {Reason}", reason);
            }

            return;
        }

        var now = clock.GetUtcNow();

        if (certificates.TrustedRenewal is { } renewal && now.UtcDateTime < renewal)
        {
            return;
        }

        if (name != _triedFor)
        {
            _triedFor = name;
            _failures = 0;
        }
        else if (now < _nextTry)
        {
            return;
        }

        if (upnp.Value is { Enabled: true, ForwardWebPort: true } && forwarding.Forwarded.All(port => port.Port != ChallengePort)
            && clock.GetElapsedTime(_start) < RouterPatience)
        {
            _triedFor = "";

            return;
        }

        try
        {
            using var accountKey = ServerCertificates.LoadKey(Path.Combine(options.Value.FolderPath, "account.pem"));
            var client = new AcmeClient(_http, new Uri(options.Value.Directory), accountKey, challenges);
            using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            patience.CancelAfter(TimeSpan.FromMinutes(5));
            certificates.UseTrusted(await client.OrderAsync(name, certificates.Key, patience.Token));
            _failures = 0;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Whatever it was, even a full disk: Let's Encrypt allows five failures an hour, and five of the same certificate a week.
            var wait = TimeSpan.FromMinutes(20 * Math.Pow(3, Math.Min(_failures++, 5)));
            _nextTry = now + (wait < LongestWait ? wait : LongestWait);
            log.LogWarning("No certificate from Let's Encrypt for {Name}: {Message} It must reach this server at http://{Name}/, on port 80. The next try is at "
                + "{Time:HH:mm} UTC", name, exception.Message, name, _nextTry);
        }
    }

    /// <summary>What stands in the way of a certificate for the name, whatever else is right.</summary>
    private static string? WhyNot(string name) =>
        name.Length == 0 ? "this server's address isn't known. Set Https:Name to the domain or public IP address that players connect to"
        : IPAddress.TryParse(name, out var address)
            ? NetworkAddress.IsPublic(address) ? null : $"{name} isn't an address on the internet"
        : name.Contains('.') ? null : $"{name} isn't a domain on the internet";

    private static HttpClient NewClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30), MaxResponseContentBufferSize = 1024 * 1024 };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ypool-server/1.0");

        return client;
    }

    public override void Dispose()
    {
        _http.Dispose();
        _oneAtATime.Dispose();
        base.Dispose();
    }
}
