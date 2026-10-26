using System.Threading;
using System.Threading.Tasks;

namespace YPool.Client.Core.Transport;

/// <summary>Opens <see cref="ITransport"/>s.</summary>
public interface ITransportFactory
{
    ValueTask<ITransport> ConnectAsync(string host, int port, CancellationToken cancellationToken = default);
}
