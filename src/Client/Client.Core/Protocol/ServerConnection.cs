using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using YPool.Client.Core.Transport;
using YPool.Common.Protocol;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Core.Protocol;

/// <summary>
/// The client end of <see cref="GameProtocol"/>: the handshake, then frames. Reading and writing run as async loops;
/// received events are queued and taken by the owner with <see cref="TryTake"/> on its own (UI) thread, so nothing
/// above this class ever runs concurrently.
/// <para>Outgoing frames are encoded straight into a buffer that the write loop swaps out and sends in one go, so a
/// burst of messages costs one send and no allocations.</para>
/// </summary>
public sealed class ServerConnection : IAsyncDisposable
{
    private const int ReadBufferSize = 64 * 1024;

    private readonly ITransport _transport;
    private readonly ConcurrentQueue<ConnectionEvent> _inbox = new();
    private readonly CancellationTokenSource _cancellation = new();

    // Outgoing frames: written under the lock into _outgoing; the write loop swaps it with _sending.
    private readonly Lock _outgoingLock = new();

    private readonly Channel<bool> _outgoingSignal = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    private WireWriter _outgoing = new(1024);
    private WireWriter _sending = new(1024);
    private bool _outgoingClosed;

    // Bytes read but not yet parsed (only the handshake and then the read loop touch these, one after the other).
    private byte[] _readBuffer = new byte[ReadBufferSize];
    private int _readFilled;

    private Task _readLoop = Task.CompletedTask;
    private Task _writeLoop = Task.CompletedTask;
    private int _disconnected;
    private int _heard = 1; // the server has sent something since the last TakeHeard

    private ServerConnection(ITransport transport) => _transport = transport;

    /// <summary>Completes once both loops have ended.</summary>
    public Task Completion => Task.WhenAll(_readLoop, _writeLoop);

    public bool IsConnected => Volatile.Read(ref _disconnected) == 0;

    /// <summary>Performs the handshake on <paramref name="transport"/> and starts reading.</summary>
    public static async Task<ServerConnection> StartAsync(ITransport transport, CancellationToken cancellationToken = default)
    {
        var connection = new ServerConnection(transport);
        await connection.HandshakeAsync(cancellationToken);
        connection._readLoop = connection.ReadLoopAsync();
        connection._writeLoop = connection.WriteLoopAsync();

        return connection;
    }

    private async Task HandshakeAsync(CancellationToken cancellationToken)
    {
        await _transport.SendAsync(GameProtocol.ClientHello(), cancellationToken);
        await FillAsync(GameProtocol.ServerHelloLength, cancellationToken);

        if (!_readBuffer.AsSpan(0, GameProtocol.Magic.Length).SequenceEqual(GameProtocol.Magic))
        {
            throw new InvalidDataException("The server doesn't speak the game protocol.");
        }

        var version = _readBuffer[GameProtocol.Magic.Length];
        var status = _readBuffer[GameProtocol.Magic.Length + 1];

        if (status != GameProtocol.Accepted)
        {
            throw new OtherVersionException(version);
        }

        Discard(GameProtocol.ServerHelloLength);
    }

    /// <summary>Reads until at least <paramref name="count"/> unparsed bytes are buffered.</summary>
    private async Task FillAsync(int count, CancellationToken cancellationToken)
    {
        while (_readFilled < count)
        {
            var received = await _transport.ReceiveAsync(_readBuffer.AsMemory(_readFilled), cancellationToken);

            if (received == 0)
            {
                throw new EndOfStreamException("The server closed the connection during the handshake.");
            }

            _readFilled += received;
        }
    }

    /// <summary>Drops the first <paramref name="count"/> buffered bytes.</summary>
    private void Discard(int count)
    {
        Buffer.BlockCopy(_readBuffer, count, _readBuffer, 0, _readFilled - count);
        _readFilled -= count;
    }

    /// <summary>Takes the next received event, if any.</summary>
    public bool TryTake(out ConnectionEvent connectionEvent) => _inbox.TryDequeue(out connectionEvent);

    /// <summary>Asks the server to open room <paramref name="yport"/>.</summary>
    public void Open(string yport) => SendControl(ControlMessage.Open(yport));

    /// <summary>Sends one message on room channel <paramref name="port"/>.</summary>
    public void Send(int port, ReadOnlySpan<byte> message)
    {
        lock (_outgoingLock)
        {
            if (!CanSend)
            {
                return;
            }

            FrameCodec.Write(_outgoing, GameProtocol.ChannelOf(port), message);
        }

        SignalOutgoing();
    }

    /// <summary>Whether the server has sent anything since the last time this was asked.</summary>
    public bool TakeHeard() => Interlocked.Exchange(ref _heard, 0) != 0;

    /// <summary>Says that the line is alive. On one that isn't, that may be what makes the network say so.</summary>
    public void SayAlive() => SendControl(ControlMessage.Alive());

    /// <summary>Takes the line for dead: ends as if it had broken.</summary>
    public void GiveUp() => Disconnect(new TimeoutException("The server has gone quiet."));

    /// <summary>Says goodbye; the server then closes the connection.</summary>
    public void Exit() => SendControl(ControlMessage.Exit());

