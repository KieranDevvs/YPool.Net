using System.Collections.Generic;

namespace YPool.Client.Core.Room;

/// <summary>A table as the room list shows it (Java <c>y.yutils.Table</c>).</summary>
public sealed class TableInfo
{
    internal TableInfo(int number, Dictionary<string, string> properties, long createdTimeMilliseconds)
    {
        Number = number;
        Properties = properties;
        SeatCount = properties.ContainsKey("training") || properties.ContainsKey("automat") ? 1 : 2;
        Seats = new Player?[SeatCount];
        StartTimeMilliseconds = createdTimeMilliseconds;
    }

    public int Number { get; }

    /// <summary>Table options: <c>rd</c> rated, <c>eightBallGame</c>/<c>nineBallGame</c>, <c>training</c>, <c>timer</c>, <c>ff</c> no forced forfeit, <c>dc</c> description.</summary>
    public Dictionary<string, string> Properties { get; internal set; }

    public int SeatCount { get; }

    public Player?[] Seats { get; }

    public List<Player> Watchers { get; } = [];

    /// <summary>0 public, 1 protected, 2 private.</summary>
    public int Privacy { get; internal set; }

    /// <summary>We were invited to this table.</summary>
    public bool Invited { get; internal set; }

    /// <summary>When the table may start (-1 if the server gave no countdown).</summary>
    public long StartTimeMilliseconds { get; }

    /// <summary>The table we're at (null if we're not at it).</summary>
    public PoolTableClient? Client { get; internal set; }

    public bool IsRated => Properties.ContainsKey("rd");

    public bool IsTraining => Properties.ContainsKey("training") || Properties.ContainsKey("automat");

    public bool IsNineBall => Properties.ContainsKey("nineBallGame");

    /// <summary>Seconds per shot, or -1 for no timer.</summary>
    public int TimerSeconds => Common.Pool.PoolGame.GetTimer(Properties);

    public string? Description => Properties.GetValueOrDefault("dc");
}
