namespace YPool.Client.Toolkit.Input;

/// <summary>A key, for the component that has the focus.</summary>
public sealed class KeyEvent(object? target, long timestamp, KeyEventKind kind, KeyCode key, ModifierKeys modifiers = ModifierKeys.None)
    : UiEvent(target, timestamp)
{
    public KeyEventKind Kind { get; } = kind;

    /// <summary>The character typed (see <see cref="Character"/>), or the action key.</summary>
    public KeyCode Key { get; } = key;

    /// <summary>The character typed (for a <see cref="KeyEventKind.Press"/> or <see cref="KeyEventKind.Release"/>).</summary>
    public char Character => (char)Key;

    public ModifierKeys Modifiers { get; } = modifiers;

    /// <summary>A key going down (a character or an action key).</summary>
    public bool IsPress => Kind is KeyEventKind.Press or KeyEventKind.ActionPress;

    public bool ShiftDown => (Modifiers & ModifierKeys.Shift) != 0;

    public bool ControlDown => (Modifiers & ModifierKeys.Control) != 0;

    public bool MetaDown => (Modifiers & ModifierKeys.Meta) != 0;

    public override string ToString() => $"Key{Kind}({Key}) {Modifiers}";
}
