namespace YPool.Client.Toolkit.Input;

/// <summary>A scroll bar moved; <see cref="Value"/> is its new position.</summary>
public sealed class ScrollEvent(object? target, int value) : UiEvent(target, 0)
{
    public int Value { get; } = value;

    public override string ToString() => $"Scroll({Value})";
}
