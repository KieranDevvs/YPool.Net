using System;
using System.Buffers.Text;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace YPool.Server.Https;

/// <summary>
/// Orders a certificate from Let's Encrypt, or whoever else speaks its protocol (ACME, RFC 8555), for a domain or an IP address (RFC 8738). That this
/// server is the one there is shown over HTTP on port 80 (<c>http-01</c>).
/// </summary>
/// <param name="http">For the requests.</param>
/// <param name="directory">Where the service lists its addresses.</param>
/// <param name="accountKey">Who we are to the service: a P-256 key.</param>
/// <param name="challenges">Where this server's answers go.</param>
internal sealed class AcmeClient(HttpClient http, Uri directory, ECDsa accountKey, AcmeChallenges challenges)
{
    /// <summary>The certificates for addresses, which last for six days.</summary>
    private const string ShortLived = "shortlived";

    private const int MostPolls = 40;

    private JsonNode _directory = new JsonObject();
    private string? _account;
    private string? _nonce;

    /// <summary>How long to wait before asking again whether something is done, unless the service says.</summary>
    public TimeSpan PollEvery { get; init; } = TimeSpan.FromSeconds(3);

    /// <summary>Gives the certificate, and those that vouch for it, as PEM.</summary>
    /// <param name="name">The domain or address.</param>
    /// <param name="key">The certificate's key.</param>
    /// <param name="cancellationToken">Give up.</param>
    public async Task<string> OrderAsync(string name, ECDsa key, CancellationToken cancellationToken)
    {
        using (var listed = await http.GetAsync(directory, cancellationToken))
        {
            _directory = await ReadAsync(listed, cancellationToken);
        }

        // Somebody we are already gets the same answer.
        var account = await PostAsync(AddressIn(_directory, "newAccount"), new JsonObject { ["termsOfServiceAgreed"] = true }, cancellationToken);
        _account = account.Location;

        var isAddress = IPAddress.TryParse(name, out var address);
        var wanted = new JsonObject
        {
            ["identifiers"] = new JsonArray(new JsonObject { ["type"] = isAddress ? "ip" : "dns", ["value"] = isAddress ? address!.ToString() : name }),
        };

        if (isAddress)
        {
            wanted["profile"] = ShortLived;
        }

        var (order, orderAddress) = await PostAsync(AddressIn(_directory, "newOrder"), wanted, cancellationToken);

        foreach (var authorization in order["authorizations"]!.AsArray())
        {
            await ShowThatWeAreThereAsync(authorization!.GetValue<string>(), cancellationToken);
        }

        order = await WaitAsync(orderAddress!, "ready", cancellationToken);
        await PostAsync(AddressIn(order, "finalize"), new JsonObject { ["csr"] = Base64Url.EncodeToString(RequestFor(name, address, key)) }, cancellationToken);
        order = await WaitAsync(orderAddress!, "valid", cancellationToken);

        using var certificate = await SendAsync(AddressIn(order, "certificate"), null, cancellationToken);

        return await certificate.Content.ReadAsStringAsync(cancellationToken);
    }

    /// <summary>The service asks this server for something only we know, on port 80.</summary>
    private async Task ShowThatWeAreThereAsync(string authorizationAddress, CancellationToken cancellationToken)
    {
        var (authorization, _) = await PostAsync(authorizationAddress, null, cancellationToken);

        if (authorization["status"]?.GetValue<string>() == "valid")
        {
            return;
        }

        var challenge = authorization["challenges"]?.AsArray().FirstOrDefault(one => one!["type"]?.GetValue<string>() == "http-01")
            ?? throw new AcmeException("The service doesn't offer to check over HTTP.");
        var token = challenge["token"]!.GetValue<string>();
        challenges.Add(token, $"{token}.{Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(OurKey().ToJsonString())))}");

        try
        {
            await PostAsync(AddressIn(challenge, "url"), [], cancellationToken);
            await WaitAsync(authorizationAddress, "valid", cancellationToken);
        }
        finally
        {
            challenges.Remove(token);
        }
    }

    /// <summary>Asks until it has come to <paramref name="status"/>.</summary>
    private async Task<JsonNode> WaitAsync(string address, string status, CancellationToken cancellationToken)
    {
        for (var poll = 0; poll < MostPolls; poll++)
        {
            using var response = await SendAsync(address, null, cancellationToken);
            var answer = await ReadAsync(response, cancellationToken);
            var state = answer["status"]?.GetValue<string>();

            if (state == status || (status == "ready" && state == "valid"))
            {
                return answer;
            }

            if (state is not ("pending" or "processing" or "ready"))
            {
                throw TroubleIn(answer["challenges"]?.AsArray().Select(one => one!["error"]).FirstOrDefault(error => error is not null) ?? answer["error"]
                    ?? new JsonObject { ["detail"] = $"It came to '{state}' instead of '{status}'." });
            }

            var wait = response.Headers.RetryAfter?.Delta ?? PollEvery;
            await Task.Delay(wait < TimeSpan.FromMinutes(1) ? wait : TimeSpan.FromMinutes(1), cancellationToken);
        }

        throw new AcmeException("The service takes too long.");
    }

