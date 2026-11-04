using System;
using System.Collections.Generic;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Core.Room;

/// <summary>Builds one client → server message (Java <c>output.write…</c> up to <c>flush()</c>).</summary>
public sealed class Message
{
    private readonly WireWriter _writer = new(32);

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

    public Message Float(float value)
    {
        _writer.WriteFloat(value);
        return this;
    }

    public Message Text(string value)
    {
        _writer.WriteString(value);
        return this;
    }

    public Message Data(IWireSerializable value)
    {
        value.Write(_writer);
        return this;
    }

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

    public Message With(Action<WireWriter> write)
    {
        write(_writer);
        return this;
    }

    public byte[] ToArray() => _writer.ToArray();

    /// <summary>Empties the message so it can be built again (keeps its buffer).</summary>
    internal Message Reset()
    {
        _writer.Clear();
        return this;
    }
}
