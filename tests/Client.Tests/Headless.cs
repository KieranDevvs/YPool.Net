using System;
using System.Collections.Generic;
using SkiaSharp;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Tests;

/// <summary>A toolkit container on a canvas surface with no window: for building scenes, sending events and painting.</summary>
internal sealed class Headless : EventOwner, IDisposable
{
    /// <summary>The time of the last tick, in milliseconds. It never goes back: what was to be painted by then would wait.</summary>
    private long _time;

    public Headless(RenderSettings? settings = null)
    {
        Processor = new Processor();
        Container = new YahooContainer(this, Processor);
        Processor.DefaultContainer = Container;
        Surface = new CanvasSurface(Container, settings);
    }

    public Processor Processor { get; }

    public YahooContainer Container { get; }

    public CanvasSurface Surface { get; }

    public List<UiEvent> Unhandled { get; } = [];

    public override bool HandleEvent(UiEvent e)
    {
        Unhandled.Add(e);
        return base.HandleEvent(e);
    }

    /// <summary>Realises the tree at its preferred size (attach, measure, then lay out).</summary>
    public Headless Show()
    {
        // As in the original toolkit, packing realises (attaches) the tree before asking for the preferred size.
        Container.Attach();
        var (width, height) = Container.GetPreferredSize();
        Surface.SetSize(width, height);
        Surface.Paint()?.Dispose();

        return this;
    }

    /// <summary>The mouse: its left button, or the right one with <see cref="ModifierKeys.Meta"/>.</summary>
    public void Send(MouseEventKind kind, int x, int y, ModifierKeys modifiers = ModifierKeys.None) =>
        Container.DispatchEvent(new MouseEvent(Container, Environment.TickCount64, kind, x, y, modifiers) { Hand = modifiers.HasFlag(ModifierKeys.Meta) ? 2 : 0 });

    /// <summary>A finger on a touch screen.</summary>
    /// <param name="kind">What it does.</param>
    /// <param name="x">Where it is.</param>
    /// <param name="y">The same, downwards.</param>
    /// <param name="clickCount">2 for the second tap of a double tap.</param>
    /// <param name="finger">Which finger: 0 for the first.</param>
    public void Touch(MouseEventKind kind, int x, int y, int clickCount = 1, int finger = 0) =>
        Container.DispatchEvent(new MouseEvent(Container, Environment.TickCount64, kind, x, y) { IsTouch = true, ClickCount = clickCount, Hand = 16 + finger });

    public void Send(KeyEventKind kind, KeyCode key, ModifierKeys modifiers = ModifierKeys.None) =>
        Container.DispatchEvent(new KeyEvent(Container, Environment.TickCount64, kind, key, modifiers));

    /// <summary>A character key.</summary>
    public void Send(KeyEventKind kind, char character, ModifierKeys modifiers = ModifierKeys.None) => Send(kind, (KeyCode)character, modifiers);

    /// <summary>Runs timers for <paramref name="milliseconds"/> and paints.</summary>
    public SKBitmap Snapshot(long milliseconds = 30)
    {
        for (long elapsed = 0; elapsed < milliseconds; elapsed += 15)
        {
            _time = Math.Max(_time + 15, Environment.TickCount64);
            Processor.Tick(_time);
        }

        using var image = Surface.Paint()!;
        var bitmap = new SKBitmap(new SKImageInfo(image.Width, image.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        image.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0);

        return bitmap;
    }

    public void Dispose() => Surface.Dispose();
}
