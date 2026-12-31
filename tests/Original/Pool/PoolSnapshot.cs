using System;
using System.Collections.Generic;
using System.IO;

namespace YPool.Original.Pool;

/// <summary>
/// The complete state of a <see cref="PoolGame"/>: every field the physics and rules read, including the hidden
/// vector caches and the engine's and balls' scratch vectors, which later physics depends on. A snapshot restored
/// into another game (same game type, its own <see cref="PoolContext"/>) continues bit for bit as the original
/// would have, which <see cref="PoolGame.Write"/> (positions only, fresh caches) does not guarantee.
/// <para>The walk over each state type (<see cref="SnapshotStateAttribute"/>) is generated at compile time from its
/// fields, so new fields are included automatically; a field of a type the snapshot can't hold is a compile error
/// unless it is marked <see cref="SnapshotIgnoreAttribute"/>, so nothing is silently left out. Not part of the
/// state: handlers, back references, the game's table properties (a snapshot is restored into a game initialised
/// with the same properties), logs, the static table geometry, and the context's
/// <see cref="PoolContext.MathRandom"/> (used only to shuffle a rack and pick training pockets).</para>
/// </summary>
public sealed class PoolSnapshot
{
    private readonly byte[] _data;

    private PoolSnapshot(byte[] data, int values)
    {
        _data = data;
        ValueCount = values;
    }

    /// <summary>Number of values in the snapshot.</summary>
    public int ValueCount { get; }

    /// <summary>Size of the encoded snapshot in bytes.</summary>
    public int SizeBytes => _data.Length;

    /// <summary>The encoded snapshot (see <see cref="FromBytes"/>).</summary>
    public ReadOnlySpan<byte> Bytes => _data;

    public static PoolSnapshot FromBytes(ReadOnlySpan<byte> data)
    {
        var copy = data.ToArray();
        var count = 0;
        var position = 0;

        while (position < copy.Length)
        {
            ReadVarLong(copy, ref position);
            count++;
        }

        return new PoolSnapshot(copy, count);
    }

    /// <summary>Captures <paramref name="game"/>'s complete state.</summary>
    /// <exception cref="NotSupportedException">A field has a type the snapshot doesn't know how to capture.</exception>
    public static PoolSnapshot Capture(PoolGame game)
    {
        var io = new CaptureIO(withPaths: false);

        lock (game.Engine.SyncRoot)
        {
            Walk(game, io);
        }

        return new PoolSnapshot(io.Encode(), io.Count);
    }

    /// <summary>The state as named values (<c>ball[3].Vel.CachedCos</c> = …), in walk order.</summary>
    public static IReadOnlyList<KeyValuePair<string, long>> Describe(PoolGame game)
    {
        var io = new CaptureIO(withPaths: true);

        lock (game.Engine.SyncRoot)
        {
            Walk(game, io);
        }

        return io.Named;
    }

    /// <summary>
    /// Restores this state into <paramref name="game"/>, which must be initialised (and set up) with the same table
    /// properties and seat count as the captured game. Its handlers are kept.
    /// </summary>
    public void RestoreInto(PoolGame game)
    {
        var io = new SequentialRestoreIO(_data);

        lock (game.Engine.SyncRoot)
        {
            Walk(game, io);
        }

        if (!io.AtEnd)
        {
            throw new InvalidDataException("The snapshot has more values than this game's state (different game type?).");
        }
    }

    /// <summary>
    /// Restores named values (as produced by <see cref="Describe"/>) into <paramref name="game"/>. With
    /// <paramref name="missingAsZero"/>, values left out are zero (files may omit them to stay small).
    /// </summary>
    /// <exception cref="InvalidDataException">A value the game's state needs is missing.</exception>
    public static void Restore(PoolGame game, IReadOnlyDictionary<string, long> values, bool missingAsZero = false)
    {
        var io = new NamedRestoreIO(values, missingAsZero);

        lock (game.Engine.SyncRoot)
        {
            Walk(game, io);
        }
    }

