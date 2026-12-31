namespace YPool.Common.Pool.Kernel;

/// <summary>A ball's group, and a seat's in 8-ball. The values are the wire's.</summary>
public enum BallGroup
{
    /// <summary>No group: the cue ball, the 8-ball, the 9-ball game's balls, or a seat before groups are assigned.</summary>
    None = 0,
    Solids = 0x400,

    /// <summary>The stripes; the 9-ball itself is drawn striped too.</summary>
    Stripes = 0x800,
}
