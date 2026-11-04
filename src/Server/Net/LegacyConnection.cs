using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using YPool.Common.Protocol;
using YPool.Common.Protocol.Wire;
using YPool.Server.Rooms;

namespace YPool.Server.Net;

/// <summary>
/// One connection (TCP, or the browser client's WebSocket) speaking the legacy Yahoo games protocol (Java <c>server.net.YahooSocket</c> +
/// <c>YahooServerConnection</c>): the handshake, the XOR keystreams, and multiplexed room channels ("ports").
/// Reading and writing run on their own tasks; every frame is handed to the game loop in arrival order.
/// <para>Outgoing frames are encoded straight into a buffer (so a broadcast costs no allocation per recipient)
/// that the write loop swaps out, encrypts and writes in one go. The byte stream is the same as writing each frame
/// on its own: the keystream runs over the stream in order, and clients read a stream.</para>
/// </summary>
public sealed class LegacyConnection
{
    private readonly Stream _stream;
    private readonly Lobby _lobby;
    private readonly IGameScheduler _loop;
    private readonly ILogger _log;
    private readonly Dictionary<int, ClientSession> _ports = []; // game loop only

    // Outgoing frames: written under the lock into _outgoing; the write loop swaps it with _sending.
    private readonly Lock _outgoingLock = new();

    private readonly Channel<bool> _outgoingSignal = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    private WireWriter _outgoing = new(1024);
    private WireWriter _sending = new(1024);
    private bool _portsClosed; // game loop only
    private readonly CancellationTokenSource _cancellation = new();
    private int _closed;

    public LegacyConnection(Stream stream, string remoteAddress, Lobby lobby, IGameScheduler loop, ILogger log)
    {
        _stream = stream;
        RemoteAddress = remoteAddress;
        _lobby = lobby;
        _loop = loop;
        _log = log;
    }

    public string RemoteAddress { get; }

