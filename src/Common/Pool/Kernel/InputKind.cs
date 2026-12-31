namespace YPool.Common.Pool.Kernel;

/// <summary>What a player's hands do to the controls, and the rest of what happens to them.</summary>
public enum InputKind
{
    /// <summary>A finger or a button of the mouse goes down.</summary>
    Press,

    /// <summary>It moves.</summary>
    Drag,

    /// <summary>It comes up.</summary>
    Release,

    /// <summary>It is taken away: the phone wanted the touch for something else, or the window lost the mouse.</summary>
    TakeAway,
    KeyDown,
    KeyUp,

    /// <summary>The window lost the keyboard.</summary>
    LoseKeys,

    /// <summary>Some time has passed: an arrow key that is down turns the cue on.</summary>
    Tick,

    /// <summary>The server has answered the player's last move.</summary>
    Answer,

    /// <summary>It is time to tell the other screens how the cue lies.</summary>
    Tell,
}
