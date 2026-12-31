using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipelines;
using System.Linq;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using YPool.Common.Protocol;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;
using YPool.Server.Rooms;

namespace YPool.Server.Net;

/// <summary>
/// One connection (TCP, TLS, or the browser client's WebSocket) speaking <see cref="GameProtocol"/>: the handshake,
/// then frames, multiplexing room channels ("ports") with a control channel. Reading and writing run on their own
/// tasks; every message is handed to the game loop in arrival order.
/// <para>Frames are parsed where they arrive, in the transport's buffers. Outgoing frames are encoded straight into a
/// buffer that the write loop swaps out and writes in one go, so a burst of messages costs one write, and a broadcast
/// is the same bytes for everyone (no per-connection encryption).</para>
/// </summary>
public sealed class GameConnection : IGameWork, IGameFlush
{
    private readonly IDuplexPipe _transport;
    private readonly Action _abort;
    private readonly Lobby _lobby;
    private readonly IGameScheduler _loop;
    private readonly ILogger _log;
    private readonly Dictionary<int, ClientSession> _ports = []; // game loop only
    private readonly FloodRecord _opened = FloodRecord.Rooms(); // game loop only

    // Outgoing frames: written under the lock into _outgoing; the write loop swaps it with _sending.
    private readonly Lock _outgoingLock = new();

    private readonly WakeSignal _outgoingSignal = new();

    private WireWriter _outgoing = new(1024);
    private WireWriter _sending = new(1024);
    private bool _portsClosed; // game loop only
    private bool _flushRequested; // game loop only
    private readonly CancellationTokenSource _cancellation = new();
    private int _closed;
    private volatile bool _isWriting; // set once: the handshake is done
    private volatile bool _isFinishing; // set once
    private long _heard; // when the client last sent anything (Stopwatch)

    /// <param name="transport">The connection's bytes.</param>
    /// <param name="abort">Closes the connection at once, discarding what hasn't been sent (after a write that stalled).</param>
    /// <param name="remoteAddress">The client's address.</param>
    /// <param name="lobby">The rooms.</param>
    /// <param name="loop">The game loop.</param>
    /// <param name="log">Where problems are logged.</param>
    public GameConnection(IDuplexPipe transport, Action abort, string remoteAddress, Lobby lobby, IGameScheduler loop, ILogger log)
    {
        _transport = transport;
        _abort = abort;
        RemoteAddress = remoteAddress;
        _lobby = lobby;
        _loop = loop;
        _log = log;
    }

    public string RemoteAddress { get; }

    public ConnectionLimits Limits { get; init; } = new();

