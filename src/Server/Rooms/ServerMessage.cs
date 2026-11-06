using System;
using System.Collections.Generic;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Rooms;

/// <summary>
/// Builds one message to clients (<see cref="ServerMessageId"/> and its fields): built once, then sent to every
/// recipient of a broadcast as the same bytes. Messages come from a per-thread pool and go back to it when disposed,
/// so building one allocates nothing:
/// <code>using var message = ServerMessage.Create(ServerMessageId.Alert).Text(text);
/// session.Send(message);</code>
/// Sending copies the bytes (see <see cref="IClientLink.Send"/>), so a message may be disposed as soon as it is sent.
/// </summary>
public sealed class ServerMessage : IDisposable
{
    private const int PoolSize = 16;

    // Writers that grew past this (a room snapshot) aren't kept.
    private const int KeptCapacity = 16 * 1024;

    [ThreadStatic]
    private static Stack<ServerMessage>? _threadPool;

    private WireWriter _writer = new(128);
    private bool _rented;

    private ServerMessage()
    {
    }

    /// <summary>A room message.</summary>
    public static ServerMessage Create(ServerMessageId id)
    {
        var pool = _threadPool ??= new Stack<ServerMessage>(PoolSize);
        var message = pool.Count > 0 ? pool.Pop() : new ServerMessage();
        message._rented = true;
        message._writer.WriteByte((byte)id);

        return message;
    }

    /// <summary>A table message: the id, then the table's number.</summary>
    public static ServerMessage Create(ServerMessageId id, int table) => Create(id).Byte(table);

    /// <summary>The message's bytes (valid until it is disposed).</summary>
    public ReadOnlySpan<byte> Span => _writer.WrittenSpan;

    /// <summary>The writer, for fields written by an <see cref="IWireSerializable"/>.</summary>
    public WireWriter Writer => _writer;

    public ServerMessage Byte(int value)
    {
        _writer.WriteByte(value);

        return this;
    }

    public ServerMessage Bool(bool value)
    {
        _writer.WriteBoolean(value);

        return this;
    }

    public ServerMessage Int(int value)
    {
        _writer.WriteInt(value);

        return this;
    }

    public ServerMessage Long(long value)
    {
        _writer.WriteLong(value);

        return this;
    }

    public ServerMessage Count(int value)
    {
        _writer.WriteCount(value);

        return this;
    }

    public ServerMessage Text(string value)
    {
        _writer.WriteString(value);

        return this;
    }

    /// <summary>A count, then key/value pairs (in the dictionary's order).</summary>
    public ServerMessage Properties(IReadOnlyDictionary<string, string> properties)
    {
        _writer.WriteCount(properties.Count);

        foreach (var (key, value) in properties)
        {
            _writer.WriteString(key);
            _writer.WriteString(value);
        }

        return this;
    }

    /// <summary>A count, then the names.</summary>
    public ServerMessage Names(IReadOnlyCollection<string> names)
    {
        _writer.WriteCount(names.Count);

        foreach (var name in names)
        {
            _writer.WriteString(name);
        }

        return this;
    }

    public ServerMessage Data(IWireSerializable data)
    {
        data.Write(_writer);

        return this;
    }

    public void Dispose()
    {
        if (!_rented)
        {
            return;
        }

        _rented = false;

        if (_writer.Capacity > KeptCapacity)
        {
            _writer = new WireWriter(128);
        }
        else
        {
            _writer.Clear();
        }

        var pool = _threadPool ??= new Stack<ServerMessage>(PoolSize);

        if (pool.Count < PoolSize)
        {
            pool.Push(this);
        }
    }
}
