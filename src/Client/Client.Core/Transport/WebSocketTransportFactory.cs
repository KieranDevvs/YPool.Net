using System;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;

namespace YPool.Client.Core.Transport;

/// <summary>
/// The game protocol over a WebSocket (the browser client: browsers can't open raw sockets). The server's
/// <c>/game</c> endpoint carries the same bytes as its TCP port, as binary messages; message boundaries mean
/// nothing, so the bytes are read as one stream. Connects to <paramref name="endpoint"/> whatever host and port
/// the room asks for.
/// </summary>
public sealed class WebSocketTransportFactory(Uri endpoint) : ITransportFactory
{
    public Uri Endpoint { get; } = endpoint;

    public async ValueTask<ITransport> ConnectAsync(string host, int port, CancellationToken cancellationToken = default)
    {
        var socket = new ClientWebSocket();

        try
        {
            await socket.ConnectAsync(Endpoint, cancellationToken);

            return new WebSocketTransport(socket);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private sealed class WebSocketTransport(ClientWebSocket socket) : ITransport
    {
        public ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken) =>
            socket.SendAsync(data, WebSocketMessageType.Binary, endOfMessage: true, cancellationToken);

        public async ValueTask<int> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            while (true)
            {
                if (socket.State is not (WebSocketState.Open or WebSocketState.CloseSent))
                {
                    return 0;
                }

                var result = await socket.ReceiveAsync(buffer, cancellationToken);

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    return 0;
                }

                // An empty data message isn't the end of the stream: wait for the next one.
                if (result.Count > 0)
                {
                    return result.Count;
                }
            }
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                if (socket.State == WebSocketState.Open)
                {
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, timeout.Token);
                }
            }
            catch (Exception exception) when (exception is WebSocketException or OperationCanceledException or ObjectDisposedException)
            {
                // Already gone.
            }
            finally
            {
                socket.Dispose();
            }
        }
    }
}
