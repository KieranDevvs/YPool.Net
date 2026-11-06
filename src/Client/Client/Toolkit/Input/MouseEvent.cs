namespace YPool.Client.Toolkit.Input;

/// <summary>The pointer: pressed, released, moved, dragged (moved while pressed), or entering or leaving a component.</summary>
public sealed class MouseEvent(object? target, long timestamp, MouseEventKind kind, int x, int y, ModifierKeys modifiers = ModifierKeys.None)
    : UiEvent(target, timestamp)
{
    public MouseEventKind Kind { get; } = kind;

    /// <summary>The position, in the coordinates of the component handling the event.</summary>
    public int X { get; set; } = x;

    /// <inheritdoc cref="X"/>
    public int Y { get; set; } = y;

    public ModifierKeys Modifiers { get; } = modifiers;

    /// <summary>For a press: 1 for a single click, 2 for a double click, and so on.</summary>
    public int ClickCount { get; init; }

    /// <summary>The event comes from a finger (or a pen) on a touch screen, not a mouse.</summary>
    public bool IsTouch { get; init; }

    /// <summary>For a drag while dragging an image (<c>StartDrag</c>): the image.</summary>
    public object? DraggedImage { get; set; }

    public bool ShiftDown => (Modifiers & ModifierKeys.Shift) != 0;

    public bool ControlDown => (Modifiers & ModifierKeys.Control) != 0;

    /// <summary>The right button (or the platform's Meta key).</summary>
    public bool MetaDown => (Modifiers & ModifierKeys.Meta) != 0;

    public override void Offset(int deltaX, int deltaY)
    {
        X += deltaX;
        Y += deltaY;
    }

    public override string ToString() => $"Mouse{Kind}({X},{Y}) {Modifiers}";
}
