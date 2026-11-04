using System;
using System.Collections.Generic;
namespace YPool.Common.Protocol.Wire;

/// <summary>
/// Reproduces the iteration order of a Java 8 <c>java.util.Hashtable&lt;String, String&gt;</c>, which the Java
/// server and client used for table properties. The server read them into <c>new Hashtable(count)</c> and wrote
/// them back in enumeration order, and the client's table dialog sent a <c>new Hashtable(7)</c> the same way, so
/// that is the order they went over the wire in.
/// </summary>
public static class WirePropertyOrder
{
    private sealed class Entry(string key, string value, int hash)
    {
        public readonly string Key = key;
        public string Value = value;
        public readonly int Hash = hash;
        public Entry? Next;
    }

    /// <summary>
    /// Builds a dictionary whose enumeration order is the Java Hashtable's after inserting
    /// <paramref name="entries"/> in order into <c>new Hashtable(initialCapacity)</c>.
    /// </summary>
    public static Dictionary<string, string> Create(IEnumerable<KeyValuePair<string, string>> entries, int initialCapacity = 11)
    {
        var capacity = Math.Max(initialCapacity, 1);
        var table = new Entry?[capacity];
        var threshold = (int)Math.Min(capacity * 0.75f, int.MaxValue - 7);
        var count = 0;

        foreach (var (key, value) in entries)
        {
            var hash = StringHash(key);
            var index = (hash & 0x7FFFFFFF) % table.Length;
            var existing = table[index];

            while (existing is not null && !(existing.Hash == hash && existing.Key == key))
            {
                existing = existing.Next;
            }

            if (existing is not null)
            {
                existing.Value = value;
                continue;
            }

            if (count >= threshold)
            {
                table = Rehash(table);
                threshold = (int)Math.Min(table.Length * 0.75f, int.MaxValue - 7);
                index = (hash & 0x7FFFFFFF) % table.Length;
            }

            table[index] = new Entry(key, value, hash) { Next = table[index] };
            count++;
        }

        var result = new Dictionary<string, string>(count, StringComparer.Ordinal);

        for (var i = table.Length - 1; i >= 0; i--)
        {
            for (var entry = table[i]; entry is not null; entry = entry.Next)
            {
                result.Add(entry.Key, entry.Value);
            }
        }

        return result;
    }

    private static Entry?[] Rehash(Entry?[] old)
    {
        var table = new Entry?[old.Length * 2 + 1];

        for (var i = old.Length - 1; i >= 0; i--)
        {
            for (var entry = old[i]; entry is not null;)
            {
                var moving = entry;
                entry = entry.Next;
                var index = (moving.Hash & 0x7FFFFFFF) % table.Length;
                moving.Next = table[index];
                table[index] = moving;
            }
        }

        return table;
    }

    /// <summary>Java <c>String.hashCode</c>.</summary>
    public static int StringHash(string text)
    {
        var hash = 0;

        foreach (var character in text)
        {
            hash = 31 * hash + character;
        }

        return hash;
    }
}
