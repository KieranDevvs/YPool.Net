using System;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// Shows text that is cut off where it stands whole, in a <see cref="WholeTextBox"/> next to the mouse or the finger that rests on it
/// (<see cref="YahooComponent.WholeTextAt"/>).
/// </summary>
/// <param name="container">The window.</param>
internal sealed class WholeText(YahooContainer container) : ITimerHandler
{
    /// <summary>How long the mouse or the finger has to rest, in milliseconds.</summary>
    private const int RestTime = 600;

    /// <summary>How far a resting finger may stray, in pixels.</summary>
    private const int Stray = 8;

    /// <summary>Runs while the mouse or the finger rests on such text and it isn't shown yet.</summary>
    private TimerEntry? _timer;

    private WholeTextBox? _box;

    /// <summary>The text rested on, or null.</summary>
    private string? _text;

    private MouseEvent? _rest;

    /// <summary>What is shown now, or null.</summary>
    public string? Shown => _box is null ? null : _text;

    /// <summary>The mouse or a finger did something, in the container's coordinates.</summary>
    public void Follow(MouseEvent mouse)
    {
        switch (mouse.Kind)
        {
            case MouseEventKind.Move or MouseEventKind.Enter when !mouse.IsTouch:
            case MouseEventKind.Down when mouse.IsTouch:
                RestAt(mouse);
                break;
            case MouseEventKind.Drag when _rest is { IsTouch: true } rest && rest.Hand == mouse.Hand
                && Math.Abs(mouse.X - rest.X) <= Stray && Math.Abs(mouse.Y - rest.Y) <= Stray:
                break;
            default:
                Hide();
                break;
        }
    }

    private void RestAt(MouseEvent mouse)
    {
        var text = TextAt(mouse.X, mouse.Y);

        if (_box is not null && text == _text)
        {
            return;
        }

        Hide();

        if (text is null)
        {
            return;
        }

        _text = text;
        _rest = new MouseEvent(container, mouse.Timestamp, mouse.Kind, mouse.X, mouse.Y, mouse.Modifiers) { Hand = mouse.Hand, IsTouch = mouse.IsTouch };
        _timer = container.Processor.Timers.Add(this, RestTime);
    }

    private string? TextAt(int x, int y)
    {
        var component = container.ComponentAt(x, y);

        return component.WholeTextAt(x - component.GetWorldLeft(container), y - component.GetWorldTop(container));
    }

    public void HandleTimer(long elapsedMs)
    {
        if (_timer is null || _rest is not { } rest)
        {
            return;
        }

        // It may have changed, or gone.
        var text = TextAt(rest.X, rest.Y);
        Hide();

        if (text is null)
        {
            return;
        }

        if (rest.IsTouch)
        {
            // The finger wants to read: nothing comes of its press.
            container.DispatchEvent(new MouseEvent(container, rest.Timestamp, MouseEventKind.TakenAway, rest.X, rest.Y) { Hand = rest.Hand, IsTouch = true });
        }

        _text = text;
        _rest = rest;
        _box = new WholeTextBox(text, container.Width);
        var (left, top) = PlaceFor(_box, rest);
        container.Add(_box, left, top, true);
    }

    /// <summary>Under the mouse, but over a finger, which would hide it; and always in the window.</summary>
    private (int Left, int Top) PlaceFor(WholeTextBox box, MouseEvent rest)
    {
        var width = box.GetPreferredWidth();
        var height = box.GetPreferredHeight();
        var over = rest.Y - height - (rest.IsTouch ? 28 : 6);
        var under = rest.Y + (rest.IsTouch ? 28 : 20);
        var top = rest.IsTouch ? (over >= 0 ? over : under) : under + height <= container.Height ? under : over;

        return (Math.Max(0, Math.Min(rest.IsTouch ? rest.X - (width / 2) : rest.X, container.Width - width)), Math.Max(0, top));
    }

    public void Hide()
    {
        _timer?.Stop();
        _timer = null;
        _text = null;
        _rest = null;

        if (_box is { } box)
        {
            _box = null;
            container.Remove(box);
        }
    }
}
