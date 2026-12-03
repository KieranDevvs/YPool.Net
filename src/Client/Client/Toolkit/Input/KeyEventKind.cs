namespace YPool.Client.Toolkit.Input;

public enum KeyEventKind
{
    /// <summary>A character key went down (<see cref="KeyEvent.Key"/> is the character).</summary>
    Press,

    /// <summary>A character key came up.</summary>
    Release,

    /// <summary>A non-character key went down (<see cref="KeyEvent.Key"/> is one of <see cref="KeyCode"/>: arrows, Home, F1...).</summary>
    ActionPress,

    /// <summary>A non-character key came up.</summary>
    ActionRelease,
}
