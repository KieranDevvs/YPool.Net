namespace YPool.Client.Toolkit.Input;

/// <summary>A dragged image (<see cref="UiEvent.Target"/>) was dropped; X and Y are where, for the drag's source.</summary>
public sealed class DragDropEvent(object? image, long timestamp, int x, int y) : UiEvent(image, timestamp)
{
    public int X { get; set; } = x;

    public int Y { get; set; } = y;

    public override void Offset(int deltaX, int deltaY)
    {
        X += deltaX;
        Y += deltaY;
    }

    public override string ToString() => $"DragDrop({X},{Y})";
}
