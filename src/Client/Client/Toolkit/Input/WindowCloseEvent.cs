namespace YPool.Client.Toolkit.Input;

/// <summary>The window's close button was pressed.</summary>
public sealed class WindowCloseEvent(object? target) : UiEvent(target, 0)
{
    public override string ToString() => "WindowClose";
}
