using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using YPool.Client.Core.Transport;
using YPool.Common.Protocol;
using YPool.Common.Protocol.Wire;
using YPool.Server.Net;
using YPool.Server.Rooms;

namespace YPool.Client.Tests;

/// <summary>
/// One client's connection to the server of a <see cref="SimulatedRoom"/>: the bytes the real one carries, each way later by the room's
/// latency, but no socket and no threads.
/// </summary>
internal sealed class SimulatedTransport(SimulatedRoom room) : ITransport, IClientLink
{
    private static readonly ConnectionLimits Limits = new();

    private readonly Queue<(long Due, byte[] Bytes)> _toServer = new();
    private readonly Queue<(long Due, byte[] Bytes)> _toClient = new();
    private byte[] _arrived = [];
    private TaskCompletionSource? _waiting;
    private ClientSession? _session;
    private int _port;
    private bool _hasGreeted;
    private bool _isLeft;
    private bool _isEnded;
    private long _heardAt = room.Now;
    private long _nextSign = room.Now + SignOfLife;

    private static long SignOfLife => (long)GameProtocol.SignOfLife.TotalMilliseconds;

    /// <summary>Nothing gets through any more, either way, and neither side is told.</summary>
    public bool IsDead { get; set; }

    /// <summary>The same, and what was on its way is lost as well.</summary>
    public void Cut()
    {
        IsDead = true;
        _toServer.Clear();
        _toClient.Clear();
    }

    public string RemoteAddress => "127.0.0.1";

    // ---- the client's end ----

    public ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
    {
        if (!IsDead)
        {
            _toServer.Enqueue((room.Now + room.Latency, data.ToArray()));
        }

        return ValueTask.CompletedTask;
    }

    public async ValueTask<int> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        while (_arrived.Length == 0)
        {
            if (_isLeft || (_isEnded && !IsDead))
            {
                return 0;
            }

            _waiting = new TaskCompletionSource();
            await using var cancelled = cancellationToken.Register(() => _waiting.TrySetCanceled(cancellationToken));
            await _waiting.Task.ConfigureAwait(false);
        }

        var length = Math.Min(buffer.Length, _arrived.Length);
        _arrived.AsSpan(0, length).CopyTo(buffer.Span);
        _arrived = _arrived[length..];

        return length;
    }

    /// <summary>The client closes it: what it has sent still arrives, and then the server hears of the end.</summary>
    public ValueTask DisposeAsync()
    {
        if (!_isLeft)
        {
            _isLeft = true;

            if (!IsDead)
            {
                _toServer.Enqueue((room.Now + room.Latency, []));
            }

            Wake();
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>The client reads on. Without a context it does so in this thread, and at once.</summary>
    private void Wake()
    {
        var context = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        _waiting?.TrySetResult();
        SynchronizationContext.SetSynchronizationContext(context);
    }

    // ---- the server's end ----

    public void Send(ReadOnlySpan<byte> message)
    {
        var frame = new WireWriter();
        FrameCodec.Write(frame, GameProtocol.ChannelOf(_port), message);
        Answer(frame.WrittenMemory.ToArray());
    }

    public void Close() => Answer(FrameOf(ControlMessage.Close(_port)));

    /// <summary>The connection breaks, and both sides hear of it at once.</summary>
    public void End()
    {
        if (_isEnded)
        {
            return;
        }

        _isEnded = true;
        _session?.Close();

        if (!IsDead)
        {
            Wake();
        }
    }

    /// <summary>Whatever is due by now arrives.</summary>
    /// <returns>Something did.</returns>
    public bool Deliver()
    {
        var hasMoved = false;
        Watch();

        while (_toServer.TryPeek(out var up) && up.Due <= room.Now)
        {
            _toServer.Dequeue();
            _heardAt = room.Now;
            Receive(up.Bytes);
            hasMoved = true;
        }

        while (_toClient.TryPeek(out var down) && down.Due <= room.Now)
        {
            _toClient.Dequeue();
            _arrived = [.. _arrived, .. down.Bytes];
            Wake();
            hasMoved = true;
        }

        return hasMoved;
    }

    /// <summary>As the real one: says that the line is alive, and ends it once the client has gone quiet.</summary>
    private void Watch()
    {
        if (_isEnded || !_hasGreeted)
        {
            return;
        }

        if (room.Now - _heardAt > Limits.Silence.TotalMilliseconds)
        {
            End();
        }
        else if (room.Now >= _nextSign)
        {
            _nextSign = room.Now + SignOfLife;
            Answer(FrameOf(ControlMessage.Alive()));
        }
    }

    /// <summary>What the client wrote in one go: its hello, or whole frames. Nothing at all is the end.</summary>
    private void Receive(byte[] bytes)
    {
        if (bytes.Length == 0)
        {
            End();
            return;
        }

        if (!_hasGreeted)
        {
            _hasGreeted = true;
            var isOurs = bytes[^1] == room.ServerVersion;
            Answer(GameProtocol.ServerHello(isOurs ? GameProtocol.Accepted : GameProtocol.UnsupportedVersion));

            return;
        }

        var rest = bytes.AsSpan();

        while (!_isEnded && FrameCodec.TryRead(rest, GameProtocol.MaxClientFrameLength, out var consumed, out var channel, out var payload))
        {
            rest = rest[consumed..];

            if (channel != GameProtocol.ControlChannel)
            {
                _session?.Receive(payload.ToArray());
                continue;
            }

            var control = ControlMessage.Read(payload);

            switch (control.Id)
            {
                case ControlMessageId.Open:
                    _session = room.Lobby.OpenSession(control.Text!, port =>
                    {
                        _port = port;
                        Answer(FrameOf(ControlMessage.Opened(control.Text!, port)));

                        return this;
                    });

                    if (_session is null)
                    {
                        Answer(FrameOf(ControlMessage.Failed(control.Text!)));
                    }

                    break;
                case ControlMessageId.Close:
                    _session?.Close();
                    break;
                case ControlMessageId.Exit:
                    End();
                    break;
            }
        }
    }

    private void Answer(byte[] bytes)
    {
        if (!IsDead && !_isEnded)
        {
            _toClient.Enqueue((room.Now + room.Latency, bytes));
        }
    }

    private static byte[] FrameOf(ControlMessage message)
    {
        var frame = new WireWriter();
        message.WriteFrame(frame);

        return frame.WrittenMemory.ToArray();
    }
}
