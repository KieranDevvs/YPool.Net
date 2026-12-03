namespace YPool.Client.Toolkit.Input;

/// <summary>
/// What a <see cref="KeyEvent"/> carries: for a character key (<see cref="KeyEventKind.Press"/>), the character, as
/// the members below for the control characters the toolkit treats specially (any other is its character code:
/// <see cref="KeyEvent.Character"/>); for an action key (<see cref="KeyEventKind.ActionPress"/>), the key.
/// </summary>
public enum KeyCode
{
    /// <summary>No key: what a key press without a character carries.</summary>
    None = 0,

    // Control and a letter: the letter's control character (Control+A is 1, Control+Z 26).

    /// <summary>Control+A: select all.</summary>
    ControlA = 1,

    /// <summary>Control+C: copy.</summary>
    ControlC = 3,

    /// <summary>Control+D: delete the character after the caret (as Delete).</summary>
    ControlD = 4,

    /// <summary>Control+E: types a degree sign.</summary>
    ControlE = 5,

    /// <summary>Control+V: paste.</summary>
    ControlV = 22,

    /// <summary>Control+W: types a question mark.</summary>
    ControlW = 23,

    /// <summary>Control+X: cut.</summary>
    ControlX = 24,

    BackSpace = '\b',
    Tab = '\t',
    Enter = '\n',
    Escape = 27,
    Space = ' ',
    Delete = 127,

    // The action keys (no character).
    Home = 1000,
    End = 1001,
    PageUp = 1002,
    PageDown = 1003,
    Up = 1004,
    Down = 1005,
    Left = 1006,
    Right = 1007,
    F1 = 1008,
    F12 = 1019,
    Insert = 1025,
}
