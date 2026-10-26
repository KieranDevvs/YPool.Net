using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
/// </summary>
public sealed class ServerConnection : IAsyncDisposable
{
    private readonly ITransport _transport;
    private readonly ConcurrentQueue<ConnectionEvent> _inbox = new();
    private readonly Channel<byte[]> _outbox = Channel.CreateUnbounded<byte[]>(new UnboundedChannelOptions { SingleReader = true });
    private readonly CancellationTokenSource _cancellation = new();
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
        var hello = await ReadExactlyAsync(6, cancellationToken);

        if (!hello.AsSpan().SequenceEqual(YahooFrameCodec.ServerHello))
        {
            throw new InvalidDataException("Illegal connection proxy header");
        }

        await _transport.SendAsync(new[] { YahooFrameCodec.ClientHello }, cancellationToken);
        var keys = await ReadExactlyAsync(8, cancellationToken);
        // The first key is the one the client encrypts with, the second the one the server encrypts with.
        _encoder = new Keystream(BinaryPrimitives.ReadInt32BigEndian(keys));
        _decoder = new Keystream(BinaryPrimitives.ReadInt32BigEndian(keys.AsSpan(4)));
    }

    private readonly List<byte> _pending = [];

    private async Task<byte[]> ReadExactlyAsync(int count, CancellationToken cancellationToken)
    {
        var buffer = new byte[256];

        while (_pending.Count < count)
        {
            var received = await _transport.ReceiveAsync(buffer, cancellationToken);

            if (received == 0)
            {
                throw new EndOfStreamException("The server closed the connection during the handshake.");
            }

            _pending.AddRange(buffer.AsSpan(0, received).ToArray());
        }

        var result = _pending.GetRange(0, count).ToArray();
        _pending.RemoveRange(0, count);

        return result;
    }

    /// <summary>Takes the next received event, if any.</summary>
    public bool TryTake(out ConnectionEvent connectionEvent) => _inbox.TryDequeue(out connectionEvent!);

    /// <summary>Asks the server to open room <paramref name="yport"/> (frame <c>'o'</c>).</summary>
    public void Open(string yport)
    {
        var writer = new JavaDataWriter();
        YahooFrameCodec.WriteOpen(writer, yport);
        Enqueue(writer.ToArray());
    }

    /// <summary>Sends one message on room channel <paramref name="port"/> (frame <c>'d'</c>, or <c>'e'</c> when large).</summary>
    public void Send(int port, ReadOnlySpan<byte> message)
    {
        var writer = new JavaDataWriter(message.Length + 9);
        YahooFrameCodec.WriteData(writer, port, message);
        Enqueue(writer.ToArray());
    }

    /// <summary>Says goodbye (frame <c>'X'</c>); the server then closes the connection.</summary>
    public void Exit() => Enqueue([(byte)FrameKind.Exit]);

    private void Enqueue(byte[] frame)
    {
        if (IsConnected)
        {
            _outbox.Writer.TryWrite(frame);
        }
    }

    private async Task ReadLoopAsync()
    {
        Exception? error = null;

        try
        {
            var buffer = new byte[64 * 1024];
            var filled = 0;

            if (_pending.Count > 0)
            {
                _pending.CopyTo(buffer);
                filled = _pending.Count;
                _decoder.Apply(buffer.AsSpan(0, filled));
                _pending.Clear();
                filled = Consume(buffer, filled);
            }

            while (true)
            {
                if (filled == buffer.Length)
                {
                    Array.Resize(ref buffer, buffer.Length * 2);
                }

                var received = await _transport.ReceiveAsync(buffer.AsMemory(filled), _cancellation.Token);

                if (received == 0)
                {
                    break;
                }

                _decoder.Apply(buffer.AsSpan(filled, received));
                filled = Consume(buffer, filled + received);
            }
        }
        catch (OperationCanceledException)
        {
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
        var frames = new List<YahooFrame>();
        var used = YahooFrameCodec.Parse(buffer.AsSpan(0, filled), FrameDirection.ServerToClient, frames);
        Buffer.BlockCopy(buffer, used, buffer, 0, filled - used);

        foreach (var frame in frames)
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

        return filled - used;
    }

    private async Task WriteLoopAsync()
    {
        try
        {
            await foreach (var frame in _outbox.Reader.ReadAllAsync(_cancellation.Token))
            {
                _encoder.Apply(frame);
                await _transport.SendAsync(frame, _cancellation.Token);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            Disconnect(exception);
        }
    }

    private void Disconnect(Exception? error)
    {
        if (Interlocked.Exchange(ref _disconnected, 1) != 0)
        {
            return;
        }

        _outbox.Writer.TryComplete();
        _inbox.Enqueue(new ConnectionEvent(ConnectionEventKind.Disconnected, -1, null, default, error));
    }

    /// <summary>Closes the connection (after sending what is already queued, best effort).</summary>
    public async ValueTask DisposeAsync()
    {
        _outbox.Writer.TryComplete();

        try
        {
            await _writeLoop.WaitAsync(TimeSpan.FromSeconds(2));
        }
        catch (Exception)
        {
            // Closing anyway.
        }

        _cancellation.Cancel();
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
