using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Xunit;
using YPool.Client.Drawing;
using YPool.Client.Hosting;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Tests;

/// <summary>
/// The browser's windows on a phone (<see cref="PageWindowSystem.FillScreen"/>): the room and the tables cover the
/// screen, a table shows its game zoomed to fill it, and dialogs are centred over them (real Avalonia layout and
/// input, headless).
/// </summary>
[Collection("windows")] // YahooFrame.WindowSystem is global
public sealed class FillScreenPageTests : IDisposable
{
    private readonly PageWindowSystem _windows = new(fillScreen: true);
    private readonly Window _page;

    public FillScreenPageTests()
    {
        YahooFrame.WindowSystem = _windows;
        _windows.Role = frame => frame switch
        {
            RoomFrame => PageWindowRole.ResizableScreen,
            TableFrame => PageWindowRole.FixedScreen,
            _ => PageWindowRole.Dialog,
        };

        // A phone on its side.
        _page = new Window { Width = 844, Height = 390, Content = _windows.View };
    }

    public void Dispose()
    {
        _page.Close();
        YahooFrame.WindowSystem = null;
    }

    private void Settle()
    {
        for (var pass = 0; pass < 3; pass++)
        {
            Dispatcher.UIThread.RunJobs();
            _page.UpdateLayout();
        }
    }

    private PageWindow WindowOf(YahooFrame frame) => Assert.Single(Array.FindAll(_windows.Windows, window => window.Frame == frame));

    [AvaloniaFact]
    public void TheRoomCoversTheScreenLaidOutForIt()
    {
        var room = new RoomFrame();
        room.SetSize(1024, 768);
        room.Show();
        _page.Show();
        Settle();

        var window = WindowOf(room);
        Assert.Equal(PageWindowRole.ResizableScreen, window.Role);
        Assert.Equal(new Rect(0, 0, 844, 390), window.Chrome.Bounds);

        // 356 pixels under the title bar: the room is laid out 480 high (no more cramped than that), zoomed to fit.
        Assert.Equal(480, room.Size.Height);
        Assert.Equal((int)Math.Floor(844 / (356 / 480.0)), room.Size.Width);
        Assert.Equal(356 / 480.0, window.CanvasControl.Zoom, 3);
        Assert.True(window.TitleBar.IsVisible);
        Assert.Equal(_windows.View.Viewport, _windows.View.Extent);
    }

    [AvaloniaFact]
    public void ATableShowsItsGameFillingTheScreenAndTheWholeWindowWhenAsked()
    {
        _page.Show();
        Settle();
        var table = new TableFrame();
        table.Show();
        table.Pack();
        Settle();

        var window = WindowOf(table);
        Assert.True(window.IsShowingFocus);
        Assert.False(window.TitleBar.IsVisible);

        // The game (400 × 200) fills the screen's height: zoomed 1.95, centred across it.
        Assert.Equal(1.95, window.CanvasControl.Zoom, 3);
        Assert.Equal(new Size(780, 390), window.CanvasControl.Bounds.Size);
        Assert.Equal(32, window.CanvasControl.TranslatePoint(default, _page)!.Value.X, 0);

        // A press on the screen lands where it shows, in the window's own pixels.
        var press = window.CanvasControl.TranslatePoint(new Point(39 + 0.5, 19.5 + 0.5), _page)!.Value;
        _page.MouseDown(press, MouseButton.Left);
        _page.MouseUp(press, MouseButton.Left);
        Assert.Equal((120, 60), table.Content.Pressed);

        window.ShowFocus(false);
        Settle();
        Assert.False(window.IsShowingFocus);
        Assert.True(window.TitleBar.IsVisible);
        Assert.Equal(356 / 480.0, window.CanvasControl.Zoom, 3);
        Assert.Equal(new Rect(0, 0, 844, 390), window.Chrome.Bounds);
    }

    [AvaloniaFact]
    public void DialogsAreCentredOverTheScreensAndZoomedToFit()
    {
        var room = new RoomFrame();
        room.SetSize(1024, 768);
        room.Show();
        var login = new TestFrame("Login", 300, 200);
        login.Show();
        _page.Show();
        Settle();

        var window = WindowOf(login);
        Assert.Equal(PageWindowRole.Dialog, window.Role);

        // As big as fits the screen's height (with a margin), and in the middle of it.
        Assert.Equal((390 - 16 - 34 - 2) / 200.0, window.CanvasControl.Zoom, 3);
        var bounds = window.Chrome.Bounds;
        Assert.Equal((844 - bounds.Width) / 2, bounds.X, 0);
        Assert.Equal((390 - bounds.Height) / 2, bounds.Y, 0);

        // A table opening after it doesn't cover it.
        var table = new TableFrame();
        table.Show();
        table.Pack();
        Settle();
        Assert.Same(login, _windows.Windows[0].Frame);
        Assert.Equal([table, room], Array.ConvertAll(_windows.Screens, screen => (YahooFrame)screen.Frame));

        // Frames can't put themselves anywhere else.
        login.SetLocation(0, 0);
        Settle();
        Assert.Equal(bounds, window.Chrome.Bounds);
    }

    [AvaloniaFact]
    public void TurningThePhoneFitsEverythingAgain()
    {
        _page.Show();
        var table = new TableFrame();
        table.Show();
        table.Pack();
        Settle();

        _page.Width = 390;
        _page.Height = 844;
        Settle();

        // Upright, the game fills the screen's width.
        var window = WindowOf(table);
        Assert.Equal(new Rect(0, 0, 390, 844), window.Chrome.Bounds);
        Assert.Equal(390 / 400.0, window.CanvasControl.Zoom, 3);
    }

