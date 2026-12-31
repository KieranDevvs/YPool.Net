using System;
using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace YPool.Server.Tests;

/// <summary>
/// Let's Encrypt, on this computer: it checks every signature and number, comes to the server for the challenge (at <see cref="Visits"/>
/// instead of port 80), and issues certificates that its own root vouches for, through another in between.
/// </summary>
internal sealed class FakeCertificateAuthority : IAsyncDisposable
{
    private readonly WebApplication _web;
    private readonly HttpClient _http = new();
    private readonly ConcurrentDictionary<string, bool> _nonces = new();
    private readonly X509Certificate2 _between;
    private ECDsa? _accountKey;
    private string _accountPrint = "";
    private string _certificate = "";
    private string _orderStatus = "pending";
    private string _authorizationStatus = "pending";
    private string? _trouble;

    public FakeCertificateAuthority()
    {
        using var rootKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var root = new CertificateRequest("CN=Test root", rootKey, HashAlgorithmName.SHA256);
        root.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        Root = root.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddYears(5));
        var betweenKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var between = new CertificateRequest("CN=Test between", betweenKey, HashAlgorithmName.SHA256);
        between.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using var signed = between.Create(Root, DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddYears(4), [2]);
        _between = signed.CopyWithPrivateKey(betweenKey);

        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        _web = builder.Build();
        _web.Run(AnswerAsync);
    }

    public X509Certificate2 Root { get; }

    /// <summary>Where port 80 of any name leads.</summary>
    public Uri Visits { get; set; } = new("http://127.0.0.1:1/");

    public TimeSpan Lifetime { get; set; } = TimeSpan.FromHours(160);

    /// <summary>The orders: what was asked for, and the profile.</summary>
    public ConcurrentQueue<(string Kind, string Name, string? Profile)> Orders { get; } = new();

    /// <summary>Turns so many requests away for their number, however good it is.</summary>
    public int BadNonces { get; set; }

    public string Directory => $"{_web.Urls.First()}/directory";

    public Task StartAsync() => _web.StartAsync();

    /// <summary>A certificate that a client with this root in its list would trust.</summary>
    public bool Trusts(X509Certificate2 certificate, X509Chain sent)
    {
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(Root);
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.DisableCertificateDownloads = true;
        chain.ChainPolicy.ExtraStore.AddRange(sent.ChainPolicy.ExtraStore);

        return chain.Build(certificate);
    }

    private async Task AnswerAsync(HttpContext http)
    {
        var web = _web.Urls.First();
        var nonce = Guid.NewGuid().ToString("N");
        _nonces[nonce] = true;
        http.Response.Headers["Replay-Nonce"] = nonce;

        if (http.Request.Path == "/directory")
        {
            await http.Response.WriteAsync($$"""{"newNonce":"{{web}}/nonce","newAccount":"{{web}}/account","newOrder":"{{web}}/order"}""");

            return;
        }

        if (http.Request.Path == "/nonce")
        {
            return;
        }

        if (http.Request.ContentType != "application/jose+json" || await ReadAsync(http) is not { } payload)
        {
            http.Response.StatusCode = 400;
            await http.Response.WriteAsync($$"""{"type":"urn:ietf:params:acme:error:{{_trouble}}","detail":"Not that way"}""");

            return;
        }

        var order = new JsonObject
        {
            ["status"] = _orderStatus,
            ["authorizations"] = new JsonArray($"{web}/authorization"),
            ["finalize"] = $"{web}/finalize",
            ["certificate"] = $"{web}/certificate",
        };

        switch (http.Request.Path.Value)
        {
            case "/account":
                http.Response.Headers.Location = $"{web}/account/1";
                await http.Response.WriteAsync("""{"status":"valid"}""");
                break;
            case "/order":
                var wanted = payload["identifiers"]!.AsArray().Single()!;
                Orders.Enqueue((wanted["type"]!.GetValue<string>(), wanted["value"]!.GetValue<string>(), payload["profile"]?.GetValue<string>()));
                _authorizationStatus = _orderStatus = "pending";
                order["status"] = "pending";
                http.Response.StatusCode = 201;
                http.Response.Headers.Location = $"{web}/order/1";
                await http.Response.WriteAsync(order.ToJsonString());
                break;
            case "/order/1":
                await http.Response.WriteAsync(order.ToJsonString());
                break;
            case "/authorization":
                var challenges = new JsonArray(new JsonObject { ["type"] = "dns-01", ["token"] = "no" }, new JsonObject
                {
                    ["type"] = "http-01", ["token"] = "a-token", ["url"] = $"{web}/challenge",
                });

                if (_authorizationStatus == "invalid")
                {
                    challenges[1]!["error"] = new JsonObject { ["type"] = "urn:ietf:params:acme:error:connection", ["detail"] = "Nobody there" };
                }

                await http.Response.WriteAsync(new JsonObject { ["status"] = _authorizationStatus, ["challenges"] = challenges }.ToJsonString());
                break;
            case "/challenge":
                await VisitAsync();
                await http.Response.WriteAsync("{}");
                break;
            case "/finalize":
                Issue(payload["csr"]!.GetValue<string>());
                await http.Response.WriteAsync(order.ToJsonString());
                break;
            case "/certificate":
                await http.Response.WriteAsync(_certificate);
                break;
        }
    }

    /// <summary>The request's content if all is right with it.</summary>
    private async Task<JsonNode?> ReadAsync(HttpContext http)
    {
        var body = (await JsonNode.ParseAsync(http.Request.Body))!;
        var head = body["protected"]!.GetValue<string>();
        var header = JsonNode.Parse(Base64Url.DecodeFromChars(head))!;

        if (!_nonces.TryRemove(header["nonce"]!.GetValue<string>(), out _) || BadNonces-- > 0)
        {
            _trouble = "badNonce";

            return null;
        }

        if (header["jwk"] is { } key)
        {
            _accountKey = ECDsa.Create(new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                Q = new ECPoint { X = Base64Url.DecodeFromChars(key["x"]!.GetValue<string>()), Y = Base64Url.DecodeFromChars(key["y"]!.GetValue<string>()) },
            });
            _accountPrint = Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(
                $$"""{"crv":"P-256","kty":"EC","x":"{{key["x"]}}","y":"{{key["y"]}}"}""")));
        }

        var payload = body["payload"]!.GetValue<string>();
        _trouble = "unauthorized";

        return header["url"]!.GetValue<string>() == $"{_web.Urls.First()}{http.Request.Path}"
            && (http.Request.Path == "/account" || header["kid"]?.GetValue<string>() == $"{_web.Urls.First()}/account/1")
            && _accountKey!.VerifyData(Encoding.ASCII.GetBytes($"{head}.{payload}"), Base64Url.DecodeFromChars(body["signature"]!.GetValue<string>()), HashAlgorithmName.SHA256)
            ? payload.Length == 0 ? new JsonObject() : JsonNode.Parse(Base64Url.DecodeFromChars(payload)) : null;
    }

    private async Task VisitAsync()
    {
        try
        {
            var answer = await _http.GetStringAsync(new Uri(Visits, "/.well-known/acme-challenge/a-token"));
            _authorizationStatus = answer == $"a-token.{_accountPrint}" ? "valid" : "invalid";
        }
        catch (HttpRequestException)
        {
            _authorizationStatus = "invalid";
        }

        _orderStatus = _authorizationStatus == "valid" ? "ready" : "invalid";
    }

    private void Issue(string request)
    {
        var wanted = CertificateRequest.LoadSigningRequest(Base64Url.DecodeFromChars(request), HashAlgorithmName.SHA256,
            CertificateRequestLoadOptions.UnsafeLoadCertificateExtensions);
        var now = DateTimeOffset.UtcNow;
        using var certificate = wanted.Create(_between, now.AddHours(-1), now.AddHours(-1) + Lifetime, RandomNumberGenerator.GetBytes(8));
        _certificate = $"{certificate.ExportCertificatePem()}\n{_between.ExportCertificatePem()}\n";
        _orderStatus = "valid";
    }

    public async ValueTask DisposeAsync()
    {
        await _web.DisposeAsync();
        _http.Dispose();
        _accountKey?.Dispose();
        _between.Dispose();
        Root.Dispose();
    }
}
