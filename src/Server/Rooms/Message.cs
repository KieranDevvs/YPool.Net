using System;
using System.Collections.Generic;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Rooms;

/// <summary>
/// Builds one server→client message: what the Java server wrote with <c>id.write(...)</c> calls up to
/// <c>id.flush()</c>. Build once and send the same bytes to every recipient of a broadcast.
/// </summary>
public sealed class Message
{
    private readonly WireWriter _writer = new(32);

    private Message()
    {
    }

    /// <summary>A room-level message starting with command <paramref name="command"/>.</summary>
    public static Message Room(int command) => new Message().Byte(command);

    /// <summary>A table message: <c>'=' table command</c> (Java <c>YahooTable.writeHeader</c>).</summary>
    public static Message Table(int table, int command) => new Message().Byte('=').Byte(table).Byte(command);

    /// <summary>A message with no command byte (the login reply and the room-open reply).</summary>
    public static Message Raw() => new();

    public Message Byte(int value)
    {
        _writer.WriteByte(value);
        return this;
    }

    public Message Bool(bool value)
    {
        _writer.WriteBoolean(value);
        return this;
    }

    public Message Short(int value)
    {
        _writer.WriteShort(value);
        return this;
    }

    public Message Int(int value)
    {
        _writer.WriteInt(value);
        return this;
    }

    public Message Long(long value)
    {
        _writer.WriteLong(value);
        return this;
    }

    public Message Text(string value)
    {
        _writer.WriteString(value);
        return this;
    }

    /// <summary>Java <c>writeHashtable</c>: short count, then UTF key / UTF value pairs.</summary>
    public Message Hashtable(IReadOnlyDictionary<string, string> table)
    {
        _writer.WriteShort(table.Count);

        foreach (var (key, value) in table)
        {
            _writer.WriteString(key);
            _writer.WriteString(value);
        }

        return this;
    }

    /// <summary>Java <c>writeVector</c>: short count, then UTF strings.</summary>
    public Message Vector(IReadOnlyCollection<string> items)
    {
        _writer.WriteShort(items.Count);

        foreach (var item in items)
        {
            _writer.WriteString(item);
        }

        return this;
    }

    public Message Data(IWireSerializable data)
    {
        data.Write(_writer);
        return this;
    }

    public Message With(Action<WireWriter> write)
    {
        write(_writer);
        return this;
    }

    public byte[] ToArray() => _writer.ToArray();

    public static implicit operator ReadOnlyMemory<byte>(Message message) => message.ToArray();
}
