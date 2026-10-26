using System.Collections.Generic;
using YPool.Client.Toolkit;

namespace YPool.Client.Room;

/// <summary>
/// <c>y.yutils.Table</c>: the room's view of a table: number, properties, who sits where and who is at it, and its
/// table window once we join.
/// </summary>
public sealed class RoomTable
{
    public RoomTable(RoomApplet applet, int number, IReadOnlyDictionary<string, string> properties, long time)
    {
        Number = number;
        Properties = properties;
        SeatCount = Training = applet.TableSettings.IsTraining(properties);
        Sit = new Id?[applet.TableSettings.GetSitCount()];
        PropertiesText = applet.TableSettings.ToString(properties, applet);
        Time = time;
    }

    public int Number { get; }

    /// <summary>Java <c>time</c>: when the table may start (client clock), or -1.</summary>
    public long Time { get; }

    public IReadOnlyDictionary<string, string> Properties { get; set; }

    /// <summary>Java <c>yahooTable</c>: our table window, while we are at the table.</summary>
    public object? YahooTable { get; set; }

    /// <summary>Java <c>sit</c>: the seats.</summary>
    public Id?[] Sit { get; }

    /// <summary>Java <c>ids</c>: everyone at the table (seated or watching).</summary>
    public List<Id> Ids { get; } = [];

    /// <summary>
    /// Java <c>training</c>: starts as the seat count (1 a practice table, 2 a game); the table list then counts
    /// it down as players sit (it is the number of free seats).
    /// </summary>
    public int Training { get; set; }

    /// <summary>Java <c>automat</c>: the number of seats (1 a practice table, 2 a game).</summary>
    public int SeatCount { get; }

    /// <summary>Java <c>a</c>: the table's height in the table list, options line and separator included.</summary>
    public int ListHeight { get; set; }

    /// <summary>Java <c>b</c>: the number of seat rows in the table list.</summary>
    public int ListRows { get; set; }

    /// <summary>Java <c>c</c>: the number of seat columns in the table list.</summary>
    public int ListColumns { get; set; }

    /// <summary>Java <c>d</c>: the table's top in the table list's content.</summary>
    public int ListTop { get; set; }

    /// <summary>Java <c>strProperties</c>: the options text shown in the table list.</summary>
    public string? PropertiesText { get; set; }

    public int Privacy { get; set; }

    public bool Invited { get; set; }
}
