using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;

namespace YPool.Client.Core.Transport;

/// <summary>
/// Trusts whichever server is at an address the first time, remembers its fingerprint (<see cref="CertificatePin"/>), and refuses any other there from
/// then on, as SSH does. A certificate that is trusted anyway may always take another's place: somebody vouches for that one.
/// </summary>
/// <param name="path">The file with a line for every server: its address and its fingerprint. Without the line a server counts as new.</param>
/// <param name="say">Told what happens, a line at a time.</param>
public sealed class KnownServers(string path, Action<string> say)
{
    /// <summary>What to give instead of a fingerprint to use this.</summary>
    public const string Remember = "remember";

    private readonly Lock _lock = new();
    private volatile bool _hasRefused;

    /// <summary>Checks the server at one address. The web side and the game port may have certificates of their own, so each has its own.</summary>
    /// <param name="host">The host as the player gave it.</param>
    /// <param name="port">The port.</param>
    public RemoteCertificateValidationCallback At(string host, int port) => (_, certificate, _, errors) =>
        certificate is X509Certificate2 shown && IsRight($"{host.ToLowerInvariant()}:{port}", CertificatePin.FingerprintOf(shown), errors == SslPolicyErrors.None);

    /// <summary>For the requests to the web side. Fails with an <see cref="OtherServerException"/> if the server is another one.</summary>
    /// <param name="address">The web side's address.</param>
    public HttpMessageHandler Handler(Uri address) =>
        new Refuser(this, new SocketsHttpHandler { SslOptions = { RemoteCertificateValidationCallback = At(address.IdnHost, address.Port) } });

    private bool IsRight(string server, string fingerprint, bool isTrustedAnyway)
    {
        lock (_lock)
        {
            try
            {
                var lines = File.Exists(path) ? File.ReadAllLines(path) : [];
                var known = lines.Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries)).LastOrDefault(words => words.Length > 0 && words[0] == server);
                _hasRefused = false;

                if (known is not null && known.Length == 2 && string.Equals(known[1], fingerprint, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (known is not null && !isTrustedAnyway)
                {
                    _hasRefused = true;
                    say($"The server at {server} isn't the one from last time: its fingerprint is {fingerprint}. If its owner says that this is right, "
                        + $"delete its line in {path}.");

                    return false;
                }

                Write([.. lines.Where(line => !line.StartsWith($"{server} ", StringComparison.Ordinal)), $"{server} {fingerprint}"]);
                say($"The server at {server} is remembered by its fingerprint, {fingerprint}.");

                return true;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Without what is remembered there is no telling whether it is the right one.
                say($"{path} can't be used, so the server at {server} can't be checked: {exception.Message}");

                return isTrustedAnyway;
            }
        }
    }

    /// <summary>The file is there whole or not at all.</summary>
    private void Write(IEnumerable<string> lines)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllLines($"{path}.new", lines);
        File.Move($"{path}.new", path, overwrite: true);
    }

    private sealed class Refuser(KnownServers servers, HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            try
            {
                return await base.SendAsync(request, cancellationToken);
            }
            catch (HttpRequestException exception) when (exception.HttpRequestError == HttpRequestError.SecureConnectionError && servers._hasRefused)
            {
                throw new OtherServerException();
            }
        }
    }
}
