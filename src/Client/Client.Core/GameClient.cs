using System;
using System.Threading;
using System.Threading.Tasks;
using YPool.Client.Core.Protocol;
using YPool.Client.Core.Room;
using YPool.Client.Core.Transport;
using YPool.Common.Protocol;
using YPool.Common.Protocol.Messages;

namespace YPool.Client.Core;

/// <summary>
/// Connects to a game server and enters one room (what the original applet did for its <c>yport</c>).
/// Call <see cref="Poll"/> from the UI thread about every 15 ms: it applies whatever the server sent and runs the
/// table timers, so all state changes and events happen on that thread, in order.
/// </summary>
public sealed class GameClient : IAsyncDisposable
{
    /// <summary>How long the server may go without a word before the line counts as dead, in milliseconds: three of its signs of life.</summary>
    private static readonly long Silence = (long)GameProtocol.SignOfLife.TotalMilliseconds * 3;

    /// <summary>Between two calls of <see cref="Poll"/>, this long means that the page or the computer slept.</summary>
    private const long Sleep = 5_000;

    private readonly ServerConnection _connection;
    private int _port = -1;
    private long _polledAt = long.MinValue;
    private long _quietUntil;
    private bool _hasSlept;

    private GameClient(ServerConnection connection, string yport, GameCredentials credentials, ClientOptions? options)
    {
        _connection = connection;
        Room = new RoomClient(yport, credentials, SendToRoom, options);
    }

    public RoomClient Room { get; }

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
        Watch(nowMilliseconds);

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
                    Room.OnShownOut(RoomExit.NoSuchRoom, connectionEvent.Name ?? "");
                    break;
                case ConnectionEventKind.Closed:
                    if (connectionEvent.Port == _port)
                    {
                        _port = -1;
                        Room.OnShownOut(RoomExit.Lost, "");
                    }

                    break;
                case ConnectionEventKind.Message:
                    if (connectionEvent.Port == _port)
                    {
                        Room.Receive(connectionEvent.Payload);
                    }

                    break;
                case ConnectionEventKind.Disconnected:
                    Room.OnShownOut(RoomExit.Lost, "");

                    return false;
            }
        }

        Room.Tick(nowMilliseconds);

        return _connection.IsConnected;
    }

    /// <summary>
    /// Gives a line up that has gone quiet. Nothing else tells us of one that is dead: a phone out of reach, a cable pulled. What came while
    /// we slept is still on its way to us, so then the line gets a while longer, once.
    /// </summary>
    private void Watch(long now)
    {
        var isAwake = _polledAt == long.MinValue || now - _polledAt <= Sleep;
        _polledAt = now;

        if (_connection.TakeHeard())
        {
            _quietUntil = now + Silence;
            _hasSlept = false;
        }
        else if (!isAwake && !_hasSlept)
        {
            _hasSlept = true;
            _quietUntil = now + (Silence / 2);
            _connection.SayAlive();
        }
        else if (now > _quietUntil && _connection.IsConnected)
        {
            _connection.GiveUp();
        }
    }

    /// <summary>Leaves the room and closes the connection (<c>'X'</c>, then the <c>'X'</c> frame).</summary>
    public async Task ExitAsync()
    {
        Room.Exit();
        _connection.Exit();
        await _connection.DisposeAsync();
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();
}
