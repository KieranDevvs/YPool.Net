using System;
using System.Linq;
using YPool.Common.Protocol.Wire;
using YPool.Original.Pool;

namespace YPool.Original.Games;

/// <summary>A growable int list serialised as count + ints.</summary>
[SnapshotState(Kind = 8)]
public sealed partial class IntBuffer : IWireSerializable
{
    private int[] _items;

    public IntBuffer(int capacity = 10) => _items = new int[capacity];

    public int Count { get; private set; }

    public int this[int index] =>
        index < Count ? _items[index] : throw new ArgumentOutOfRangeException(nameof(index));

    public void Add(int value)
    {
        if (Count == _items.Length)
        {
            Array.Resize(ref _items, Math.Max(_items.Length * 2, 1));
        }

        _items[Count++] = value;
    }

    public void AddFloat(float value) => Add(WireWriter.FloatBits(value));

    public float GetFloat(int index) => BitConverter.Int32BitsToSingle(this[index]);

    public void Clear() => Count = 0;

    public void RemoveAt(int index)
    {
        if (index >= Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        Array.Copy(_items, index + 1, _items, index, Count - index - 1);
        Count--;
    }

    public void Read(IWireReader input)
    {
        Clear();
        var count = input.ReadInt();

        // Every value takes at least a byte: a count beyond what is left is malformed (and mustn't be allocated).
        if (count < 0 || count > input.Remaining)
        {
            throw new FormatException($"{count} values in {input.Remaining} bytes");
        }

        for (var i = 0; i < count; i++)
        {
            Add(input.ReadInt());
        }
    }

    public void Write(IWireWriter output)
    {
        output.WriteInt(Count);

        for (var i = 0; i < Count; i++)
        {
            output.WriteInt(_items[i]);
        }
    }

    public override string ToString() => $"[{string.Join(", ", _items.Take(Count))}]";
}
