namespace YPool.Client.Toolkit.Input;

/// <summary>
/// An input event on the toolkit's components. It starts at a component (<see cref="Target"/>) and, while nothing
/// handles it, travels up through the parents to the window (see <c>YahooComponent.DoEvent</c>).
/// </summary>
public abstract class UiEvent(object? target, long timestamp)
{
    /// <summary>The component (or window) the event is for. The container retargets events it routes.</summary>
    public object? Target { get; set; } = target;

    /// <summary>When it happened, in client milliseconds (0 when not known).</summary>
    public long Timestamp { get; } = timestamp;

    /// <summary>Moves the event's position into a parent's coordinates (a no-op for events without one).</summary>
    public virtual void Offset(int deltaX, int deltaY)
    {
    }
}
