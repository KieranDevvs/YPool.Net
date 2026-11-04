using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using YPool.Client.Toolkit;

namespace YPool.Client.Hosting;

/// <summary>One frame shown as a window on a <see cref="PageWindowSystem"/>.</summary>
public sealed class PageWindow : INativeWindow
{
    private readonly PageWindowSystem _windows;
    private readonly YahooFrame _frame;
    private readonly CanvasControl _canvas;
    private readonly TextBlock _title;
    private bool _placed;

    /// <summary>The page placed the window (it didn't place itself, and hasn't been dragged): its step in the cascade.</summary>
    private int? _autoPlacement;
    private Point? _dragStart;

    internal PageWindow(PageWindowSystem windows, YahooFrame frame, CanvasSurface surface)
    {
        _windows = windows;
        _frame = frame;
        _canvas = new CanvasControl(surface) { Zoom = windows.Zoom, SmoothText = windows.SmoothText };
        _title = new TextBlock
        {
            Text = frame.Title,
            Foreground = Brushes.White,
            FontFamily = windows.TitleFont,
            FontSize = 12,
            FontWeight = FontWeight.Bold,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(6, 0, 4, 0),
        };

        CloseButton = new Button
        {
            Content = new TextBlock { Text = "×", FontFamily = windows.TitleFont, FontSize = 14, FontWeight = FontWeight.Bold, Foreground = Brushes.White },
            Padding = new Thickness(6, 0),
            Margin = new Thickness(0, 2, 2, 2),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Stretch,
            Focusable = false,
        };

        // The frame decides (as for the original's window-destroy event): it hides or disposes itself.
        CloseButton.Click += (_, _) => _frame.OnCloseRequested();

        TitleBar = new DockPanel { Background = new SolidColorBrush(Color.FromRgb(0x00, 0x00, 0x80)), Height = 22 };
        DockPanel.SetDock(CloseButton, Dock.Right);
        TitleBar.Children.Add(CloseButton);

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

        var content = new DockPanel();
        DockPanel.SetDock(TitleBar, Dock.Top);
        content.Children.Add(TitleBar);
        content.Children.Add(_canvas);

        Chrome = new PageWindowChrome(this)
        {
            Child = content,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x40, 0x40, 0x40)),
            BorderThickness = new Thickness(1),
            Background = Brushes.Black,
            BoxShadow = BoxShadows.Parse("0 4 12 0 #60000000"),
            IsVisible = false,
        };

        // A frame often sizes itself just after it's shown: a window the page placed is placed again for its size.
        Chrome.SizeChanged += (_, args) =>
        {
            if (_autoPlacement is not null && args.PreviousSize != args.NewSize)
            {
                Place();
            }
        };

        // Any click in the window brings it to the front.
        Chrome.AddHandler(InputElement.PointerPressedEvent, (_, _) => ToFront(), RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    /// <summary>The window as shown on the page.</summary>
    public Border Chrome { get; }

    public DockPanel TitleBar { get; }

    public Button CloseButton { get; }

    public YahooFrame Frame => _frame;

    public string Title
    {
        get => _title.Text ?? "";
        set => _title.Text = value;
    }

    public bool IsVisible => Chrome.IsVisible && Chrome.Parent is not null;

    public (int X, int Y) Location => ((int)(Canvas.GetLeft(Chrome) / _canvas.Zoom), (int)(Canvas.GetTop(Chrome) / _canvas.Zoom));

    public void Show()
    {
        if (Chrome.Parent is null)
        {
            MoveTo(new Point(double.IsNaN(Canvas.GetLeft(Chrome)) ? 0 : Canvas.GetLeft(Chrome), double.IsNaN(Canvas.GetTop(Chrome)) ? 0 : Canvas.GetTop(Chrome)));
            _windows.Desktop.Children.Add(Chrome);
        }

        if (!_placed)
        {
            _placed = true;
            _windows.PlaceWhenLaidOut(this);
        }

        Chrome.IsVisible = true;
        ToFront();
    }

    public void Hide() => Chrome.IsVisible = false;

    /// <summary>Puts the window where the page places new windows.</summary>
    internal void Place()
    {
        _autoPlacement ??= _windows.NextCascade();
        Chrome.Measure(Size.Infinity);
        var position = _windows.NewWindowPosition(Chrome.DesiredSize, _autoPlacement.Value);
        MoveTo(position);
    }

    public void Close()
    {
        Chrome.IsVisible = false;
        _windows.Desktop.Children.Remove(Chrome);
    }

    public void ToFront()
    {
        Chrome.ZIndex = _windows.NextZIndex();
        _canvas.Focus();
    }

    public void SetCanvasSize(int width, int height) => _canvas.InvalidateMeasure();

    public void SetLocation(int x, int y)
    {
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
        if (!pointer.GetCurrentPoint(TitleBar).Properties.IsLeftButtonPressed)
        {
            return;
        }

        _dragStart = pointer.GetPosition(Chrome);
        _autoPlacement = null;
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
        MoveTo(new Point(Math.Max(0, Math.Round(position.X)), Math.Max(0, Math.Round(position.Y))));
    }

    private void OnTitleReleased(object? sender, PointerReleasedEventArgs pointer)
    {
        _dragStart = null;
        pointer.Pointer.Capture(null);
    }
}
