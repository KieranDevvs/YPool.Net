namespace YPool.Client.Toolkit.Input;

/// <summary>The keyboard focus came to (<see cref="Gained"/>) or left a component or window.</summary>
public sealed class FocusEvent(object? target, bool gained) : UiEvent(target, 0)
{
    public bool Gained { get; } = gained;

    public override string ToString() => Gained ? "GotFocus" : "LostFocus";
}
