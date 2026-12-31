using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Hosting;

/// <summary>
/// One frame shown as a window on a <see cref="PageWindowSystem"/>. On a page that fills a small screen
/// (<see cref="PageWindowSystem.FillScreen"/>) the room and the tables are screens instead (see
/// <see cref="PageWindowRole"/>), and a table's screen shows its game, zoomed to fill it, until asked for the whole
/// window.
/// </summary>
public sealed class PageWindow : INativeWindow
{
    /// <summary>The title bar's height on a small touch screen: room for a finger.</summary>
    private const int TouchTitleHeight = 34;

    /// <summary>Dialogs on a small screen: the gap kept around them, and how far they're enlarged at most.</summary>
    private const double DialogMargin = 8;
    private const double DialogMaximumZoom = 1.75;

    /// <summary>The room on a small screen: the smallest it's laid out at (the zoom shrinks to keep it), and its zoom limits.</summary>
    private const double ScreenMinimumWidth = 720;
    private const double ScreenMinimumHeight = 480;
    private const double ScreenMinimumZoom = 0.5;
    private const double ScreenMaximumZoom = 2;

    /// <summary>Above every screen: dialogs stay in front of the room and the tables.</summary>
    private const int DialogLayer = 1_000_000;

    private static readonly IBrush OverlayBrush = new SolidColorBrush(Color.FromArgb(0x99, 0x00, 0x00, 0x00));

    // The buttons' icons, drawn (the bundled font has no symbols), on a 24-pixel square.
    private const string MenuIcon = "M4,7 H20 M4,12 H20 M4,17 H20";
    private const string ZoomIcon = "M4,9 V4 H9 M15,4 H20 V9 M20,15 V20 H15 M9,20 H4 V15";
    private const string AnticlockwiseIcon = "M12,4 A8,8 0 1 0 20,12 M17,15 L20,12 L23,15";
    private const string ClockwiseIcon = "M12,4 A8,8 0 1 1 4,12 M1,15 L4,12 L7,15";

    private readonly PageWindowSystem _windows;
    private readonly YahooFrame _frame;
    private readonly CanvasControl _canvas;
    private readonly TextBlock _title;
    private readonly PageWindowRole _role;
    private bool _placed;

    /// <summary>The page placed the window (it didn't place itself, and hasn't been dragged): its step in the cascade.</summary>
    private int? _autoPlacement;
    private Point? _dragStart;

    /// <summary>A screen shows its <see cref="YahooFrame.FocusArea"/> (the game), rather than the whole window.</summary>
    private bool _showFocus = true;

    /// <summary>A dialog on a small screen was dragged: it's kept where it was put (on the screen), not centred.</summary>
    private bool _moved;

    /// <summary>A screen's switch between its game and the whole window (in the title bar), and the way back (over the game).</summary>
    private readonly Button? _focusButton;
    private readonly Panel? _focusOverlay;

    /// <summary>Over a table's game on an upright screen: it's bigger sideways.</summary>
    private Border? _turnHint;

    /// <summary>The other screens (in the title bar, while there are any).</summary>
    private readonly Button? _screensButton;

