using System.Collections.Generic;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Core.Room;

/// <summary>Builds the property table of a new table the way the original table-creation dialog did.</summary>
public sealed class TableOptions
{
    public bool Rated { get; init; } = true;

    public bool NineBall { get; init; }

    /// <summary>A one-player practice table (8-ball rack, or 9-ball if <see cref="NineBall"/>).</summary>
    public bool Training { get; init; }

    /// <summary>Allow the opponent to force a forfeit when the shot timer runs out (on by default).</summary>
    public bool AllowForceForfeit { get; init; } = true;

    /// <summary>Seconds per shot (the dialog offered a timer; null = no timer).</summary>
    public int? TimerSeconds { get; init; }

    public string? Description { get; init; }

    /// <summary>
    /// The properties in the enumeration order of the original client's hash table (initial capacity 7),
    /// which is the order it sent them in.
    /// </summary>
    public Dictionary<string, string> ToProperties()
    {
        var entries = new List<KeyValuePair<string, string>>();
        void Add(string key, string value) => entries.Add(KeyValuePair.Create(key, value));

        if (Rated && !Training)
        {
            Add("rd", "");
        }

        if (!AllowForceForfeit)
        {
            Add("ff", "");
        }

        if (Training)
        {
            Add("training", "");
        }

        if (!NineBall && !Training)
        {
            Add("eightBallGame", "");

            if (TimerSeconds is { } seconds)
            {
                Add("timer", seconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        if (NineBall)
        {
            Add("nineBallGame", "");

            if (!Training && TimerSeconds is { } seconds)
            {
                Add("timer", seconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        if (!string.IsNullOrWhiteSpace(Description))
        {
            Add("dc", Description.Trim());
        }

        return WirePropertyOrder.Create(entries, 7);
    }
}