    private async Task<(JsonNode Answer, string? Location)> PostAsync(string address, JsonObject? content, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(address, content, cancellationToken);

        return (await ReadAsync(response, cancellationToken), response.Headers.Location?.ToString());
    }

    /// <summary>A signed request. Without content it only reads.</summary>
    private async Task<HttpResponseMessage> SendAsync(string address, JsonObject? content, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            var header = new JsonObject { ["alg"] = "ES256", ["nonce"] = await NonceAsync(cancellationToken), ["url"] = address };

            if (_account is null)
            {
                header["jwk"] = OurKey();
            }
            else
            {
                header["kid"] = _account;
            }

            var head = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(header.ToJsonString()));
            var body = content is null ? "" : Base64Url.EncodeToString(Encoding.UTF8.GetBytes(content.ToJsonString()));
            var signature = Base64Url.EncodeToString(accountKey.SignData(Encoding.ASCII.GetBytes($"{head}.{body}"), HashAlgorithmName.SHA256));
            using var signed = new ByteArrayContent(Encoding.UTF8.GetBytes(
                new JsonObject { ["protected"] = head, ["payload"] = body, ["signature"] = signature }.ToJsonString()));
            signed.Headers.ContentType = new MediaTypeHeaderValue("application/jose+json");
            var response = await http.PostAsync(address, signed, cancellationToken);
            Keep(response);

            if (response.IsSuccessStatusCode)
            {
                return response;
            }

            using (response)
            {
                var trouble = TroubleIn(await ReadOrNullAsync(response, cancellationToken) ?? new JsonObject { ["detail"] = $"It answered {(int)response.StatusCode}." });

                // A number that is used up or too old: the answer had another.
                if (trouble.Type != "urn:ietf:params:acme:error:badNonce" || attempt == 5)
                {
                    throw trouble;
                }
            }
        }
    }

    /// <summary>Every request has a number from the service, which is good for once.</summary>
    private async Task<string> NonceAsync(CancellationToken cancellationToken)
    {
        if (_nonce is null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Head, AddressIn(_directory, "newNonce"));
            using var response = await http.SendAsync(request, cancellationToken);
            Keep(response);
        }

        var nonce = _nonce ?? throw new AcmeException("The service gives no nonce.");
        _nonce = null;

        return nonce;
    }

    private void Keep(HttpResponseMessage response)
    {
        if (response.Headers.TryGetValues("Replay-Nonce", out var values))
        {
            _nonce = values.First();
        }
    }

    /// <summary>The account's public key. Its fingerprint is of exactly these, in this order.</summary>
    private JsonObject OurKey()
    {
        var point = accountKey.ExportParameters(includePrivateParameters: false).Q;

        return new JsonObject { ["crv"] = "P-256", ["kty"] = "EC", ["x"] = Base64Url.EncodeToString(point.X), ["y"] = Base64Url.EncodeToString(point.Y) };
    }

    private static byte[] RequestFor(string name, IPAddress? address, ECDsa key)
    {
        var names = new SubjectAlternativeNameBuilder();

        if (address is null)
        {
            names.AddDnsName(name);
        }
        else
        {
            names.AddIpAddress(address);
        }

        var request = new CertificateRequest(new X500DistinguishedName(""), key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(names.Build());

        return request.CreateSigningRequest();
    }

    private static string AddressIn(JsonNode answer, string name) =>
        answer[name]?.GetValue<string>() ?? throw new AcmeException($"The service's answer has no '{name}'.");

    private static AcmeException TroubleIn(JsonNode trouble) =>
        new(trouble["detail"]?.GetValue<string>() ?? "It didn't say why.", trouble["type"]?.GetValue<string>() ?? "");

    private static async Task<JsonNode> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken) =>
        response.IsSuccessStatusCode && await ReadOrNullAsync(response, cancellationToken) is { } answer
            ? answer : throw new AcmeException($"The service's answer ({(int)response.StatusCode}) can't be read.");

    private static async Task<JsonNode?> ReadOrNullAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            return JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        }
        catch (Exception exception) when (exception is JsonException or IOException)
        {
            return null;
        }
    }
}