    /// <summary>Captures the state restored from named values, as a snapshot.</summary>
    public static PoolSnapshot FromNamed(PoolGame scratch, IReadOnlyDictionary<string, long> values, bool missingAsZero = false)
    {
        Restore(scratch, values, missingAsZero);
        return Capture(scratch);
    }

    private static void Walk(PoolGame game, StateIO io) => new SnapshotWalker(game, io).Run();

    // ---- encoding: zigzag varints ----

    private static void WriteVarLong(List<byte> output, long value)
    {
        var encoded = (ulong)((value << 1) ^ (value >> 63));

        while (encoded >= 0x80)
        {
            output.Add((byte)(encoded | 0x80));
            encoded >>= 7;
        }

        output.Add((byte)encoded);
    }

    private static long ReadVarLong(byte[] data, ref int position)
    {
        ulong encoded = 0;
        var shift = 0;

        while (true)
        {
            if (position >= data.Length)
            {
                throw new InvalidDataException("Truncated snapshot.");
            }

            var nextByte = data[position++];
            encoded |= (ulong)(nextByte & 0x7f) << shift;

            if ((nextByte & 0x80) == 0)
            {
                break;
            }

            shift += 7;
        }

        return (long)(encoded >> 1) ^ -(long)(encoded & 1);
    }

    // ---- value sources and sinks ----

    internal abstract class StateIO
    {
        public abstract bool Restoring { get; }

        /// <summary>Capturing: records <paramref name="current"/> and returns it. Restoring: returns the stored value.</summary>
        public abstract long Value(string path, long current);

        /// <summary>
        /// The walk entered the field at <paramref name="path"/> (in <paramref name="parentPath"/>), whose former
        /// name, if it was renamed, is <paramref name="formerName"/>.
        /// </summary>
        public virtual void EnterField(string parentPath, string path, string name, string? formerName)
        {
        }
    }

    private sealed class CaptureIO(bool withPaths) : StateIO
    {
        private readonly List<byte> _bytes = new(4096);

        public List<KeyValuePair<string, long>> Named { get; } = [];

        public int Count { get; private set; }

        public override bool Restoring => false;

        public override long Value(string path, long current)
        {
            Count++;

            if (withPaths)
            {
                Named.Add(KeyValuePair.Create(path, current));
            }
            else
            {
                WriteVarLong(_bytes, current);
            }

            return current;
        }

        public byte[] Encode() => [.. _bytes];
    }

    private sealed class SequentialRestoreIO(byte[] data) : StateIO
    {
        private int _position;

        public bool AtEnd => _position == data.Length;

        public override bool Restoring => true;

        public override long Value(string path, long current)
        {
            if (_position >= data.Length)
            {
                throw new InvalidDataException($"The snapshot ends before {path} (different game type?).");
            }

            return ReadVarLong(data, ref _position);
        }
    }

    private sealed class NamedRestoreIO(IReadOnlyDictionary<string, long> values, bool missingAsZero) : StateIO
    {
        /// <summary>Field paths whose spelling in older files differs (a field on the way was renamed).</summary>
        private readonly Dictionary<string, string> _formerPaths = new(StringComparer.Ordinal);

        public override bool Restoring => true;

        public override long Value(string path, long current) =>
            values.TryGetValue(path, out var stored) || values.TryGetValue(FormerPath(path), out stored) ? stored
            : missingAsZero ? 0
            : throw new InvalidDataException($"Missing state value {path}");

        public override void EnterField(string parentPath, string path, string name, string? formerName)
        {
            var parent = FormerPath(parentPath);

            if (formerName is not null || parent != parentPath)
            {
                _formerPaths[path] = $"{parent}.{formerName ?? name}";
            }
        }

        /// <summary>
        /// <paramref name="path"/> as an older file spells it: the longest field path it starts with that was
        /// renamed, then the rest (an index or a reference marker) unchanged.
        /// </summary>
        private string FormerPath(string path)
        {
            for (var end = path.Length; end > 0; end = path.LastIndexOfAny(['.', '[', '#'], end - 1))
            {
                if (_formerPaths.TryGetValue(path[..end], out var former))
                {
                    return $"{former}{path[end..]}";
                }
            }

            return path;
        }
    }
}
