using System;
using System.Threading;
using System.Threading.Tasks;

namespace YPool.Client.Core.Transport;

/// <summary>
/// A byte-stream connection to the game server. TCP on the desktop today; the browser build will provide a
/// WebSocket implementation (browsers can't open raw sockets), and the planned network upgrade can replace
/// both without touching the protocol or game code above.
/// </summary>
public interface ITransport : IAsyncDisposable
{
    /// <summary>Writes all of <paramref name="data"/>.</summary>
    ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default);

    /// <summary>Reads what is available into <paramref name="buffer"/>; 0 means the server closed the connection.</summary>
    ValueTask<int> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken = default);
}
