using System;
using System.Threading;
using System.Threading.Tasks;
using YPool.Client.Core.Protocol;
using YPool.Client.Core.Room;
using YPool.Client.Core.Transport;

namespace YPool.Client.Core;

/// <summary>
/// Connects to a game server and enters one room (what the Java applet did for its <c>yport</c>).
/// Call <see cref="Poll"/> from the UI thread about every 15 ms: it applies whatever the server sent and runs the
/// table timers, so all state changes and events happen on that thread, in order.
/// </summary>
public sealed class GameClient : IAsyncDisposable
{
    private readonly ServerConnection _connection;
    private int _port = -1;

    private GameClient(ServerConnection connection, string yport, GameCredentials credentials, ClientOptions? options)
    {
        _connection = connection;
        Room = new RoomClient(yport, credentials, SendToRoom, options);
    }

    public RoomClient Room { get; }

    /// <summary>The server refused to open the room (reason).</summary>
    public event Action<string>? OpenFailed;

    /// <summary>The connection ended (null error = closed normally).</summary>
    public event Action<Exception?>? Disconnected;

    public bool IsConnected => _connection.IsConnected;

    /// <summary>Connects, performs the handshake and asks to open <paramref name="yport"/>; the login follows automatically.</summary>
    public static async Task<GameClient> ConnectAsync(ITransportFactory transports, string host, int port, string yport,
        GameCredentials credentials, ClientOptions? options = null, CancellationToken cancellationToken = default)
    {
        var transport = await transports.ConnectAsync(host, port, cancellationToken);

        try
        {
            return await StartAsync(transport, yport, credentials, options, cancellationToken);
        }
        catch
        {
            await transport.DisposeAsync();
            throw;
        }
    }

    /// <summary>As <see cref="ConnectAsync"/>, over an already open transport.</summary>
    public static async Task<GameClient> StartAsync(ITransport transport, string yport, GameCredentials credentials,
        ClientOptions? options = null, CancellationToken cancellationToken = default)
    {
        var connection = await ServerConnection.StartAsync(transport, cancellationToken);
        var client = new GameClient(connection, yport, credentials, options);
        connection.Open(yport);

        return client;
    }

    /// <summary>The room's messages go out on its channel once the server has opened it.</summary>
    private void SendToRoom(byte[] payload)
    {
        if (_port >= 0)
        {
            _connection.Send(_port, payload);
        }
    }

    /// <summary>Processes received messages and runs timers. Returns false once disconnected.</summary>
    public bool Poll(long nowMilliseconds)
    {
        Room.SetTime(nowMilliseconds);

        while (_connection.TryTake(out var connectionEvent))
        {
            switch (connectionEvent.Kind)
            {
                case ConnectionEventKind.Opened:
                    if (connectionEvent.Name == Room.Yport)
                    {
                        _port = connectionEvent.Port;
                    }

                    break;
                case ConnectionEventKind.Failed:
                    OpenFailed?.Invoke(connectionEvent.Name ?? "");
                    Room.OnChannelClosed();
                    break;
                case ConnectionEventKind.Closed:
                    if (connectionEvent.Port == _port)
                    {
                        _port = -1;
                        Room.OnChannelClosed();
                    }

                    break;
                case ConnectionEventKind.Message:
                    if (connectionEvent.Port == _port)
                    {
                        Room.Receive(connectionEvent.Payload);
                    }

                    break;
                case ConnectionEventKind.Disconnected:
                    if (Room.State != RoomState.Closed)
                    {
                        Room.OnChannelClosed();
                    }

                    Disconnected?.Invoke(connectionEvent.Error);
                    return false;
            }
        }

        Room.Tick(nowMilliseconds);

        return _connection.IsConnected;
    }

    /// <summary>Leaves the room and closes the connection (Java <c>exit</c>: <c>'X'</c> then the <c>'X'</c> frame).</summary>
    public async Task ExitAsync()
    {
        Room.Exit();
        _connection.Exit();
        await _connection.DisposeAsync();
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();
}
