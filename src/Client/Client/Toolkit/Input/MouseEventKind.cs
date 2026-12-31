namespace YPool.Client.Toolkit.Input;

public enum MouseEventKind
{
    Down,
    Up,
    Move,
    Drag,
    Enter,
    Exit,

    /// <summary>The press is over, but nothing came up: the phone wanted the touch for something else, or the window lost the mouse.</summary>
    TakenAway,
}