    [AvaloniaFact]
    public void ATextBoxWithTheFocusAsksForThePhonesKeyboard()
    {
        var processor = new Processor();
        var frame = new YahooFrame("Login", false, processor);
        var text = new YahooTextBox(processor.Timers, 20);
        frame.Container!.Add(text, 1, 1, 0, 0);
        frame.Container.Add(new YahooComponent(200, 40), 1, 1, 0, 1);
        frame.Show();
        _page.Show();
        Settle();
        var canvas = WindowOf(frame).CanvasControl;

        Point At(YahooComponent component) => canvas.TranslatePoint(
            new Point((component.GetWorldLeft(frame.Container) + 4) * canvas.Zoom, (component.GetWorldTop(frame.Container) + 4) * canvas.Zoom), _page)!.Value;

        _page.MouseDown(At(text), MouseButton.Left);
        _page.MouseUp(At(text), MouseButton.Left);
        Assert.True(InputMethod.GetIsInputMethodEnabled(canvas));

        var below = frame.Container.Children[1];
        _page.MouseDown(At(below), MouseButton.Left);
        _page.MouseUp(At(below), MouseButton.Left);
        Assert.False(InputMethod.GetIsInputMethodEnabled(canvas));
    }

    [AvaloniaFact]
    public void ThePagesKeyboardTypesWholeWordsIntoTheTappedTextBox()
    {
        var keyboard = new FakeKeyboard();
        CanvasControl.SoftKeyboard = keyboard;

        try
        {
            var processor = new Processor();
            var frame = new YahooFrame("Login", false, processor);
            var text = new YahooTextBox(processor.Timers, 20);
            text.SetText("ali");
            frame.Container!.Add(text, 1, 1, 0, 0);
            frame.Container.Add(new YahooComponent(200, 40), 1, 1, 0, 1);
            frame.Show();
            _page.Show();
            Settle();
            var canvas = WindowOf(frame).CanvasControl;

            Point At(YahooComponent component) => canvas.TranslatePoint(
                new Point((component.GetWorldLeft(frame.Container) + 4) * canvas.Zoom, (component.GetWorldTop(frame.Container) + 4) * canvas.Zoom), _page)!.Value;

            _page.MouseDown(At(text), MouseButton.Left);
            _page.MouseUp(At(text), MouseButton.Left);

            // Up for the box, with its text, and where the box is on the page (to keep it above the keyboard).
            Assert.Equal("ali", keyboard.Text);
            Assert.False(keyboard.Password);
            Assert.True(keyboard.Bottom > keyboard.Top);
            Assert.False(InputMethod.GetIsInputMethodEnabled(canvas));

            // The keyboard composes and corrects in its own input: its whole text lands in the box.
            keyboard.Changed!("alice ");
            keyboard.Changed("alice");
            Assert.Equal("alice", text.GetText());

            // Enter reaches the box as the key; the keyboard stays, with the box's text.
            keyboard.Enter!();
            Assert.Equal(1, keyboard.Shows);
            Assert.Equal("alice", keyboard.Text);

            // A press anywhere else puts it away; the box again brings it back.
            var below = frame.Container.Children[1];
            _page.MouseDown(At(below), MouseButton.Left);
            _page.MouseUp(At(below), MouseButton.Left);
            Assert.True(keyboard.Hidden);
            _page.MouseDown(At(text), MouseButton.Left);
            _page.MouseUp(At(text), MouseButton.Left);
            Assert.Equal(2, keyboard.Shows);

            // Closed by its own key: the next press on the box brings it up again.
            keyboard.Closed!();
            _page.MouseDown(At(text), MouseButton.Left);
            _page.MouseUp(At(text), MouseButton.Left);
            Assert.Equal(3, keyboard.Shows);
        }
        finally
        {
            CanvasControl.SoftKeyboard = null;
        }
    }

    private sealed class FakeKeyboard : ISoftKeyboard
    {
        public string? Text { get; private set; }

        public bool Password { get; private set; }

        public double Top { get; private set; }

        public double Bottom { get; private set; }

        public int Shows { get; private set; }

        public bool Hidden { get; private set; }

        public Action<string>? Changed { get; private set; }

        public Action? Enter { get; private set; }

        public Action? Closed { get; private set; }

        public void Show(string text, bool password, double top, double bottom, Action<string> changed, Action enter, Action closed)
        {
            (Text, Password, Top, Bottom, Changed, Enter, Closed) = (text, password, top, bottom, changed, enter, closed);
            Shows++;
            Hidden = false;
        }

        public void SetText(string text) => Text = text;

        public void Hide() => Hidden = true;
    }

    private sealed class RoomFrame() : YahooFrame("Room", false, new Processor());

    /// <summary>A 640 × 480 table whose game is the 400 × 200 at (100, 50).</summary>
    private sealed class TableFrame : YahooFrame
    {
        public TableFrame()
            : base("Table", false, new Processor())
        {
            Container!.Add(Content, 1, 1, 0, 0);
        }

        public PressRecorder Content { get; } = new();

        public override PixelRectangle? FocusArea => new PixelRectangle(100, 50, 400, 200);
    }

    private sealed class TestFrame : YahooFrame
    {
        public TestFrame(string title, int width, int height)
            : base(title, false, new Processor())
        {
            Container!.Add(new YahooComponent(width, height), 1, 1, 0, 0);
        }
    }

    /// <summary>Where it was last pressed.</summary>
    private sealed class PressRecorder() : YahooComponent(640, 480)
    {
        public (int X, int Y) Pressed { get; private set; }

        public override bool OnMouseDown(MouseEvent uiEvent)
        {
            Pressed = (uiEvent.X, uiEvent.Y);

            return true;
        }
    }
}
