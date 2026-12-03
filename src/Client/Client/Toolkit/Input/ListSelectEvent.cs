namespace YPool.Client.Toolkit.Input;

/// <summary>A list row was selected; <see cref="Argument"/> is the selection.</summary>
public sealed class ListSelectEvent(object? target, object? argument = null) : UiEvent(target, 0)
{
    public object? Argument { get; } = argument;

    public override string ToString() => $"ListSelect({Argument})";
}
