namespace YPool.Common.Pool.Kernel;

/// <summary>Where a ball is to be seen.</summary>
public enum Whereabouts
{
    /// <summary>Nowhere: it isn't in this game, or it has dropped and waits for the rail.</summary>
    Unseen,

    OnTable,

    OnRail,
}