    internal PageWindow(PageWindowSystem windows, YahooFrame frame, CanvasSurface surface)
    {
        _windows = windows;
        _frame = frame;
        _role = windows.FillScreen ? windows.Role(frame) : PageWindowRole.Dialog;
        _canvas = new CanvasControl(surface) { Zoom = windows.Zoom, SmoothText = windows.SmoothText };
        var touch = windows.FillScreen;
        _title = new TextBlock
        {
            Text = frame.Title,
            Foreground = Brushes.White,
            FontFamily = windows.TitleFont,
            FontSize = touch ? 14 : 12,
            FontWeight = FontWeight.Bold,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(6, 0, 4, 0),
        };

        CloseButton = TitleButton(new TextBlock
        {
            Text = "×",
            FontFamily = windows.TitleFont,
            FontSize = touch ? 20 : 14,
            FontWeight = FontWeight.Bold,
            Foreground = Brushes.White,
        }, touch);

        // The frame decides (as for the original's window-destroy event): it hides or disposes itself.
        CloseButton.Click += (_, _) => _frame.OnCloseRequested();

        TitleBar = new DockPanel { Background = new SolidColorBrush(Color.FromRgb(0x00, 0x00, 0x80)), Height = touch ? TouchTitleHeight : 22 };
        DockPanel.SetDock(CloseButton, Dock.Right);
        TitleBar.Children.Add(CloseButton);

        if (IsScreen)
        {
            _focusButton = TitleButton(Icon(ZoomIcon), touch);
            ToolTip.SetTip(_focusButton, "Zoom to the table");
            _focusButton.Click += (_, _) => ShowFocus(true);
            DockPanel.SetDock(_focusButton, Dock.Right);
            TitleBar.Children.Add(_focusButton);

            _screensButton = TitleButton(Icon(MenuIcon), touch);
            ToolTip.SetTip(_screensButton, "Switch window");
            _screensButton.Click += (_, _) => ShowMenu(_screensButton, focus: false);
            DockPanel.SetDock(_screensButton, Dock.Left);
            TitleBar.Children.Add(_screensButton);
        }

        if (windows.TitleIcon is { } icon)
        {
            var iconImage = new Image { Source = icon, Width = 16, Height = 16, Margin = new Thickness(4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(iconImage, Dock.Left);
            TitleBar.Children.Add(iconImage);
        }

        TitleBar.Children.Add(_title);
        TitleBar.PointerPressed += OnTitlePressed;
        TitleBar.PointerMoved += OnTitleMoved;
        TitleBar.PointerReleased += OnTitleReleased;

        Control content;

        if (IsScreen)
        {
            // The canvas centred on the screen, with the game's buttons over the space around it.
            _canvas.HorizontalAlignment = HorizontalAlignment.Center;
            _canvas.VerticalAlignment = VerticalAlignment.Center;
            _focusOverlay = FocusOverlay();
            var stage = new Panel { Children = { _canvas, _focusOverlay } };
            var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
            Grid.SetRow(stage, 1);
            grid.Children.Add(TitleBar);
            grid.Children.Add(stage);
            content = grid;
        }
        else
        {
            var dock = new DockPanel();
            DockPanel.SetDock(TitleBar, Dock.Top);
            dock.Children.Add(TitleBar);
            dock.Children.Add(_canvas);
            content = dock;
        }

        Chrome = new PageWindowChrome(this)
        {
            Child = content,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x40, 0x40, 0x40)),
            BorderThickness = IsScreen ? default : new Thickness(1),
            Background = Brushes.Black,
            BoxShadow = IsScreen ? default : BoxShadows.Parse("0 4 12 0 #60000000"),
            IsVisible = false,
        };

        if (windows.HasPhoneScreen && !IsScreen)
        {
            // The page shows what is in it (PhoneScreen).
            Chrome.Opacity = 0;
            Chrome.IsHitTestVisible = false;
        }

        // A frame often sizes itself just after it's shown: a window the page placed is placed again for its size.
        Chrome.SizeChanged += (_, args) =>
        {
            if (_autoPlacement is not null && args.PreviousSize != args.NewSize && !IsScreen)
            {
                Place();
            }
        };

        // Any click in the window brings it to the front; the page stays still under the pointer.
        Chrome.AddHandler(InputElement.PointerPressedEvent, (_, _) => Raise(), RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    /// <summary>The window as shown on the page.</summary>
    public Border Chrome { get; }

    public DockPanel TitleBar { get; }

    public Button CloseButton { get; }

    public YahooFrame Frame => _frame;

    /// <summary>How the window is shown (always <see cref="PageWindowRole.Dialog"/> unless the page fills the screen).</summary>
    public PageWindowRole Role => _role;

    /// <summary>The canvas (for tests).</summary>
    public CanvasControl CanvasControl => _canvas;

    /// <summary>A screen is showing only its game.</summary>
    public bool IsShowingFocus => IsScreen && _canvas.Viewport is not null;

    public string Title
    {
        get => _title.Text ?? "";
        set => _title.Text = value;
    }

    public bool IsVisible => Chrome.IsVisible && Chrome.Parent is not null;

    public (int X, int Y) Location => ((int)(OrZero(Canvas.GetLeft(Chrome)) / _canvas.Zoom), (int)(OrZero(Canvas.GetTop(Chrome)) / _canvas.Zoom));

    private bool IsScreen => _role != PageWindowRole.Dialog;

    private static double OrZero(double value) => double.IsNaN(value) ? 0 : value;

    private static Avalonia.Controls.Shapes.Path Icon(string data) => new()
    {
        Data = Geometry.Parse(data),
        Stroke = Brushes.White,
        StrokeThickness = 2.25,
        StrokeLineCap = PenLineCap.Round,
        StrokeJoin = PenLineJoin.Round,
        Width = 24,
        Height = 24,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private static Button TitleButton(Control content, bool touch) => new()
    {
        Content = content,
        Padding = new Thickness(touch ? 12 : 6, 0),
        MinWidth = touch ? 40 : 0,
        Margin = new Thickness(0, 2, 2, 2),
        Background = Brushes.Transparent,
        BorderThickness = new Thickness(0),
        VerticalAlignment = VerticalAlignment.Stretch,
        HorizontalContentAlignment = HorizontalAlignment.Center,
        VerticalContentAlignment = VerticalAlignment.Center,
        Focusable = false,
    };

    /// <summary>
    /// Over a screen's game: the way back to the whole window (top left) and, under it, fine aim (the arrow keys, which
    /// turn the cue a little at a time and faster while held). They sit in the space around the game when there is any.
    /// </summary>
    private Panel FocusOverlay()
    {
        var overlay = new Grid { IsVisible = false };
        var whole = OverlayButton(MenuIcon, HorizontalAlignment.Left, VerticalAlignment.Top);
        whole.PointerReleased += (_, args) =>
        {
            ShowMenu(whole, focus: true);
            args.Handled = true;
        };
        overlay.Children.Add(whole);
        overlay.Children.Add(KeyButton(AnticlockwiseIcon, KeyCode.Left, HorizontalAlignment.Left));
        overlay.Children.Add(KeyButton(ClockwiseIcon, KeyCode.Right, HorizontalAlignment.Right));

        _turnHint = new Border
        {
            Background = OverlayBrush,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 6),
            Margin = new Thickness(56, 8),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            IsHitTestVisible = false,
            Child = new TextBlock
            {
                Text = "Turn your phone sideways for a bigger table",
                FontFamily = _windows.TitleFont,
                FontSize = 14,
                Foreground = Brushes.White,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = Avalonia.Media.TextAlignment.Center,
            },
        };
        overlay.Children.Add(_turnHint);

        return overlay;
    }

    private static Border OverlayButton(string icon, HorizontalAlignment horizontal, VerticalAlignment vertical) => new()
    {
        Width = 44,
        Height = 44,
        Margin = new Thickness(4),
        CornerRadius = new CornerRadius(22),
        Background = OverlayBrush,
        HorizontalAlignment = horizontal,
        VerticalAlignment = vertical,
        Child = Icon(icon),
    };

    /// <summary>A button that holds a key down while it's pressed.</summary>
    private Border KeyButton(string icon, KeyCode key, HorizontalAlignment horizontal)
    {
        var button = OverlayButton(icon, horizontal, VerticalAlignment.Bottom);
        var held = false;

        button.PointerPressed += (_, args) =>
        {
            held = true;
            args.Pointer.Capture(button);
            _frame.FocusGame();
            _canvas.SendKey(KeyEventKind.ActionPress, key);
            args.Handled = true;
        };

        void Release(PointerEventArgs args)
        {
            if (held)
            {
                held = false;
                args.Pointer.Capture(null);
                _canvas.SendKey(KeyEventKind.ActionRelease, key);
            }

            args.Handled = true;
        }

        button.PointerReleased += (_, args) => Release(args);
        button.PointerCaptureLost += (_, _) =>
        {
            if (held)
            {
                held = false;
                _canvas.SendKey(KeyEventKind.ActionRelease, key);
            }
        };

        return button;
    }

    /// <summary>A screen shows its game (when it has one) or the whole window.</summary>
    public void ShowFocus(bool focus)
    {
        _showFocus = focus;
        Fit();
    }

    /// <summary>
    /// The screens' menu: over a table's game (<paramref name="focus"/>), the way back to the whole window and the
    /// window's buttons beside the game first; then the other screens, and the page's own entries (full screen).
    /// </summary>
    private void ShowMenu(Control anchor, bool focus)
    {
        var menu = new MenuFlyout();

        void Group()
        {
            if (menu.Items.Count > 0 && menu.Items[^1] is not Separator)
            {
                menu.Items.Add(new Separator());
            }
        }

        void Add(string header, bool enabled, Action action)
        {
            var item = new MenuItem
            {
                Header = header,
                FontFamily = _windows.TitleFont,
                FontSize = _windows.FillScreen ? 16 : 12,
                MinHeight = _windows.FillScreen ? 40 : 0,
                IsEnabled = enabled,
            };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }

        if (focus)
        {
            Add("Exit full screen", true, () => ShowFocus(false));
            Group();

            foreach (var command in _frame.Commands)
            {
                Add(command.Label, command.Enabled, command.Run);
            }
        }

        var screens = _windows.Screens;

        if (screens.Length > 1)
        {
            Group();

            foreach (var window in screens)
            {
                Add(window.Title, window != this, window.ToFront);
            }
        }

        Group();

        if (menu.Items.Count > 0 && menu.Items[^1] is Separator separator)
        {
            menu.Items.Remove(separator);
        }

        menu.ShowAt(anchor);
    }

    public void Show()
    {
        if (Chrome.Parent is null)
        {
            MoveTo(new Point(OrZero(Canvas.GetLeft(Chrome)), OrZero(Canvas.GetTop(Chrome))));
            _windows.Desktop.Children.Add(Chrome);
        }

        if (!_placed)
        {
            _placed = true;
            _windows.PlaceWhenLaidOut(this);
        }

        Chrome.IsVisible = true;
        ToFront();
        _windows.ScreensChanged();
    }

    public void Hide()
    {
        Chrome.IsVisible = false;
        _windows.ScreensChanged();
    }

    /// <summary>Puts the window where the page places new windows (on a page filling the screen: fits it to the screen).</summary>
    internal void Place()
    {
        if (_windows.FillScreen)
        {
            Fit();

            return;
        }

        _autoPlacement ??= _windows.NextCascade();
        Chrome.Measure(Size.Infinity);
        var position = _windows.NewWindowPosition(Chrome.DesiredSize, _autoPlacement.Value);
        MoveTo(position);
    }

    /// <summary>
    /// On a page filling the screen: a screen covers it, its canvas (or its game) zoomed to fit and centred (the room
    /// laid out for the screen's size); a dialog is zoomed to fit (enlarged a little when it's small) and centred, or
    /// kept on the screen where it was dragged.
    /// </summary>
    internal void Fit()
    {
        var viewport = _windows.ViewportSize;

        if (!_windows.FillScreen || viewport.Width < 1 || viewport.Height < 1)
        {
            return;
        }

        if (IsScreen)
        {
            FitScreen(viewport);
        }
        else
        {
            FitDialog(viewport);
        }
    }

    private void FitScreen(Size viewport)
    {
        MoveTo(default);
        Chrome.Width = viewport.Width;
        Chrome.Height = viewport.Height;

        if (_windows is { HasPhoneScreen: true, Stage: { Width: > 0, Height: > 0 } stage } && _frame.FocusArea is { } game)
        {
            ShowOnStage(viewport, stage, game);

            return;
        }

        var focus = _role == PageWindowRole.FixedScreen && _showFocus ? _frame.FocusArea : null;
        TitleBar.IsVisible = focus is null;
        _frame.IsFocusAlone = focus is not null;
        _focusOverlay!.IsVisible = focus is not null;
        _turnHint!.IsVisible = viewport.Height > viewport.Width;
        _focusButton!.IsVisible = focus is null && _frame.FocusArea is not null;
        var width = viewport.Width;
        var height = viewport.Height - (TitleBar.IsVisible ? TitleBar.Height : 0);

        if (_role == PageWindowRole.ResizableScreen)
        {
            // Laid out for the screen, at a zoom that keeps it from getting too cramped.
            var zoom = Math.Clamp(Math.Min(width / ScreenMinimumWidth, height / ScreenMinimumHeight), ScreenMinimumZoom, ScreenMaximumZoom);
            SetZoom(zoom);
            _canvas.Viewport = null;
            var size = ((int)Math.Floor(width / zoom), (int)Math.Floor(height / zoom));

            if (_frame.Size != size)
            {
                _frame.SetSize(size.Item1, size.Item2);
            }

            return;
        }

        _canvas.Viewport = focus;
        var (shownWidth, shownHeight) = _canvas.ShownSize;

        if (shownWidth > 0 && shownHeight > 0)
        {
            SetZoom(Math.Min(width / shownWidth, height / shownHeight));
        }
    }

    /// <summary>The game alone, as large as goes where the phone screen has left room for it.</summary>
    private void ShowOnStage(Size viewport, Rect stage, Drawing.PixelRectangle game)
    {
        TitleBar.IsVisible = false;
        _focusOverlay!.IsVisible = false;
        _frame.IsFocusAlone = true;
        _canvas.Viewport = game;
        _canvas.Margin = new Thickness(stage.X, stage.Y, Math.Max(0, viewport.Width - stage.Right), Math.Max(0, viewport.Height - stage.Bottom));
        SetZoom(Math.Min(stage.Width / game.Width, stage.Height / game.Height));
    }

    private void FitDialog(Size viewport)
    {
        var (width, height) = _frame.Size;

        if (width < 1 || height < 1)
        {
            return;
        }

        var border = Chrome.BorderThickness;
        var frameWidth = border.Left + border.Right;
        var frameHeight = border.Top + border.Bottom + TitleBar.Height;
        var zoom = Math.Min((viewport.Width - DialogMargin * 2 - frameWidth) / width, (viewport.Height - DialogMargin * 2 - frameHeight) / height);
        zoom = Math.Clamp(zoom, 0.25, DialogMaximumZoom);
        SetZoom(zoom);

        // Its size at that zoom (it's only measured at the next layout).
        var size = new Size(width * zoom + frameWidth, height * zoom + frameHeight);
        var left = Math.Round((viewport.Width - size.Width) / 2);
        var top = Math.Round((viewport.Height - size.Height) / 2);

        if (_moved)
        {
            left = Math.Clamp(OrZero(Canvas.GetLeft(Chrome)), 0, Math.Max(0, viewport.Width - size.Width));
            top = Math.Clamp(OrZero(Canvas.GetTop(Chrome)), 0, Math.Max(0, viewport.Height - size.Height));
        }

        MoveTo(new Point(Math.Max(0, left), Math.Max(0, top)));
    }

    private void SetZoom(double zoom)
    {
        if (Math.Abs(_canvas.Zoom - zoom) > 1e-9)
        {
            _canvas.Zoom = zoom;
        }
    }

    public void Close()
    {
        Chrome.IsVisible = false;
        _windows.Desktop.Children.Remove(Chrome);
        _windows.ScreensChanged();
    }

    /// <summary>The game brings the window up: in front of the others, and the page scrolls to it if it wasn't the one in use.</summary>
    public void ToFront()
    {
        var inUse = _canvas.IsFocused;
        Raise();

        if (!inUse)
        {
            // A new window has no size or place until it's laid out. This comes after that, and before the next click.
            Dispatcher.UIThread.Post(ScrollTo, DispatcherPriority.Loaded);
        }
    }

    /// <summary>Puts the window in front of the others and gives it the keyboard.</summary>
    private void Raise()
    {
        Chrome.ZIndex = _windows.NextZIndex() + (_windows.FillScreen && !IsScreen ? DialogLayer : 0);
        _canvas.Focus();
    }

    /// <summary>Scrolls the page to the whole window, or to its top left corner if it's bigger than the page.</summary>
    private void ScrollTo()
    {
        if (IsVisible)
        {
            Chrome.BringIntoView();
        }
    }

    /// <summary>The screens are now these: a screen offers a switch to the others while there are any.</summary>
    internal void UpdateScreensButton(int screens)
    {
        if (_screensButton is not null)
        {
            _screensButton.IsVisible = screens > 1;
        }
    }

    public void SetCanvasSize(int width, int height)
    {
        _canvas.InvalidateMeasure();

        // A table's game area is only known once it's laid out (it's packed after it's created).
        if (_windows.FillScreen && IsVisible)
        {
            Fit();
        }
    }

    public void SetLocation(int x, int y)
    {
        // On a page filling the screen, the page places every window.
        if (_windows.FillScreen)
        {
            _placed = true;

            return;
        }

        MoveTo(new Point(x * _canvas.Zoom, y * _canvas.Zoom));
        _placed = true;
        _autoPlacement = null;
        _windows.ForgetPlacement(this);
    }

    /// <summary>Moves the window on the page (the page's scrollable size follows).</summary>
    private void MoveTo(Point position)
    {
        Canvas.SetLeft(Chrome, position.X);
        Canvas.SetTop(Chrome, position.Y);
        _windows.Desktop.InvalidateMeasure();
    }

    private void OnTitlePressed(object? sender, PointerPressedEventArgs pointer)
    {
        // A screen covers the page: there's nowhere to drag it.
        if (IsScreen || !pointer.GetCurrentPoint(TitleBar).Properties.IsLeftButtonPressed)
        {
            return;
        }

        _dragStart = pointer.GetPosition(Chrome);
        _autoPlacement = null;
        _moved = true;
        _windows.ForgetPlacement(this);
        pointer.Pointer.Capture(TitleBar);
        pointer.Handled = true;
    }

    private void OnTitleMoved(object? sender, PointerEventArgs pointer)
    {
        if (_dragStart is not { } start)
        {
            return;
        }

        // Keep the title bar on the page, so the window can always be dragged back.
        var position = pointer.GetPosition(_windows.Desktop) - start;
        var x = Math.Max(0, Math.Round(position.X));
        var y = Math.Max(0, Math.Round(position.Y));

        if (_windows.FillScreen)
        {
            var viewport = _windows.ViewportSize;
            x = Math.Min(x, Math.Max(0, viewport.Width - Chrome.Bounds.Width));
            y = Math.Min(y, Math.Max(0, viewport.Height - Chrome.Bounds.Height));
        }

        MoveTo(new Point(x, y));
    }

    private void OnTitleReleased(object? sender, PointerReleasedEventArgs pointer)
    {
        _dragStart = null;
        pointer.Pointer.Capture(null);
    }
}
