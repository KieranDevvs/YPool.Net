using System;
using System.Threading;
using System.Threading.Tasks;
using YPool.Client.Core.Transport;

namespace YPool.ProtocolBench;

/// <summary>TCP connections that count the bytes each way (what the server sent is what the clients received).</summary>
internal sealed class CountingTransportFactory : ITransportFactory
{
    private readonly TcpTransportFactory _tcp = new();
    private long _received;
    private long _sent;

    public long Received => Interlocked.Read(ref _received);

    public long Sent => Interlocked.Read(ref _sent);

    public async ValueTask<ITransport> ConnectAsync(string host, int port, CancellationToken cancellationToken = default) =>
        new Counting(await _tcp.ConnectAsync(host, port, cancellationToken), this);

    private sealed class Counting(ITransport inner, CountingTransportFactory owner) : ITransport
    {
        public async ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
        {
            await inner.SendAsync(data, cancellationToken);
            Interlocked.Add(ref owner._sent, data.Length);
        }

        public async ValueTask<int> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var count = await inner.ReceiveAsync(buffer, cancellationToken);
            Interlocked.Add(ref owner._received, count);

            return count;
        }

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }
}
