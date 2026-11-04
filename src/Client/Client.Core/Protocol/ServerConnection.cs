using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using YPool.Client.Core.Transport;
using YPool.Common.Java;
using YPool.Common.Protocol;

namespace YPool.Client.Core.Protocol;

/// <summary>
/// The client end of the legacy protocol (Java <c>y.net.YahooSocket</c> / <c>YahooConnectionThread</c>):
/// handshake, the two XOR keystreams, and frames. Reading and writing run as async loops; received events are
/// queued and taken by the owner with <see cref="TryTake"/> on its own (UI) thread, so nothing above this class
/// ever runs concurrently.
/// <para>Outgoing frames are encoded straight into a buffer that the write loop swaps out, encrypts and sends
/// in one go, so a burst of messages costs one send and no allocations. The bytes are the same as sending each
/// frame on its own: the keystream runs over the stream in order, and the server reads a stream.</para>
/// </summary>
public sealed class ServerConnection : IAsyncDisposable
{
    private const int ReadBufferSize = 64 * 1024;

    private readonly ITransport _transport;
    private readonly ConcurrentQueue<ConnectionEvent> _inbox = new();
    private readonly CancellationTokenSource _cancellation = new();
    private readonly List<YahooFrame> _frames = [];

    // Outgoing frames: written under the lock into _outgoing; the write loop swaps it with _sending.
    private readonly Lock _outgoingLock = new();

    private readonly Channel<bool> _outgoingSignal = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    private JavaDataWriter _outgoing = new(1024);
    private JavaDataWriter _sending = new(1024);
    private bool _outgoingClosed;

    // Bytes read but not yet parsed (only the handshake and then the read loop touch these, one after the other).
    private byte[] _readBuffer = new byte[ReadBufferSize];
    private int _readFilled;

    private Keystream _encoder = null!;
    private Keystream _decoder = null!;
    private Task _readLoop = Task.CompletedTask;
    private Task _writeLoop = Task.CompletedTask;
    private int _disconnected;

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
        await FillAsync(6, cancellationToken);

        if (!_readBuffer.AsSpan(0, 6).SequenceEqual(YahooFrameCodec.ServerHello))
        {
            throw new InvalidDataException("Illegal connection proxy header");
        }

        Discard(6);
        await _transport.SendAsync(new[] { YahooFrameCodec.ClientHello }, cancellationToken);
        await FillAsync(8, cancellationToken);
        // The first key is the one the client encrypts with, the second the one the server encrypts with.
        _encoder = new Keystream(BinaryPrimitives.ReadInt32BigEndian(_readBuffer));
        _decoder = new Keystream(BinaryPrimitives.ReadInt32BigEndian(_readBuffer.AsSpan(4)));
        Discard(8);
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

    /// <summary>Asks the server to open room <paramref name="yport"/> (frame <c>'o'</c>).</summary>
    public void Open(string yport)
    {
        lock (_outgoingLock)
        {
            if (!CanSend)
            {
                return;
            }

            YahooFrameCodec.WriteOpen(_outgoing, yport);
        }

        SignalOutgoing();
    }

    /// <summary>Sends one message on room channel <paramref name="port"/> (frame <c>'d'</c>, or <c>'e'</c> when large).</summary>
    public void Send(int port, ReadOnlySpan<byte> message)
    {
        lock (_outgoingLock)
        {
            if (!CanSend)
            {
                return;
            }

            YahooFrameCodec.WriteData(_outgoing, port, message);
        }

        SignalOutgoing();
    }

    /// <summary>Says goodbye (frame <c>'X'</c>); the server then closes the connection.</summary>
    public void Exit()
    {
        lock (_outgoingLock)
        {
            if (!CanSend)
            {
                return;
            }

            _outgoing.WriteByte((byte)FrameKind.Exit);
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
            if (_readFilled > 0)
            {
                _decoder.Apply(_readBuffer.AsSpan(0, _readFilled));
                _readFilled = Consume(_readBuffer, _readFilled);
            }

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

                _decoder.Apply(_readBuffer.AsSpan(_readFilled, received));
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

    /// <summary>Parses complete frames from the decrypted bytes, keeping any partial frame at the start.</summary>
    private int Consume(byte[] buffer, int filled)
    {
        _frames.Clear();
        var used = YahooFrameCodec.Parse(buffer.AsSpan(0, filled), FrameDirection.ServerToClient, _frames);

        if (used > 0 && used < filled)
        {
            Buffer.BlockCopy(buffer, used, buffer, 0, filled - used);
        }

        foreach (var frame in _frames)
        {
            _inbox.Enqueue(frame.Kind switch
            {
                FrameKind.Open => new ConnectionEvent(ConnectionEventKind.Opened, frame.Port, frame.Name, default),
                FrameKind.Fail => new ConnectionEvent(ConnectionEventKind.Failed, -1, frame.Name, default),
                FrameKind.Close => new ConnectionEvent(ConnectionEventKind.Closed, frame.Port, null, default),
                FrameKind.Data or FrameKind.LargeData => new ConnectionEvent(ConnectionEventKind.Message, frame.Port, null, frame.Payload),
                _ => throw new InvalidDataException($"Unexpected frame from server: {frame.Kind}"),
            });
        }

        // The frames own copies of their payloads; don't keep them alive until the next read.
        _frames.Clear();

        return filled - used;
    }

    private async Task WriteLoopAsync()
    {
        try
        {
            var signal = _outgoingSignal.Reader;

            while (await signal.WaitToReadAsync(_cancellation.Token))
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

    /// <summary>Encrypts and sends everything written so far, as one send.</summary>
    private async Task FlushAsync()
    {
        JavaDataWriter batch;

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

        var bytes = batch.WrittenMemory;
        _encoder.Apply(bytes.Span);
        await _transport.SendAsync(bytes, _cancellation.Token);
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
