using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipelines;
using System.Linq;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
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
/// One connection (TCP, or the browser client's WebSocket) speaking the legacy Yahoo games protocol:
/// the handshake, the XOR keystreams, and multiplexed room channels ("ports").
/// Reading and writing run on their own tasks; every frame is handed to the game loop in arrival order.
/// <para>Frames are parsed where they arrive, in the transport's buffers. Outgoing frames are encoded straight into a
/// buffer (so a broadcast costs no allocation per recipient) that the write loop swaps out, encrypts and writes in one
/// go. The byte stream is the same as writing each frame on its own: the keystream runs over the stream in order, and
/// clients read a stream.</para>
/// </summary>
public sealed class LegacyConnection
{
    /// <summary>The longest frame a client may send, its type byte and header included.</summary>
    public const int MaxFrameLength = 16 * 1024 * 1024;

    private readonly IDuplexPipe _transport;
    private readonly Action _abort;
    private readonly Lobby _lobby;
    private readonly IGameScheduler _loop;
    private readonly ILogger _log;
    private readonly Dictionary<int, ClientSession> _ports = []; // game loop only

    // Outgoing frames: written under the lock into _outgoing; the write loop swaps it with _sending.
    private readonly Lock _outgoingLock = new();

    private readonly Channel<bool> _outgoingSignal = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    private JavaDataWriter _outgoing = new(1024);
    private JavaDataWriter _sending = new(1024);
    private bool _portsClosed; // game loop only
    private readonly CancellationTokenSource _cancellation = new();
    private int _closed;

    /// <param name="transport">The connection's bytes.</param>
    /// <param name="abort">Closes the connection at once, discarding what hasn't been sent (after a write that stalled).</param>
    /// <param name="remoteAddress">The client's address.</param>
    /// <param name="lobby">The rooms.</param>
    /// <param name="loop">The game loop.</param>
    /// <param name="log">Where problems are logged.</param>
    public LegacyConnection(IDuplexPipe transport, Action abort, string remoteAddress, Lobby lobby, IGameScheduler loop, ILogger log)
    {
        _transport = transport;
        _abort = abort;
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
            // Handshake (in the original's order): "YAHOO!", wait for 'Y', then the two keys. The first key is the one the
            // client encrypts with (the server's decode key), the second the one the server encrypts with.
            await _transport.Output.WriteAsync(YahooFrameCodec.ServerHello, cancellationToken);
            var hello = await ReadHelloAsync(cancellationToken);

            if (hello != YahooFrameCodec.ClientHello)
            {
                throw new InvalidDataException("Illegal connection proxy header");
            }

            var decodeKey = RandomNumberGenerator.GetInt32(0, 256);
            var encodeKey = RandomNumberGenerator.GetInt32(0, 256);
            var keys = new byte[8];
            BinaryPrimitives.WriteInt32BigEndian(keys, decodeKey);
            BinaryPrimitives.WriteInt32BigEndian(keys.AsSpan(4), encodeKey);
            await _transport.Output.WriteAsync(keys, cancellationToken);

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

            await _transport.Input.CompleteAsync();
            await _transport.Output.CompleteAsync();
        }
    }

    /// <summary>The client's one-byte reply to the hello; anything after it is left for the read loop.</summary>
    private async Task<byte> ReadHelloAsync(CancellationToken cancellationToken)
    {
        var result = await _transport.Input.ReadAtLeastAsync(1, cancellationToken);

        if (result.Buffer.IsEmpty)
        {
            throw new EndOfStreamException();
        }

        var hello = result.Buffer.FirstSpan[0];
        _transport.Input.AdvanceTo(result.Buffer.GetPosition(1));

        return hello;
    }

    private async Task ReadLoopAsync(Keystream decoder, CancellationToken cancellationToken)
    {
        var input = _transport.Input;
        var frames = new List<YahooFrame>();
        // How much of the start of the buffer is already decrypted: the partial frame the last read left.
        long decrypted = 0;

        while (true)
        {
            var result = await input.ReadAsync(cancellationToken);
            var buffer = result.Buffer;
            Decrypt(decoder, buffer.Slice(decrypted));
            var unparsed = buffer;

            // Parsed at most MaxFrameLength bytes at a time: a longer frame is refused once that much of it has come.
            while (true)
            {
                var window = unparsed.Length > MaxFrameLength ? unparsed.Slice(0, MaxFrameLength) : unparsed;
                frames.Clear();
                var used = YahooFrameCodec.Parse(window, FrameDirection.ClientToServer, frames);

                foreach (var frame in frames)
                {
                    if (frame.Kind == FrameKind.Exit)
                    {
                        return;
                    }

                    var postedFrame = frame;
                    _loop.Post(() => Handle(postedFrame));
                }

                unparsed = unparsed.Slice(used);

                if (window.Length < MaxFrameLength)
                {
                    break;
                }

                if (used == 0)
                {
                    throw new InvalidDataException("Frame too large");
                }
            }

            input.AdvanceTo(unparsed.Start, buffer.End);
            decrypted = unparsed.Length;

            if (result.IsCompleted)
            {
                return;
            }
        }
    }

    /// <summary>
    /// Decrypts received bytes where they are. A pipe hands its buffers over read-only, but these are the
    /// connection's own (the transport's, read by this connection alone), so writing to them is safe.
    /// </summary>
    private static void Decrypt(Keystream decoder, ReadOnlySequence<byte> bytes)
    {
        foreach (var segment in bytes)
        {
            decoder.Apply(MemoryMarshal.AsMemory(segment).Span);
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
                JavaDataWriter batch;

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
                FlushResult flushed;

                try
                {
                    flushed = await _transport.Output.WriteAsync(bytes, stall.Token);
                }
                catch
                {
                    // A write that stalled or failed: what is still waiting to go would never get out.
                    _abort();
                    throw;
                }

                stall.CancelAfter(Timeout.InfiniteTimeSpan);
                batch.Clear();

                if (flushed.IsCompleted)
                {
                    // The client is gone.
                    return;
                }
            }
        }
        finally
        {
            // A failed or stalled write ends the connection, so its players leave their rooms
            // (as in the original).
            Shutdown();
        }
    }

    /// <summary>Handles one frame on the game loop.</summary>
    /// <remarks>
    /// Frames that arrived before a disconnect are still handled (as the original finished each frame before reading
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
            // The original ignored an open for an unknown room, leaving the client waiting for ever.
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

    /// <summary>Queues <c>'c'</c> int32 port. (The original server wrote a stray short 4 before the port, which the original client misread.)</summary>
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
