using System;
using System.Collections.Generic;
using SkiaSharp;
using YPool.Client.Awt;
using YPool.Client.Toolkit;

namespace YPool.Client.Tests;

/// <summary>A toolkit container on a canvas surface with no window: for building scenes, sending events and painting.</summary>
internal sealed class Headless : AwtComponent, IDisposable
{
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

    public List<JEvent> Unhandled { get; } = [];

    public override bool HandleEvent(JEvent e)
    {
        Unhandled.Add(e);
        return base.HandleEvent(e);
    }

    /// <summary>Realises the tree at its preferred size (Java: pack, addNotify, reshape).</summary>
    public Headless Show()
    {
        // AWT's pack realises the tree (addNotify) before asking for the preferred size.
        Container.Attach();
        var (width, height) = Container.GetPreferredSize();
        Surface.SetSize(width, height);
        Surface.Paint()?.Dispose();

        return this;
    }

    public void Send(int id, int x, int y, int key = 0, int modifiers = 0) =>
        Container.DispatchEvent(new JEvent(Container, Environment.TickCount64, id, x, y, key, modifiers));

    /// <summary>Runs timers for <paramref name="milliseconds"/> and paints.</summary>
    public SKBitmap Snapshot(long milliseconds = 30)
    {
        for (long elapsed = 0; elapsed < milliseconds; elapsed += 15)
        {
            Processor.Tick(Environment.TickCount64 + elapsed);
        }

        using var image = Surface.Paint()!;
        var bitmap = new SKBitmap(new SKImageInfo(image.Width, image.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        image.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0);

        return bitmap;
    }

    public void Dispose() => Surface.Dispose();
}
