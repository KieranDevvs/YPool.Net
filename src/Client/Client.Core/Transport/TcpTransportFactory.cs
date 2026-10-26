using System;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace YPool.Client.Core.Transport;

/// <summary>TCP transport (desktop only: raw sockets are not available in the browser).</summary>
public sealed class TcpTransportFactory : ITransportFactory
{
    public async ValueTask<ITransport> ConnectAsync(string host, int port, CancellationToken cancellationToken = default)
    {
        var client = new TcpClient { NoDelay = true };

        try
        {
            await client.ConnectAsync(host, port, cancellationToken);
            return new TcpTransport(client);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private sealed class TcpTransport(TcpClient client) : ITransport
    {
        private readonly NetworkStream _stream = client.GetStream();

        public ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken) =>
            _stream.WriteAsync(data, cancellationToken);

        public ValueTask<int> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
            _stream.ReadAsync(buffer, cancellationToken);

        public ValueTask DisposeAsync()
        {
            client.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
