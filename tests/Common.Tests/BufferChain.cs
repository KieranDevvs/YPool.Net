using System;
using System.Buffers;
using System.Collections.Generic;

namespace YPool.Common.Tests;

/// <summary>Bytes split into several buffers, as a pipe hands them over.</summary>
internal sealed class BufferChain : ReadOnlySequenceSegment<byte>
{
    private BufferChain(ReadOnlyMemory<byte> memory, long runningIndex)
    {
        Memory = memory;
        RunningIndex = runningIndex;
    }

    /// <summary><paramref name="data"/> cut at <paramref name="cuts"/> (offsets, ascending).</summary>
    public static ReadOnlySequence<byte> Split(byte[] data, IEnumerable<int> cuts)
    {
        var first = new BufferChain(ReadOnlyMemory<byte>.Empty, 0);
        var last = first;
        var from = 0;

        foreach (var cut in cuts)
        {
            last = last.Append(data.AsMemory(from, cut - from));
            from = cut;
        }

        last = last.Append(data.AsMemory(from));

        return new ReadOnlySequence<byte>(first, 0, last, last.Memory.Length);
    }

    private BufferChain Append(ReadOnlyMemory<byte> memory)
    {
        var next = new BufferChain(memory, RunningIndex + Memory.Length);
        Next = next;

        return next;
    }
}
