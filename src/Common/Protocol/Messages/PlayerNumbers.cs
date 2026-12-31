using System;
using System.Collections.Generic;

namespace YPool.Common.Protocol.Messages;

/// <summary>
/// The players of a room as the rules know them: by numbers, from 1 up. A name keeps its number for as long as anything goes by
/// it (<see cref="KeepOnly"/>). The server and each client number them for themselves: only names are sent.
/// </summary>
public sealed class PlayerNumbers
{
    /// <summary>The number that stands for nobody. Its name is empty.</summary>
    public const int Nobody = 0;

    /// <summary>The number for a name that has none. It is nobody's.</summary>
    public const int Unknown = int.MaxValue;

    private readonly Dictionary<string, int> _numbers = new(StringComparer.Ordinal) { [""] = Nobody };
    private readonly Dictionary<int, string> _names = new() { [Nobody] = "" };
    private int _last;

    /// <summary>How many names have a number, the empty one too.</summary>
    public int Count => _names.Count;

    /// <summary>The player's number: a new one, the first time.</summary>
    public int Of(string name)
    {
        if (!_numbers.TryGetValue(name, out var number))
        {
            number = ++_last;
            _names.Add(number, name);
            _numbers.Add(name, number);
        }

        return number;
    }

    /// <summary>The player's number, or <see cref="Unknown"/> if the name was never seen here. It isn't given one.</summary>
    public int Find(string name) => _numbers.GetValueOrDefault(name, Unknown);

    /// <summary>The player's name. <see cref="Nobody"/> and <see cref="Unknown"/> have an empty one.</summary>
    public string NameOf(int number) => number == Unknown ? "" : _names[number];

    /// <summary>
    /// Forgets every name whose number isn't in <paramref name="needed"/>. Its number is never anybody else's: if the name is seen again, it
    /// gets a new one.
    /// </summary>
    public void KeepOnly(IReadOnlySet<int> needed)
    {
        foreach (var (number, name) in _names)
        {
            if (number != Nobody && !needed.Contains(number))
            {
                _names.Remove(number);
                _numbers.Remove(name);
            }
        }
    }
}
