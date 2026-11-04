using System.Collections.Generic;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Core.Room;

/// <summary>Builds the property table of a new table the way the Java table-creation dialog did.</summary>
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
    /// The properties in the order Java's <c>Hashtable(7)</c> enumerated them, which is the order the Java client
    /// sent them in (Java <c>PoolTableCreatorDialog</c> + <c>TableCreator</c>).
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
