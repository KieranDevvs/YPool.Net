namespace YPool.Common.Pool.Kernel;

/// <summary>Where a game stands between moves.</summary>
public enum RulesPhase
{
    /// <summary>No game is running: none has started, or the last one is over.</summary>
    Over = 0,

    /// <summary>A game has been set up and waits for both tables to say they are ready.</summary>
    Confirming = 1,

    /// <summary>The shooter is aiming, placing the cue ball or calling a pocket.</summary>
    Aiming = 2,

    /// <summary>The balls are moving.</summary>
    Moving = 3,

    /// <summary>The shooter is choosing solids or stripes.</summary>
    ChoosingGroup = 4,
}
