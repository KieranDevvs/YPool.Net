using System;
using YPool.Common.Pool;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Games;

/// <summary>Port of <c>common.utils.ByteArrayData</c>: a small signed-byte array (e.g. per-seat game results).</summary>
[SnapshotState(Kind = 9)]
public sealed partial class ByteArrayData : IWireSerializable
{
    private sbyte[] _items;

    public ByteArrayData() => _items = [];

    public ByteArrayData(int length) => _items = new sbyte[length];

    public int Length => _items.Length;

    public int ByteAt(int index) => _items[index];

    public void SetByte(int index, int value) => _items[index] = (sbyte)value;

    public void Clear() => Array.Clear(_items);

    public void Read(WireReader input)
    {
        int count = input.ReadByte();
        _items = new sbyte[count];

        for (var i = 0; i < count; i++)
        {
            _items[i] = input.ReadByte();
        }
    }

    public void Write(WireWriter output)
    {
        output.WriteByte(_items.Length);

        foreach (var value in _items)
        {
            output.WriteByte(value);
        }
    }
}
