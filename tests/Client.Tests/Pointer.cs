using System;
using System.Collections.Generic;
using System.Linq;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Tests;

/// <summary>The mouse, on whatever window a control is in.</summary>
internal static class Pointer
{
    /// <summary>Clicks the middle of <paramref name="component"/>, where the window draws it.</summary>
    public static void Click(YahooComponent component, ModifierKeys modifiers = ModifierKeys.None)
    {
        Send(component, MouseEventKind.Down, modifiers);
        Send(component, MouseEventKind.Up, modifiers);
    }

    /// <summary>One event at the middle of <paramref name="component"/>.</summary>
    public static void Send(YahooComponent component, MouseEventKind kind, ModifierKeys modifiers = ModifierKeys.None)
    {
        var container = Lay(component);
        container.DispatchEvent(new MouseEvent(container, ClientTime.NowMilliseconds, kind,
            component.GetWorldLeft(container) + component.Width / 2, component.GetWorldTop(container) + component.Height / 2, modifiers));
    }

    /// <summary>Presses <paramref name="component"/> at a place in it, drags to another, and lets go there.</summary>
    /// <param name="component">What is pressed.</param>
    /// <param name="from">Where, from its top left corner.</param>
    /// <param name="to">Where to.</param>
    /// <param name="modifiers">Keys, and Meta for the right button.</param>
    public static void Drag(YahooComponent component, (int X, int Y) from, (int X, int Y) to, ModifierKeys modifiers = ModifierKeys.None)
    {
        var container = Lay(component);
        var left = component.GetWorldLeft(container);
        var top = component.GetWorldTop(container);
        var middle = ((from.X + to.X) / 2, (from.Y + to.Y) / 2);

        foreach (var (kind, (x, y)) in new[] { (MouseEventKind.Down, from), (MouseEventKind.Drag, middle), (MouseEventKind.Drag, to), (MouseEventKind.Up, to) })
        {
            container.DispatchEvent(new MouseEvent(container, ClientTime.NowMilliseconds, kind, left + x, top + y, modifiers));
        }
    }

    /// <summary>The components of type <typeparamref name="T"/> in <paramref name="root"/>.</summary>
    public static IEnumerable<T> Find<T>(YahooComponent root)
        where T : YahooComponent
    {
        if (root is T found)
        {
            yield return found;
        }

        if (root is YahooControl control)
        {
            foreach (var child in control.Children.ToList().SelectMany(Find<T>))
            {
                yield return child;
            }
        }
    }

    /// <summary>The button of <paramref name="root"/> that says <paramref name="caption"/>.</summary>
    public static YahooButton Button(YahooComponent root, string caption) =>
        Find<YahooButton>(root).First(button => Find<YahooLabel>(button).Any(label => label.Caption == caption));

    /// <summary>All that <paramref name="root"/> says, line by line.</summary>
    public static string Text(YahooComponent root) => string.Join("\n", Find<YahooLabel>(root).Select(label => label.Caption));

    /// <summary>The window's content, with everything in its place: a window is laid out as it is drawn.</summary>
    public static YahooContainer Lay(YahooComponent component)
    {
        var container = component.GetContainer() as YahooContainer ?? throw new InvalidOperationException($"{component} isn't in a window.");

        if (container.Owner is YahooFrame frame)
        {
            frame.Surface.Paint()?.Dispose();
        }

        return container;
    }
}