    private void SendControl(ControlMessage message)
    {
        lock (_outgoingLock)
        {
            if (!CanSend)
            {
                return;
            }

            message.WriteFrame(_outgoing);
        }

        SignalOutgoing();
    }

    /// <summary>Under <see cref="_outgoingLock"/>: whether frames are still accepted.</summary>
    private bool CanSend => !_outgoingClosed && IsConnected;

    private void SignalOutgoing() => _outgoingSignal.Writer.TryWrite(true);

    /// <summary>Stops accepting frames; the write loop sends what is already written, then ends.</summary>
    private void CloseOutgoing()
    {
        lock (_outgoingLock)
        {
            _outgoingClosed = true;
        }

        _outgoingSignal.Writer.TryComplete();
    }

    private async Task ReadLoopAsync()
    {
        Exception? error = null;

        try
        {
            // Bytes that arrived with the handshake.
            _readFilled = Consume(_readBuffer, _readFilled);

            while (true)
            {
                if (_readFilled == _readBuffer.Length)
                {
                    Array.Resize(ref _readBuffer, _readBuffer.Length * 2);
                }

                var received = await _transport.ReceiveAsync(_readBuffer.AsMemory(_readFilled), _cancellation.Token);

                if (received == 0)
                {
                    break;
                }

                Volatile.Write(ref _heard, 1);
                _readFilled = Consume(_readBuffer, _readFilled + received);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception) when (_cancellation.IsCancellationRequested)
        {
            // Closing: the transport was disposed under the read (ObjectDisposedException, IOException...).
        }
        catch (Exception exception)
        {
            error = exception;
        }

        Disconnect(error);
    }

    /// <summary>Queues the complete frames in the buffer, keeping any partial frame at its start.</summary>
    private int Consume(byte[] buffer, int filled)
    {
        var used = 0;

        while (FrameCodec.TryRead(buffer.AsSpan(used, filled - used), GameProtocol.MaxServerFrameLength, out var consumed, out var channel, out var payload))
        {
            used += consumed;

            if (channel != GameProtocol.ControlChannel)
            {
                // Its own copy: the buffer is reused.
                _inbox.Enqueue(new ConnectionEvent(ConnectionEventKind.Message, GameProtocol.PortOf(channel), null, payload.ToArray()));
                continue;
            }

            var control = ControlMessage.Read(payload);

            if (control.Id == ControlMessageId.Alive)
            {
                // Answered here, at once: nobody above needs to know, and a page that isn't shown may not get to it for a minute.
                SayAlive();
                continue;
            }

            _inbox.Enqueue(control.Id switch
            {
                ControlMessageId.Opened => new ConnectionEvent(ConnectionEventKind.Opened, control.Port, control.Text, default),
                ControlMessageId.Failed => new ConnectionEvent(ConnectionEventKind.Failed, -1, control.Text, default),
                ControlMessageId.Close => new ConnectionEvent(ConnectionEventKind.Closed, control.Port, null, default),
                _ => throw new InvalidDataException($"Unexpected control message from the server: {control}"),
            });
        }

        if (used > 0 && used < filled)
        {
            Buffer.BlockCopy(buffer, used, buffer, 0, filled - used);
        }

        return filled - used;
    }

    private async Task WriteLoopAsync()
    {
        try
        {
            var signal = _outgoingSignal.Reader;

            // Uncancellable (a cancellable wait allocates): closing completes the signal, which ends it.
            while (await signal.WaitToReadAsync(CancellationToken.None))
            {
                signal.TryRead(out _);
                await FlushAsync();
            }

            // Anything written just before the close.
            await FlushAsync();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            Disconnect(exception);
        }
    }

    /// <summary>Sends everything written so far, as one send.</summary>
    private async Task FlushAsync()
    {
        WireWriter batch;

        lock (_outgoingLock)
        {
            if (_outgoing.Length == 0)
            {
                return;
            }

            // _sending is always empty here (cleared after the previous send).
            batch = _outgoing;
            _outgoing = _sending;
            _sending = batch;
        }

        await _transport.SendAsync(batch.WrittenMemory, _cancellation.Token);
        batch.Clear();
    }

    private void Disconnect(Exception? error)
    {
        if (Interlocked.Exchange(ref _disconnected, 1) != 0)
        {
            return;
        }

        CloseOutgoing();
        // Stops whichever loop is still running: after a failed write the read loop would otherwise keep
        // queuing messages after Disconnected, with the socket open until dispose.
        _cancellation.Cancel();
        _inbox.Enqueue(new ConnectionEvent(ConnectionEventKind.Disconnected, -1, null, default, error));
    }

    /// <summary>Closes the connection (after sending what is already queued, best effort).</summary>
    public async ValueTask DisposeAsync()
    {
        CloseOutgoing();

        try
        {
            await _writeLoop.WaitAsync(TimeSpan.FromSeconds(2));
        }
        catch (Exception)
        {
            // Closing anyway.
        }

        await _cancellation.CancelAsync();
        await _transport.DisposeAsync();

        try
        {
            await _readLoop;
        }
        catch (Exception)
        {
        }

        Disconnect(null);
    }
}