    /// <summary>Runs the connection until either side closes it.</summary>
    public async Task RunAsync(CancellationToken stopping)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stopping, _cancellation.Token);
        var cancellationToken = linked.Token;
        Task? writer = null;
        Task? watch = null;

        try
        {
            if (!await HandshakeAsync(cancellationToken))
            {
                return;
            }

            _isWriting = true;
            writer = WriteLoopAsync(cancellationToken);
            watch = WatchAsync(cancellationToken);
            await ReadLoopAsync(cancellationToken);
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

            try
            {
                await Task.WhenAll(writer ?? Task.CompletedTask, watch ?? Task.CompletedTask);
            }
            catch (Exception)
            {
                // Already disconnected.
            }

            await _transport.Input.CompleteAsync();
            await _transport.Output.CompleteAsync();
        }
    }

    /// <summary>
    /// Reads the client's hello and answers it. False if the connection should end: not this protocol (dropped
    /// without an answer, it may not be a game client at all), or a version this server doesn't speak (told so).
    /// </summary>
    private async Task<bool> HandshakeAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Limits.Handshake);
        ReadResult result;

        try
        {
            result = await _transport.Input.ReadAtLeastAsync(GameProtocol.ClientHelloLength, timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _log.LogDebug("{Remote} sent no hello", RemoteAddress);

            return false;
        }

        if (result.Buffer.Length < GameProtocol.ClientHelloLength)
        {
            throw new EndOfStreamException();
        }

        var hello = result.Buffer.Slice(0, GameProtocol.ClientHelloLength).ToArray();
        _transport.Input.AdvanceTo(result.Buffer.GetPosition(GameProtocol.ClientHelloLength));

        if (!hello.AsSpan(0, GameProtocol.Magic.Length).SequenceEqual(GameProtocol.Magic))
        {
            _log.LogInformation("{Remote} doesn't speak the game protocol", RemoteAddress);

            return false;
        }

        var version = hello[^1];

        if (version != GameProtocol.Version)
        {
            _log.LogInformation("{Remote} speaks protocol version {Version}, not {Ours}", RemoteAddress, version, GameProtocol.Version);
            await _transport.Output.WriteAsync(GameProtocol.ServerHello(GameProtocol.UnsupportedVersion), cancellationToken);

            return false;
        }

        await _transport.Output.WriteAsync(GameProtocol.ServerHello(GameProtocol.Accepted), cancellationToken);

        return true;
    }

    /// <summary>Says every so often that the line is alive, and cuts it once the client hasn't answered for too long.</summary>
    private async Task WatchAsync(CancellationToken cancellationToken)
    {
        Volatile.Write(ref _heard, Stopwatch.GetTimestamp());
        using var timer = new PeriodicTimer(Limits.Silence / 4);

        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            if (Stopwatch.GetElapsedTime(Volatile.Read(ref _heard)) > Limits.Silence)
            {
                _log.LogInformation("{Remote} has gone quiet", RemoteAddress);
                _abort();
                Shutdown();

                return;
            }

            EnqueueControl(ControlMessage.Alive());
        }
    }

    private async Task ReadLoopAsync(CancellationToken cancellationToken)
    {
        var input = _transport.Input;

        while (true)
        {
            var result = await input.ReadAsync(cancellationToken);
            Volatile.Write(ref _heard, Stopwatch.GetTimestamp());
            var reader = new SequenceReader<byte>(result.Buffer);

            while (FrameCodec.TryRead(ref reader, GameProtocol.MaxClientFrameLength, out var channel, out var payload))
            {
                if (!Receive(channel, payload))
                {
                    return;
                }
            }

            input.AdvanceTo(reader.Position, result.Buffer.End);

            if (result.IsCompleted)
            {
                return;
            }
        }
    }

    /// <summary>One frame from the client, on the read loop; false after an exit.</summary>
    private bool Receive(int channel, ReadOnlySequence<byte> payload)
    {
        if (channel == GameProtocol.ControlChannel)
        {
            var control = ControlMessage.Read(payload.IsSingleSegment ? payload.FirstSpan : payload.ToArray());

            switch (control.Id)
            {
                case ControlMessageId.Exit:
                    return false;
                case ControlMessageId.Open:
                    var yport = control.Text!;
                    _loop.Post(() => Open(yport));
                    break;
                case ControlMessageId.Close:
                    var port = control.Port;
                    _loop.Post(() => Close(port));
                    break;
                case ControlMessageId.Alive:
                    break;

                default:
                    throw new InvalidDataException($"Unexpected control message from client: {control}");
            }

            return true;
        }

        // Decoded here, off the game loop: the game logic only ever sees a well-formed message. Nothing decoded
        // refers to the buffer, which is reused once this returns.
        object input;

        try
        {
            input = ClientMessage.Read(payload.IsSingleSegment ? payload.First : payload.ToArray());
        }
        catch (Exception exception) when (exception is FormatException or EndOfStreamException)
        {
            input = exception;
        }

        _loop.Post(this, GameProtocol.PortOf(channel), input);

        return true;
    }

    /// <summary>A room message (or the error decoding one), on the game loop.</summary>
    /// <remarks>
    /// Messages that arrived before a disconnect are still handled (as the original finished each one before
    /// reading the next): the disconnect's own cleanup is queued behind them.
    /// </remarks>
    void IGameWork.Run(int port, object? input)
    {
        if (!_ports.TryGetValue(port, out var session))
        {
            if (_log.IsEnabled(LogLevel.Debug))
            {
                _log.LogDebug("{Remote} sent data for unopened port {Port}", RemoteAddress, port);
            }

            return;
        }

        if (input is ClientMessage message)
        {
            session.Receive(message);
        }
        else
        {
            session.Reject((Exception)input!);
        }
    }

    private void Close(int port)
    {
        if (_ports.TryGetValue(port, out var closing))
        {
            closing.Close();
        }
    }

    private void Open(string yport)
    {
        // The connection is already closing (a failed write shuts it down while the read loop may still be
        // posting messages): a session opened now could never be sent anything and would never be closed.
        if (_portsClosed)
        {
            return;
        }

        // Whoever opens a room can have a sign-in looked up in the database, and an error written in the log, before we know who they are.
        _opened.Log(_lobby.ElapsedMilliseconds);

        if (_opened.IsFlood)
        {
            _log.LogInformation("{Remote} opens rooms without end", RemoteAddress);
            Shutdown();

            return;
        }

        var room = _lobby.FindRoom(yport);

        if (room is null || _ports.ContainsKey(room.Index))
        {
            // The original ignored an open for an unknown room, leaving the client waiting for ever.
            // (A name that long names no room: cut it, so the reason stays within a string's limit.)
            var shown = yport.Length > 100 ? $"{yport[..100]}..." : yport;
            EnqueueControl(ControlMessage.Failed(room is null ? $"Room {shown} does not exist" : $"Room {shown} is already open"));

            return;
        }

        var session = _lobby.OpenSession(yport, index => new PortLink(this, index, yport));

        if (session is not null)
        {
            _ports[room.Index] = session;
        }
    }

    /// <summary>Queues a frame with a room message.</summary>
    private void EnqueueData(int port, ReadOnlySpan<byte> payload)
    {
        lock (_outgoingLock)
        {
            if (IsClosed)
            {
                return;
            }

            FrameCodec.Write(_outgoing, GameProtocol.ChannelOf(port), payload);
        }

        SignalOutgoing();
    }

    private void EnqueueControl(ControlMessage message)
    {
        lock (_outgoingLock)
        {
            if (IsClosed)
            {
                return;
            }

            message.WriteFrame(_outgoing);
        }

        SignalOutgoing();
    }

    private async Task WriteLoopAsync(CancellationToken cancellationToken)
    {
        // One stall timer for the connection, armed only while a write is in progress.
        using var stall = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        try
        {
            // Shutdown completes the signal (before it cancels), which ends the wait.
            while (await _outgoingSignal.WaitAsync())
            {
                WireWriter batch;

                lock (_outgoingLock)
                {
                    if (_outgoing.Length == 0 && _isFinishing)
                    {
                        return;
                    }

                    if (_outgoing.Length == 0)
                    {
                        continue;
                    }

                    // _sending is always empty here (cleared after the previous write).
                    batch = _outgoing;
                    _outgoing = _sending;
                    _sending = batch;
                }

                stall.CancelAfter(Limits.Write);
                FlushResult flushed;

                try
                {
                    flushed = await _transport.Output.WriteAsync(batch.WrittenMemory, stall.Token);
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

                if (_isFinishing)
                {
                    _outgoingSignal.Set();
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

    private bool IsClosed => Volatile.Read(ref _closed) != 0;

    /// <summary>
    /// Wakes the write loop: at once off the game loop, or (on it) when the loop's current burst of work ends, so the
    /// messages of several work items go out in one write.
    /// </summary>
    private void SignalOutgoing()
    {
        if (_loop is GameLoop { IsOnLoop: true } gameLoop)
        {
            if (!_flushRequested)
            {
                _flushRequested = true;
                gameLoop.FlushAfterWork(this);
            }

            return;
        }

        _outgoingSignal.Set();
    }

    void IGameFlush.Flush()
    {
        _flushRequested = false;
        _outgoingSignal.Set();
    }

    /// <summary>Ends the connection once what has been said so far is on its way (from any thread).</summary>
    public void Finish()
    {
        _isFinishing = true;
        _outgoingSignal.Set();

        if (!_isWriting)
        {
            Shutdown();
        }
    }

    /// <summary>Closes the socket (from any thread); open room channels are closed on the game loop.</summary>
    public void Shutdown()
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0)
        {
            return;
        }

        _outgoingSignal.Complete();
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
        private readonly GameConnection _connection;
        private readonly int _port;
        private bool _closed;

        public PortLink(GameConnection connection, int port, string yport)
        {
            _connection = connection;
            _port = port;
            connection.EnqueueControl(ControlMessage.Opened(yport, port));
        }

        public string RemoteAddress => _connection.RemoteAddress;

        public void Send(ReadOnlySpan<byte> message)
        {
            if (_closed)
            {
                return;
            }

            _connection.EnqueueData(_port, message);
        }

        public void Close()
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            _connection.EnqueueControl(ControlMessage.Close(_port));
            _connection._ports.Remove(_port);
        }
    }
}
