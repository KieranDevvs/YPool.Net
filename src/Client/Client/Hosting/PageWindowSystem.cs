using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using YPool.Client.Toolkit;

namespace YPool.Client.Hosting;

/// <summary>
/// Frames as windows inside one view, for platforms with a single view and no windows of their own (the
/// browser). Each frame gets a title bar to drag it by and a close button; clicking a window brings it to the
/// front. The view scrolls when the windows don't fit.
/// </summary>
public sealed class PageWindowSystem : IWindowSystem
{
    /// <summary>How far each new window is placed from the previous one.</summary>
    private const int CascadeStep = 24;

    /// <summary>Windows shown before the view had a size: placed once it has one.</summary>
    private readonly List<PageWindow> _waitingForLayout = [];
    private int _topZIndex;
    private int _cascade;

    public PageWindowSystem()
    {
        Desktop = new PageDesktop();
        View = new ScrollViewer
        {
            Content = Desktop,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = new SolidColorBrush(Color.FromRgb(0x99, 0x99, 0x66)),
        };

        // The view's display frames drive the client clock.
        View.AttachedToVisualTree += (_, _) =>
        {
            if (TopLevel.GetTopLevel(View) is { } topLevel)
            {
                ClientClock.Attach(topLevel);
            }
        };

        View.SizeChanged += (_, _) =>
        {
            if (HasSize && _waitingForLayout.Count > 0)
            {
                foreach (var window in _waitingForLayout.ToArray())
                {
                    window.Place();
                }

                _waitingForLayout.Clear();
            }
        };
    }

    /// <summary>What the page shows: the windows over a background, scrolling when they don't fit.</summary>
    public ScrollViewer View { get; }

    /// <summary>The panel the windows are on.</summary>
    public Canvas Desktop { get; }

    /// <summary>Zoom applied to every new window's canvas.</summary>
    public double Zoom { get; set; } = 1;

    public bool SmoothText { get; set; }

    /// <summary>The font of the title bars (the browser has no system fonts).</summary>
    public FontFamily TitleFont { get; set; } = FontFamily.Default;

    /// <summary>The icon at the left of the title bars (none if null).</summary>
    public IImage? TitleIcon { get; set; }

    /// <summary>Called for each window created.</summary>
    public event Action<PageWindow, YahooFrame>? WindowCreated;

    public INativeWindow CreateWindow(YahooFrame frame, CanvasSurface surface)
    {
        var window = new PageWindow(this, frame, surface);
        WindowCreated?.Invoke(window, frame);

        return window;
    }

    /// <summary>The visible area, in logical pixels (before the first layout: 1024 × 768).</summary>
    public (int Width, int Height) ScreenSize
    {
        get
        {
            var size = View.Bounds.Size;

            return size.Width < 1 || size.Height < 1 ? (1024, 768) : ((int)(size.Width / Zoom), (int)(size.Height / Zoom));
        }
    }

    /// <summary>The windows showing, front first.</summary>
    public PageWindow[] Windows => [.. Desktop.Children.OfType<PageWindowChrome>().Where(chrome => chrome.IsVisible)
        .OrderByDescending(chrome => chrome.ZIndex).Select(chrome => chrome.Window)];

    internal int NextZIndex() => ++_topZIndex;

    /// <summary>The next window's step in the cascade (0-7).</summary>
    internal int NextCascade() => _cascade++ % 8;

    private bool HasSize => View.Bounds.Width >= 1 && View.Bounds.Height >= 1;

    /// <summary>Places a new window now, or (before the view has a size) as soon as it has one.</summary>
    internal void PlaceWhenLaidOut(PageWindow window)
    {
        if (HasSize)
        {
            window.Place();
        }
        else
        {
            _waitingForLayout.Add(window);
        }
    }

    internal void ForgetPlacement(PageWindow window) => _waitingForLayout.Remove(window);

    /// <summary>Where a window that hasn't been placed goes: centred in the visible area, each one a step down and right.</summary>
    internal Point NewWindowPosition(Size size, int cascade)
    {
        var viewport = View.Bounds.Size;
        var offset = View.Offset;
        var step = CascadeStep * cascade;
        var left = Math.Max(0, (viewport.Width - size.Width) / 2) + offset.X + step;
        var top = Math.Max(0, (viewport.Height - size.Height) / 2) + offset.Y + step;

        return new Point(Math.Round(left), Math.Round(top));
    }

    /// <summary>The windows' panel: as big as the windows reach, so the view scrolls to all of them.</summary>
    private sealed class PageDesktop : Canvas
    {
        protected override Size MeasureOverride(Size availableSize)
        {
            base.MeasureOverride(availableSize);
            var width = 0.0;
            var height = 0.0;

            foreach (var child in Children.Where(child => child.IsVisible))
            {
                width = Math.Max(width, OrZero(GetLeft(child)) + child.DesiredSize.Width);
                height = Math.Max(height, OrZero(GetTop(child)) + child.DesiredSize.Height);
            }

            return new Size(width, height);
        }

        /// <summary>A window not placed yet has no position (NaN): it's at the corner until it is.</summary>
        private static double OrZero(double value) => double.IsNaN(value) ? 0 : value;
    }
}
