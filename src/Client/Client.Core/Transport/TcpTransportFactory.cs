using System;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Threading;
using System.Threading.Tasks;

namespace YPool.Client.Core.Transport;

/// <summary>
/// TCP transport (desktop only: raw sockets are not available in the browser), optionally TLS. With
/// <see cref="UseTls"/> the server's certificate must be valid for the host and trusted, unless
/// <see cref="CertificateValidation"/> says otherwise.
/// </summary>
public sealed class TcpTransportFactory : ITransportFactory
{
    /// <summary>Speak TLS (the game server has a certificate).</summary>
    public bool UseTls { get; init; }

    /// <summary>The name the certificate must carry (default: the host connected to).</summary>
    public string? TargetHost { get; init; }

    /// <summary>Overrides the certificate check (null: the platform's, which is what a real client should use).</summary>
    public RemoteCertificateValidationCallback? CertificateValidation { get; init; }

    public async ValueTask<ITransport> ConnectAsync(string host, int port, CancellationToken cancellationToken = default)
    {
        var client = new TcpClient { NoDelay = true };

        try
        {
            await client.ConnectAsync(host, port, cancellationToken);
            Stream stream = client.GetStream();

            if (UseTls)
            {
                var tls = new SslStream(stream, leaveInnerStreamOpen: false, CertificateValidation);

                try
                {
                    await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
                    {
                        TargetHost = TargetHost ?? host,
                        EnabledSslProtocols = SslProtocols.None, // the platform's choice: TLS 1.2 or 1.3
                    }, cancellationToken);
                }
                catch
                {
                    await tls.DisposeAsync();
                    throw;
                }

                stream = tls;
            }

            return new StreamTransport(client, stream);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private sealed class StreamTransport(TcpClient client, Stream stream) : ITransport
    {
        public ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken) => stream.WriteAsync(data, cancellationToken);

        public ValueTask<int> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken) => stream.ReadAsync(buffer, cancellationToken);

        public async ValueTask DisposeAsync()
        {
            try
            {
                await stream.DisposeAsync();
            }
            catch (IOException)
            {
                // Already gone.
            }

            client.Dispose();
        }
    }
}
