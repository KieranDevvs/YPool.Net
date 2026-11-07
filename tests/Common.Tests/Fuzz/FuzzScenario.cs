namespace YPool.Common.Tests.Fuzz;

/// <summary>What kind of table a fuzzed shot is played on (see <see cref="ShotGenerator"/>).</summary>
public enum FuzzScenario
{
    /// <summary>Balls anywhere, a shot at one of them.</summary>
    Open,

    /// <summary>Balls lying against the cushions, a shot at or along them.</summary>
    Cushions,

    /// <summary>Balls touching in a cluster, a shot into it.</summary>
    Cluster,

    /// <summary>Balls by the pockets' mouths, a hard shot at a pocket.</summary>
    Pockets,

    /// <summary>A shot that only just catches the edge of a ball.</summary>
    Graze,

    /// <summary>A tight rack anywhere on the table, broken hard.</summary>
    Rack,

    /// <summary>A shot a player took in a real game (<see cref="ShotCorpus"/>), as it was or varied a little.</summary>
    Real,
}
