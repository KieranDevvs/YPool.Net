using System.Collections.Generic;
using System.Linq;
namespace YPool.Client.Toolkit;

/// <summary>
/// Windows that exist only in memory: for tests and tools. Every frame shown is listed in <see cref="Windows"/>;
/// paint one with <c>frame.Surface.Paint()</c>.
/// </summary>
public sealed class HeadlessWindowSystem : IWindowSystem
{
    public List<HeadlessWindow> Windows { get; } = [];

    public (int Width, int Height) ScreenSize { get; set; } = (1600, 1200);

    public bool ShowsGamesAlone { get; set; }

    public bool HasPhoneScreen { get; set; }

    public INativeWindow CreateWindow(YahooFrame frame, CanvasSurface surface)
    {
        var window = new HeadlessWindow(this, frame, surface);
        Windows.Add(window);

        return window;
    }

    /// <summary>The visible windows' frames, in creation order.</summary>
    public IEnumerable<YahooFrame> VisibleFrames => Windows.Where(window => window.IsVisible).Select(window => window.Frame);

    public sealed class HeadlessWindow(HeadlessWindowSystem system, YahooFrame frame, CanvasSurface surface) : INativeWindow
    {
        public YahooFrame Frame => frame;

        public CanvasSurface Surface => surface;

        public string Title { get; set; } = frame.Title;

        public bool IsVisible { get; private set; }

        public (int X, int Y) Location { get; private set; }

        public void Show()
        {
            IsVisible = true;
            // A shown window has the focus (as the original's canvas got GOT_FOCUS).
            surface.Container.DispatchEvent(new Input.FocusEvent(surface.Container, gained: true));
        }

        public void Hide() => IsVisible = false;

        public void Close()
        {
            IsVisible = false;
            system.Windows.Remove(this);
        }

        public void ToFront()
        {
        }

        public void SetCanvasSize(int width, int height)
        {
        }

        public void SetLocation(int x, int y) => Location = (x, y);
    }
}
