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
/// <remarks>
/// On a small touch screen (<see cref="FillScreen"/>) there's no room for windows side by side: the room and the
/// tables are screens that cover the page (one at a time, switched from their title bars) and the other windows are
/// dialogs centred over them, everything zoomed to fit.
/// </remarks>
public sealed class PageWindowSystem : IWindowSystem
{
    /// <summary>How far each new window is placed from the previous one.</summary>
    private const int CascadeStep = 24;

    /// <summary>Windows shown before the view had a size: placed once it has one.</summary>
    private readonly List<PageWindow> _waitingForLayout = [];
    private int _topZIndex;
    private int _cascade;

    public PageWindowSystem(bool fillScreen = false)
    {
        FillScreen = fillScreen;
        Desktop = new PageDesktop(fillScreen);
        var scrolling = fillScreen ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        View = new ScrollViewer
        {
            Content = Desktop,
            HorizontalScrollBarVisibility = scrolling,
            VerticalScrollBarVisibility = scrolling,
            Background = new SolidColorBrush(Color.FromRgb(0x99, 0x99, 0x66)),

            // A click gives its window the focus: scrolling to it then would take what was clicked from under the pointer.
            // The page scrolls to a window the game brings up (see PageWindow.ToFront).
            BringIntoViewOnFocusChange = false,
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
            FitAll();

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

    private void FitAll()
    {
        if (FillScreen && HasSize)
        {
            foreach (var chrome in Desktop.Children.OfType<PageWindowChrome>())
            {
                chrome.Window.Fit();
            }
        }
    }

    /// <summary>What the page shows: the windows over a background, scrolling when they don't fit.</summary>
    public ScrollViewer View { get; }

    /// <summary>The page fills a small screen: screens and dialogs instead of windows (see the remarks).</summary>
    public bool FillScreen { get; }

    /// <summary>Which windows are screens, on a page that fills the screen (by default none: they're all dialogs).</summary>
    public Func<YahooFrame, PageWindowRole> Role { get; set; } = _ => PageWindowRole.Dialog;

    public bool ShowsGamesAlone { get; init; }

    public bool HasPhoneScreen { get; init; }

    /// <summary>With a phone screen: the part of the page that it leaves to the table (null: all of it).</summary>
    public Rect? Stage
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                FitAll();
            }
        }
    }

    /// <summary>The screens showing, front first.</summary>
    public PageWindow[] Screens => [.. Windows.Where(window => window.Role != PageWindowRole.Dialog)];

    /// <summary>The page's size, in device-independent pixels.</summary>
    public Size ViewportSize => View.Bounds.Size;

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

    /// <summary>A window was shown, hidden or closed: the screens' menus follow.</summary>
    internal void ScreensChanged()
    {
        var count = Screens.Length;

        foreach (var chrome in Desktop.Children.OfType<PageWindowChrome>())
        {
            chrome.Window.UpdateScreensButton(count);
        }
    }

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
    private sealed class PageDesktop(bool fillScreen) : Canvas
    {
        protected override Size MeasureOverride(Size availableSize)
        {
            base.MeasureOverride(availableSize);

            // Filling the screen, the windows are kept on it: nothing to scroll to.
            if (fillScreen && double.IsFinite(availableSize.Width) && double.IsFinite(availableSize.Height))
            {
                return availableSize;
            }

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
