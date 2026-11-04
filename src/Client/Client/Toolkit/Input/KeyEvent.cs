namespace YPool.Client.Toolkit.Input;

/// <summary>A key, for the component that has the focus.</summary>
public sealed class KeyEvent(object? target, long timestamp, KeyEventKind kind, int key, ModifierKeys modifiers = ModifierKeys.None)
    : UiEvent(target, timestamp)
{
    public KeyEventKind Kind { get; } = kind;

    /// <summary>The character typed, or for an action key one of <see cref="Keys"/>.</summary>
    public int Key { get; } = key;

    public ModifierKeys Modifiers { get; } = modifiers;

    /// <summary>A key going down (a character or an action key).</summary>
    public bool IsPress => Kind is KeyEventKind.Press or KeyEventKind.ActionPress;

    public bool ShiftDown => (Modifiers & ModifierKeys.Shift) != 0;

    public bool ControlDown => (Modifiers & ModifierKeys.Control) != 0;

    public bool MetaDown => (Modifiers & ModifierKeys.Meta) != 0;

    public override string ToString() => $"Key{Kind}({Key}) {Modifiers}";
}
