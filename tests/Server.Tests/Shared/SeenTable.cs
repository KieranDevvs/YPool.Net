using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Messages;

namespace YPool.Server.Tests;

/// <summary>A table as one client knows it, from what the server has sent.</summary>
/// <param name="number">The table's number.</param>
/// <param name="opening">Which opening of it this is.</param>
/// <param name="settings">What it was opened with.</param>
/// <param name="description">What its maker said of it.</param>
internal sealed class SeenTable(int number, int opening, TableSettings settings, string description)
{
    /// <summary>The time by the client's clock whenever something comes, so that nothing began before 0.</summary>
    public const long Hour = 3_600_000;

    public int Number => number;

    public int Opening => opening;

    public TableSettings Settings => settings;

    public string Description => description;

    public TableState State { get; set; }

    /// <summary>What the last news did to the balls.</summary>
    public BallsNews News { get; set; }

    /// <summary>The balls, as they were last sent.</summary>
    public TableBalls Balls { get; set; }

    public RailState Rail { get; set; }

    /// <summary>The ball struck last, and how.</summary>
    public int Struck { get; set; }

    public Aim Aim { get; set; }

    public CueView Cue { get; set; }
}
