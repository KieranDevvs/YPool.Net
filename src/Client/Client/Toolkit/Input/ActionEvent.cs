namespace YPool.Client.Toolkit.Input;

/// <summary>A control fired (a button pressed, an item chosen, text entered); <see cref="Argument"/> says what with.</summary>
public sealed class ActionEvent(object? target, object? argument = null) : UiEvent(target, 0)
{
    /// <summary>What the control fired with: the text, the chosen item, the new checked state...</summary>
    public object? Argument { get; } = argument;

    /// <summary>A number some actions carry: the cue's <c>CueSprite.PullCueAction</c> gives the pull length.</summary>
    public int Amount { get; init; }

    public override string ToString() => $"Action({Argument})";
}
