using System.Collections.Generic;
using YPool.Client.Core.Room;
using YPool.Client.Toolkit;

namespace YPool.Client.Room;

/// <summary>A table as the room shows it: who sits where and who is at it, its place in the list, and its window once we join.</summary>
public sealed class RoomTable
{
    public RoomTable(RoomApplet applet, TableInfo info)
    {
        Info = info;
        Sit = new Id?[info.SeatCount];
        OptionsText = PoolTableOptions.Describe(info.Settings, info.Description, applet);
    }

    /// <summary>The table as the server tells of it.</summary>
    public TableInfo Info { get; }

    public int Number => Info.Number;

    /// <summary>Our table window, while we are at the table.</summary>
    public IRoomTableWindow? Window { get; set; }

    /// <summary>The seats.</summary>
    public Id?[] Sit { get; }

    /// <summary>Everyone at the table (seated or watching).</summary>
    public List<Id> Ids { get; } = [];

    /// <summary>The number of seats (1 a practice table, 2 a game).</summary>
    public int SeatCount => Info.SeatCount;

    /// <summary>The table's height in the table list, options line and separator included.</summary>
    public int ListHeight { get; set; }

    /// <summary>The number of seat rows in the table list.</summary>
    public int ListRows { get; set; }

    /// <summary>The number of seat columns in the table list.</summary>
    public int ListColumns { get; set; }

    /// <summary>The table's top in the table list's content.</summary>
    public int ListTop { get; set; }

    /// <summary>What the table list sorts it by before its number: 2 an open table, 1 a full or protected one, 0 a private one.</summary>
    public int ListGroup { get; set; }

    /// <summary>What it was opened with, as the table list shows it.</summary>
    public string OptionsText { get; }
}
