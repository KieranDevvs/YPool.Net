using System;
using Avalonia;
using Avalonia.Controls;
using YPool.Client.Toolkit;

namespace YPool.Client.Hosting;

/// <summary>Frames as Avalonia windows sized to their canvas.</summary>
public sealed class AvaloniaWindowSystem : IWindowSystem
{
    /// <summary>Zoom applied to every new window's canvas.</summary>
    public double Zoom { get; set; } = 1;

    public bool SmoothText { get; set; }

    /// <summary>Called for each window created (to set an icon, an owner…).</summary>
    public event Action<Window, YahooFrame>? WindowCreated;

    public INativeWindow CreateWindow(YahooFrame frame, CanvasSurface surface)
    {
        var window = new FrameWindow(frame, surface, Zoom, SmoothText);
        WindowCreated?.Invoke(window.Window, frame);

        return window;
    }

    public (int Width, int Height) ScreenSize
    {
        get
        {
            var screen = (Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.MainWindow?.Screens.Primary;

            if (screen is null)
            {
                return (1024, 768);
            }

            var workingArea = screen.WorkingArea;

            return ((int)(workingArea.Width / screen.Scaling / Zoom), (int)(workingArea.Height / screen.Scaling / Zoom));
        }
    }

    private sealed class FrameWindow : INativeWindow
    {
        private readonly YahooFrame _frame;
        private readonly CanvasControl _canvas;
        private bool _closing;

        public FrameWindow(YahooFrame frame, CanvasSurface surface, double zoom, bool smoothText)
        {
            _frame = frame;
            _canvas = new CanvasControl(surface) { Zoom = zoom, SmoothText = smoothText };
            Window = new Window
            {
                Title = frame.Title,
                Content = _canvas,
                SizeToContent = SizeToContent.WidthAndHeight,
                CanResize = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            Window.Closing += (_, args) =>
            {
                // Only the user's close button goes to the frame; closing for shutdown (or by the program) goes ahead.
                if (_closing || args.IsProgrammatic || args.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OwnerWindowClosing)
                {
                    return;
                }

                // The frame decides (as for the original's window-destroy event): it hides or disposes itself.
                args.Cancel = true;
                _frame.OnCloseRequested();
            };
            Window.Activated += (_, _) => _canvas.Focus();
            // The window's display frames drive the client clock.
            Window.Opened += (_, _) => ClientClock.Attach(Window);
            Window.Closed += (_, _) => ClientClock.Detach(Window);
        }

        public Window Window { get; }

        public string Title
        {
            get => Window.Title ?? "";
            set => Window.Title = value;
        }

        public bool IsVisible => Window.IsVisible;

        public (int X, int Y) Location
        {
            get
            {
                var position = Window.Position;
                var scale = Window.RenderScaling * _canvas.Zoom;

                return ((int)(position.X / scale), (int)(position.Y / scale));
            }
        }

        public void Show()
        {
            Window.Show();
            Window.Activate();
        }

        public void Hide() => Window.Hide();

        public void Close()
        {
            _closing = true;
            Window.Close();
        }

        public void ToFront() => Window.Activate();

        public void SetCanvasSize(int width, int height) => _canvas.InvalidateMeasure();

        public void SetLocation(int x, int y)
        {
            var scale = Window.RenderScaling * _canvas.Zoom;
            Window.Position = new PixelPoint((int)(x * scale), (int)(y * scale));
        }
    }
}
