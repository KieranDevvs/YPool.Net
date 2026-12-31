namespace YPool.Original.Pool;

/// <summary>How a ball came to be where the handler is told it is.</summary>
public enum BallPositionKind
{
    /// <summary>Put there (back at its starting place, or placed), not moved there.</summary>
    Placed = 0,

    /// <summary>Moved there by the physics (or set there while in play).</summary>
    Moved = 1,

    /// <summary>Dropped into a pocket.</summary>
    Pocketed = 2,

    /// <summary>Stopped where it is.</summary>
    Stopped = 3,
}
