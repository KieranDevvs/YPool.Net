using System.Collections.Generic;
using System.Collections.Immutable;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Core.Room;

/// <summary>A table as the room list shows it.</summary>
public sealed class TableInfo
{
    internal TableInfo(int number, int opening, TableSettings settings, string description)
    {
        Number = number;
        Settings = settings;
        Description = description;
        Seats = new Player?[SeatCount];
        State = TableRules.Open(opening, settings, TableRules.Nobody, 0) with
        {
            There = ImmutableArray<int>.Empty,
            Invited = ImmutableHashSet<int>.Empty,
        };
    }

    public int Number { get; }

    /// <summary>What it was opened with.</summary>
    public TableSettings Settings { get; }

    /// <summary>What its maker says of it, or nothing.</summary>
    public string Description { get; }

    /// <summary>The table as we last heard of it.</summary>
    public TableState State { get; internal set; }

    public int SeatCount => Settings.Training ? 1 : 2;

    public Player?[] Seats { get; }

    /// <summary>Everybody at the table, in the order they came.</summary>
    public List<Player> Watchers { get; } = [];

    public TablePrivacy Privacy => State.Privacy;

    /// <summary>We count as invited to this table.</summary>
    public bool Invited => !State.Invited.IsEmpty;

    /// <summary>The table we're at (null if we're not at it).</summary>
    public PoolTableClient? Client { get; internal set; }
}
