using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Xunit;
using YPool.Client.Hosting;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Tests;

/// <summary>The browser's windows: frames shown as windows on one page (real Avalonia layout and input, headless).</summary>
[Collection("windows")] // YahooFrame.WindowSystem is global
public sealed class PageWindowSystemTests : IDisposable
{
    private readonly PageWindowSystem _windows = new();
    private readonly Window _page;

    public PageWindowSystemTests()
    {
        YahooFrame.WindowSystem = _windows;
        _page = new Window { Width = 1200, Height = 900, Content = _windows.View };
    }

    public void Dispose()
    {
        _page.Close();
        YahooFrame.WindowSystem = null;
    }

    private static TestFrame Frame(string title, int width, int height)
    {
        var frame = new TestFrame(title);
        frame.Container!.Add(new YahooComponent(width, height), 1, 1, 0, 0);

        return frame;
    }

    private void Settle()
    {
        Dispatcher.UIThread.RunJobs();
        _page.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    private static PageWindow WindowOf(YahooFrame frame) => Assert.Single(Array.FindAll(((PageWindowSystem)YahooFrame.WindowSystem!).Windows, window => window.Frame == frame));

    [AvaloniaFact]
    public void AFrameShownBeforeThePageIsLaidOutIsCentredOnceItIs()
    {
        var room = Frame("Room", 600, 400);
        room.Show();
        _page.Show();
        Settle();

        var chrome = WindowOf(room).Chrome;

        // 1200 × 900 page; the window is the frame plus a 22-pixel title bar and a 1-pixel border.
        Assert.Equal(new Size(602, 424), chrome.Bounds.Size);
        Assert.Equal(new Point(299, 238), chrome.Bounds.Position);
        Assert.Equal("Room", WindowOf(room).Title);
        Assert.Equal((1200, 900), _windows.ScreenSize);
    }

    [AvaloniaFact]
    public void NewWindowsCascadeAndTheLatestIsInFront()
    {
        _page.Show();
        Settle();
        var first = Frame("First", 300, 200);
        var second = Frame("Second", 300, 200);
        first.Show();
        second.Show();
        Settle();

        Assert.Equal(new Point(24, 24), WindowOf(second).Chrome.Bounds.Position - WindowOf(first).Chrome.Bounds.Position);
        Assert.Equal([second, first], Array.ConvertAll(_windows.Windows, window => (YahooFrame)window.Frame));

        // A click anywhere in a window brings it to the front.
        _page.MouseDown(WindowOf(first).Chrome.Bounds.Position + new Point(10, 40), MouseButton.Left);
        _page.MouseUp(WindowOf(first).Chrome.Bounds.Position + new Point(10, 40), MouseButton.Left);

        Assert.Equal([first, second], Array.ConvertAll(_windows.Windows, window => (YahooFrame)window.Frame));
    }

    [AvaloniaFact]
    public void AFrameThatSizesItselfAfterShowingIsCentredForItsSize()
    {
        _page.Show();
        Settle();
        var table = new TestFrame("Table");
        table.Show();
        Settle();
        table.Container!.Add(new YahooComponent(640, 480), 1, 1, 0, 0);
        table.Pack();
        Settle();

        Assert.Equal(new Point(279, 198), WindowOf(table).Chrome.Bounds.Position);

        // It fits: nothing to scroll.
        Assert.Equal(_windows.View.Viewport, _windows.View.Extent);
    }

    [AvaloniaFact]
    public void TheTitleBarDragsTheWindow()
    {
        _page.Show();
        var frame = Frame("Table", 300, 200);
        frame.Show();
        Settle();
        var start = WindowOf(frame).Chrome.Bounds.Position;

        _page.MouseDown(start + new Point(50, 10), MouseButton.Left);
        _page.MouseMove(start + new Point(150, 60));
        _page.MouseUp(start + new Point(150, 60), MouseButton.Left);
        Settle();

        Assert.Equal(start + new Point(100, 50), WindowOf(frame).Chrome.Bounds.Position);
        Assert.Equal(((int)start.X + 100, (int)start.Y + 50), frame.Location);
    }

    [AvaloniaFact]
    public void TheCloseButtonAsksTheFrame()
    {
        _page.Show();
        var frame = Frame("Private chat", 300, 200);
        frame.Show();
        Settle();

        _page.MouseDown(WindowOf(frame).CloseButton.TranslatePoint(new Point(4, 4), _page)!.Value, MouseButton.Left);
        _page.MouseUp(WindowOf(frame).CloseButton.TranslatePoint(new Point(4, 4), _page)!.Value, MouseButton.Left);
        Settle();

        Assert.Equal(1, frame.CloseRequests);
        Assert.Empty(_windows.Windows);
    }

    [AvaloniaFact]
    public void ThePageScrollsToWindowsBeyondIt()
    {
        _page.Show();
        var frame = Frame("Room", 1400, 1000);
        frame.SetLocation(0, 0);
        frame.Show();
        Settle();

        Assert.Equal(new Size(1402, 1024), _windows.View.Extent);
    }

    /// <summary>The page is smaller than the room, as in a small browser window: a click must hit what it was aimed at.</summary>
    [AvaloniaFact]
    public void AClickDoesNotScrollThePage()
    {
        var target = new ClickTarget(1400, 1000);
        var room = new TestFrame("Room");
        room.Container!.Add(target, 1, 1, 0, 0);
        room.SetLocation(0, 0);
        room.Show();
        _page.Show();
        Settle();

        ClickAt(100, 200);
        Assert.Equal(default, _windows.View.Offset);

        // Nor does a click on a window behind another one, wherever the page is scrolled to.
        var other = Frame("Other", 300, 200);
        other.Show();
        Settle();
        _windows.View.Offset = new Vector(0, 7);
        Settle();
        ClickAt(100, 200);

        Assert.Equal(new Vector(0, 7), _windows.View.Offset);
        Assert.Same(room, _windows.Windows[0].Frame);

        // Pressed and let go at the same place, under a 1-pixel border and a 22-pixel title bar.
        Assert.Equal([(99, 177), (99, 177), (99, 184), (99, 184)], target.Hits);
    }

    [AvaloniaFact]
    public void ThePageScrollsToAWindowTheGameBringsUp()
    {
        var room = Frame("Room", 1400, 1000);
        room.SetLocation(0, 0);
        room.Show();
        _page.Show();
        Settle();
        var far = Frame("Far", 300, 200);
        far.SetLocation(1500, 1100);
        far.Show();
        Settle();

        AssertInView(WindowOf(far));

        // Brought up again after the page was scrolled away from it and another window used.
        _windows.View.Offset = default;
        Settle();
        ClickAt(100, 200);
        far.ToFront();
        Settle();

        AssertInView(WindowOf(far));
    }

    /// <summary>A window bigger than the page: its title bar shows, to drag or close it by.</summary>
    [AvaloniaFact]
    public void ABigWindowOpensWithItsTitleBarInView()
    {
        _page.Show();
        Settle();
        Frame("First", 300, 200).Show();
        var big = Frame("Big", 1400, 1000);
        big.Show();
        Settle();

        Assert.Equal(WindowOf(big).Chrome.Bounds.Position, new Point(_windows.View.Offset.X, _windows.View.Offset.Y));
    }

    private void ClickAt(double x, double y)
    {
        _page.MouseDown(new Point(x, y), MouseButton.Left);
        Settle();
        _page.MouseUp(new Point(x, y), MouseButton.Left);
        Settle();
    }

    private void AssertInView(PageWindow window)
    {
        var view = new Rect(new Point(_windows.View.Offset.X, _windows.View.Offset.Y), _windows.View.Viewport);

        Assert.True(view.Contains(window.Chrome.Bounds), $"{window.Chrome.Bounds} is not in {view}");
    }

    [AvaloniaFact]
    public void FramesPlaceThemselvesWhereTheyAsk()
    {
        _page.Show();
        var frame = Frame("Table", 300, 200);
        frame.SetLocation(40, 30);
        frame.Show();
        frame.Title = "Table 3";
        Settle();

        Assert.Equal(new Point(40, 30), WindowOf(frame).Chrome.Bounds.Position);
        Assert.Equal("Table 3", WindowOf(frame).Title);
    }

    /// <summary>Notes where the mouse is pressed and let go on it.</summary>
    private sealed class ClickTarget(int width, int height) : YahooComponent(width, height)
    {
        public List<(int X, int Y)> Hits { get; } = [];

        public override bool OnMouseDown(MouseEvent e)
        {
            Hits.Add((e.X, e.Y));

            return true;
        }

        public override bool OnMouseUp(MouseEvent e)
        {
            Hits.Add((e.X, e.Y));

            return true;
        }
    }

    /// <summary>A frame that counts its close requests and then closes (close request → dispose).</summary>
    private sealed class TestFrame(string title) : YahooFrame(title, true, new Processor())
    {
        public int CloseRequests { get; private set; }

        public override bool HandleEvent(UiEvent uiEvent)
        {
            if (uiEvent is WindowCloseEvent)
            {
                CloseRequests++;
                Close();

                return true;
            }

            return base.HandleEvent(uiEvent);
        }
    }

    [AvaloniaFact]
    public void TitleBarsShowTheIconWhenThereIsOne()
    {
        var plain = Frame("Plain", 200, 100);
        plain.Show();
        var icon = new Avalonia.Media.Imaging.WriteableBitmap(new PixelSize(32, 32), new Vector(96, 96));
        _windows.TitleIcon = icon;
        var withIcon = Frame("Icon", 200, 100);
        withIcon.Show();
        _page.Show();
        Settle();

        Assert.DoesNotContain(WindowOf(plain).TitleBar.Children, child => child is Image);
        var image = Assert.IsType<Image>(Assert.Single(WindowOf(withIcon).TitleBar.Children, child => child is Image));
        Assert.Same(icon, image.Source);
        Assert.Equal((16, 16), ((int)image.Bounds.Width, (int)image.Bounds.Height));
        plain.Dispose();
        withIcon.Dispose();
    }
}
