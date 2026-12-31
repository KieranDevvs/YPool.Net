namespace YPool.Original.Pool;

/// <summary>Where the game is in a turn. The values are the wire's.</summary>
public enum GamePhase
{
    /// <summary>The shooter is aiming (or placing the cue ball).</summary>
    Aiming = 0,

    /// <summary>The balls are moving after a strike, until the shot's result is applied.</summary>
    Moving = 1,

    /// <summary>Never entered by this code; a shot result is still applied in it, as in the original.</summary>
    Reserved = 2,

    /// <summary>The shooter is choosing a group after an open-table pot.</summary>
    ChoosingGroup = 3,
}