    /// <summary>Runs the connection until either side closes it.</summary>
    public async Task RunAsync(CancellationToken stopping)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stopping, _cancellation.Token);
        var cancellationToken = linked.Token;
        Task? writer = null;

        try
        {
            // Handshake (Java order): "YAHOO!", wait for 'Y', then the two keys. The first key is the one the
            // client encrypts with (the server's decode key), the second the one the server encrypts with.
            await _stream.WriteAsync(YahooFrameCodec.ServerHello, cancellationToken);
            await _stream.FlushAsync(cancellationToken);
            var hello = new byte[1];
            await _stream.ReadExactlyAsync(hello, cancellationToken);

            if (hello[0] != YahooFrameCodec.ClientHello)
            {
                throw new InvalidDataException("Illegal connection proxy header");
            }

            var decodeKey = RandomNumberGenerator.GetInt32(0, 256);
            var encodeKey = RandomNumberGenerator.GetInt32(0, 256);
            var keys = new byte[8];
            BinaryPrimitives.WriteInt32BigEndian(keys, decodeKey);
            BinaryPrimitives.WriteInt32BigEndian(keys.AsSpan(4), encodeKey);
            await _stream.WriteAsync(keys, cancellationToken);
            await _stream.FlushAsync(cancellationToken);

            writer = WriteLoopAsync(new Keystream(encodeKey), cancellationToken);
            await ReadLoopAsync(new Keystream(decodeKey), cancellationToken);
        }
        catch (Exception disconnection) when (disconnection is IOException or SocketException or WebSocketException or OperationCanceledException
            or EndOfStreamException)
        {
            // Disconnected.
        }
        catch (Exception exception)
        {
            _log.LogWarning(exception, "Dropping connection from {Remote}", RemoteAddress);
        }
        finally
        {
            Shutdown();

            if (writer is not null)
            {
                try
                {
                    await writer;
                }
                catch (Exception)
                {
                    // Already disconnected.
                }
            }

            await _stream.DisposeAsync();
        }
    }

    private async Task ReadLoopAsync(Keystream decoder, CancellationToken cancellationToken)
    {
        var buffer = new byte[64 * 1024];
        var filled = 0;
        var frames = new List<YahooFrame>();

        while (true)
        {
            if (filled == buffer.Length)
            {
                if (buffer.Length >= 16 * 1024 * 1024)
                {
                    throw new InvalidDataException("Frame too large");
                }

                Array.Resize(ref buffer, buffer.Length * 2);
            }

            var bytesRead = await _stream.ReadAsync(buffer.AsMemory(filled), cancellationToken);

            if (bytesRead == 0)
            {
                return;
            }

            decoder.Apply(buffer.AsSpan(filled, bytesRead));
            filled += bytesRead;
            frames.Clear();
            var used = YahooFrameCodec.Parse(buffer.AsSpan(0, filled), FrameDirection.ClientToServer, frames);

            if (used > 0)
            {
                Buffer.BlockCopy(buffer, used, buffer, 0, filled - used);
                filled -= used;
            }

            foreach (var frame in frames)
            {
                if (frame.Kind == FrameKind.Exit)
                {
                    return;
                }

                var postedFrame = frame;
                _loop.Post(() => Handle(postedFrame));
            }
        }
    }

    /// <summary>How long a write may stall (a client that stopped reading) before the connection is dropped.</summary>
    public static TimeSpan WriteTimeout { get; set; } = TimeSpan.FromSeconds(30);

    private async Task WriteLoopAsync(Keystream encoder, CancellationToken cancellationToken)
    {
        var signal = _outgoingSignal.Reader;
        // One stall timer for the connection, armed only while a write is in progress.
        using var stall = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        try
        {
            while (await signal.WaitToReadAsync(cancellationToken))
            {
                signal.TryRead(out _);
                WireWriter batch;

                lock (_outgoingLock)
                {
                    if (_outgoing.Length == 0)
                    {
                        continue;
                    }

                    // _sending is always empty here (cleared after the previous write).
                    batch = _outgoing;
                    _outgoing = _sending;
                    _sending = batch;
                }

                var bytes = batch.WrittenMemory;
                encoder.Apply(bytes.Span);
                stall.CancelAfter(WriteTimeout);
                await _stream.WriteAsync(bytes, stall.Token);
                await _stream.FlushAsync(stall.Token);
                stall.CancelAfter(Timeout.InfiniteTimeSpan);
                batch.Clear();
            }
        }
        finally
        {
            // A failed or stalled write ends the connection, so its players leave their rooms
            // (Java: YahooConnectionId.flush -> requestClose).
            Shutdown();
        }
    }

    /// <summary>Handles one frame on the game loop.</summary>
    /// <remarks>
    /// Frames that arrived before a disconnect are still handled (as Java finished each frame before reading
    /// the next): the disconnect's own cleanup is queued behind them.
    /// </remarks>
    private void Handle(YahooFrame frame)
    {
        switch (frame.Kind)
        {
            case FrameKind.Open:
                Open(frame.Name ?? "");
                break;
            case FrameKind.Data:
            case FrameKind.LargeData:
                if (_ports.TryGetValue(frame.Port, out var session))
                {
                    // The codec gives each frame its own copy of the payload.
                    session.Receive(frame.Payload);
                }
                else
                {
                    _log.LogDebug("{Remote} sent data for unopened port {Port}", RemoteAddress, frame.Port);
                }

                break;
            case FrameKind.Close:
                if (_ports.TryGetValue(frame.Port, out var closing))
                {
                    closing.Close();
                }

                break;
            default:
                throw new InvalidDataException($"Unexpected frame {frame.Kind} from client");
        }
    }

    private void Open(string yport)
    {
        // The connection is already closing (a failed write shuts it down while the read loop may still be
        // posting frames): a session opened now could never be sent anything and would never be closed.
        if (_portsClosed)
        {
            return;
        }

        var room = _lobby.FindRoom(yport);

        if (room is null || _ports.ContainsKey(room.Index))
        {
            // Java ignored an open for an unknown room, leaving the client waiting for ever.
            EnqueueFail(room is null ? $"Room {yport} does not exist" : $"Room {yport} is already open");
            return;
        }

        var session = _lobby.OpenSession(yport, index => new PortLink(this, index, yport));

        if (session is not null)
        {
            _ports[room.Index] = session;
        }
    }

    /// <summary>Queues a <c>'d'</c>/<c>'e'</c> frame with a room message.</summary>
    private void EnqueueData(int port, ReadOnlySpan<byte> payload)
    {
        lock (_outgoingLock)
        {
            if (IsClosed)
            {
                return;
            }

            YahooFrameCodec.WriteData(_outgoing, port, payload);
        }

        SignalOutgoing();
    }

    /// <summary>Queues the open reply: <c>'o'</c> UTF(yport) int32 port.</summary>
    private void EnqueueOpened(string yport, int port)
    {
        lock (_outgoingLock)
        {
            if (IsClosed)
            {
                return;
            }

            _outgoing.WriteByte((byte)FrameKind.Open);
            _outgoing.WriteString(yport);
            _outgoing.WriteInt(port);
        }

        SignalOutgoing();
    }

    /// <summary>Queues <c>'c'</c> int32 port. (Java wrote a stray short 4 before the port, which the Java client misread.)</summary>
    private void EnqueueClosed(int port)
    {
        lock (_outgoingLock)
        {
            if (IsClosed)
            {
                return;
            }

            _outgoing.WriteByte((byte)FrameKind.Close);
            _outgoing.WriteInt(port);
        }

        SignalOutgoing();
    }

    /// <summary>Queues <c>'f'</c> UTF(reason).</summary>
    private void EnqueueFail(string reason)
    {
        lock (_outgoingLock)
        {
            if (IsClosed)
            {
                return;
            }

            _outgoing.WriteByte((byte)FrameKind.Fail);
            _outgoing.WriteString(reason);
        }

        SignalOutgoing();
    }

    private bool IsClosed => Volatile.Read(ref _closed) != 0;

    private void SignalOutgoing() => _outgoingSignal.Writer.TryWrite(true);

    /// <summary>Closes the socket (from any thread); open room channels are closed on the game loop.</summary>
    public void Shutdown()
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0)
        {
            return;
        }

        _outgoingSignal.Writer.TryComplete();
        _cancellation.Cancel();
        _loop.Post(() =>
        {
            _portsClosed = true;

            foreach (var session in _ports.Values.ToArray())
            {
                session.Close();
            }

            _ports.Clear();
        });
    }

    /// <summary>One room channel on this connection.</summary>
    private sealed class PortLink : IClientLink
    {
        private readonly LegacyConnection _connection;
        private readonly int _port;
        private bool _closed;

        public PortLink(LegacyConnection connection, int port, string yport)
        {
            _connection = connection;
            _port = port;
            connection.EnqueueOpened(yport, port);
        }

        public string RemoteAddress => _connection.RemoteAddress;

        public void Send(ReadOnlyMemory<byte> message)
        {
            if (_closed)
            {
                return;
            }

            _connection.EnqueueData(_port, message.Span);
        }

        public void Close()
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            _connection.EnqueueClosed(_port);
            _connection._ports.Remove(_port);
        }
    }
}
