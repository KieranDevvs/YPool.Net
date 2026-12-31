using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Hosting;

/// <summary>
/// Shows a toolkit container (a <see cref="CanvasSurface"/>) in Avalonia and feeds it events in the original applet's
/// event model. The toolkit paints on the UI thread at device resolution (logical size × zoom × the screen's
/// scaling), recorded rather than drawn; the render thread plays the recordings into buffers on the graphics card and
/// draws them (<see cref="CanvasPlayback"/>).
/// </summary>
public sealed class CanvasControl : Control
{
    private readonly CanvasSurface _surface;

    /// <summary>The fingers, and the buttons of the mouse, that are down.</summary>
    private readonly List<HeldHand> _held = [];

    private int _lastX;
    private int _lastY;

    private readonly KeyboardClient _keyboardClient;
    private readonly CanvasPlayback _playback;

    /// <summary>The text box the platform's keyboard is typing into (<see cref="SoftKeyboard"/>), while it's up.</summary>
    private YahooTextBox? _keyboardBox;

    public CanvasControl(CanvasSurface surface)
    {
        _surface = surface;
        Focusable = true;
        ClipToBounds = true;
        surface.RepaintRequested += OnRepaintRequested;
        surface.FocusRequested += () => Focus();
        surface.LayoutInvalidated += InvalidateMeasure;
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.None);
        _keyboardClient = new KeyboardClient(this);

        // Not a text input until a text box is tapped (Avalonia takes every control for one).
        InputMethod.SetIsInputMethodEnabled(this, false);

        // Touch screens show their keyboard only for a text input: the canvas is one while a toolkit text box has the focus.
        AddHandler(TextInputMethodClientRequestedEvent, (_, args) =>
        {
            if (IsTextFocused)
            {
                args.Client = _keyboardClient;
            }
        });

        // The buffers were lost on the render thread: a frame painting everything, from the UI thread.
        _playback = new CanvasPlayback(surface, () =>
            Avalonia.Threading.Dispatcher.UIThread.Post(InvalidateVisual, Avalonia.Threading.DispatcherPriority.Render));
        AttachedToVisualTree += (_, _) => FrameClock.FlushRepaints += FlushRepaints;
        DetachedFromVisualTree += (_, _) =>
        {
            FrameClock.FlushRepaints -= FlushRepaints;
            _playback.Release();
        };
    }

    /// <summary>At the end of a display frame's ticks: pending repaints go out, so this frame draws them.</summary>
    private void FlushRepaints()
    {
        FlushTouchDrags();
        _surface.Container.FlushPendingRepaint();

        // While something moves, draw every display frame (an idle frame makes the next one late).
        if (FrameClock.ShouldKeepRendering(_surface, ClientTime.NowMillisecondsExact))
        {
            InvalidateVisual();
        }
    }

    public CanvasSurface Surface => _surface;

    private bool _inRender;
    private bool _repaintAfterRender;

    /// <summary>Repaint requests made while painting (components invalidating themselves) wait for the render to end.</summary>
    private void OnRepaintRequested()
    {
        if (_inRender)
        {
            _repaintAfterRender = true;
            return;
        }

        InvalidateVisual();
    }

    /// <summary>
    /// The most device pixels the canvas is painted at per logical pixel when there's no graphics card to paint with
    /// (set by the platform). A phone's screen has three or more per device-independent pixel: painting the window at
    /// that resolution in memory costs more than twice what two does, and the difference can't be seen at that
    /// density. Above it, the painting is stretched to fit.
    /// </summary>
    public static double MaxRenderScale { get; set; } = double.PositiveInfinity;

    /// <summary>
    /// A touch screen's keyboard typing through a text input of the platform's own (the browser's): set by the
    /// platform. Without one, the keyboard types through Avalonia's text input, which only takes whole characters.
    /// </summary>
    public static ISoftKeyboard? SoftKeyboard { get; set; }

    /// <summary>Logical pixels to device-independent pixels (the user's zoom).</summary>
    public double Zoom
    {
        get;
        set
        {
            field = value;
            InvalidateMeasure();
            InvalidateVisual();
        }
    } = 1;

    /// <summary>
    /// The part of the canvas shown, in logical pixels (null: all of it). The rest is still laid out and painted, just
    /// not shown, and the pointer is mapped through it.
    /// </summary>
    public PixelRectangle? Viewport
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }

            field = value;
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    /// <summary>The canvas's logical size: the viewport's, or the whole surface's.</summary>
    public (int Width, int Height) ShownSize => Viewport is { } viewport ? (viewport.Width, viewport.Height) : (_surface.Width, _surface.Height);

    /// <summary>Antialiased text instead of the applet's exact pixels.</summary>
    public bool SmoothText
    {
        get;
        set
        {
            field = value;
            InvalidateVisual();
        }
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(ShownSize.Width * Zoom, ShownSize.Height * Zoom);

    public override void Render(DrawingContext context)
    {
        var scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        var exact = Zoom * scaling;
        var scale = (float)(_playback.OnGraphicsCard ? exact : Math.Min(exact, MaxRenderScale));
        RecordedPaint? frame;
        _inRender = true;
        var paintStart = ClientTime.NowMillisecondsExact;

        try
        {
            // Only builds new settings when they change (this runs every frame).
            if (_surface.Settings is var settings && (settings.Scale != scale || settings.TextAntialias != SmoothText))
            {
                _surface.SetSettings(settings with { Scale = scale, TextAntialias = SmoothText });
            }

            frame = _surface.Record();
        }
        finally
        {
            _inRender = false;
        }

        if (_repaintAfterRender)
        {
            _repaintAfterRender = false;
            Avalonia.Threading.Dispatcher.UIThread.Post(InvalidateVisual, Avalonia.Threading.DispatcherPriority.Background);
        }

        if (frame is null)
        {
            return;
        }

        _playback.Enqueue(frame);

        if (ReferenceEquals(_surface, MotionProbe.Surface))
        {
            Diagnostics.CountRender(ClientTime.NowMillisecondsExact - paintStart);
        }

        MotionProbe.OnRendered(_surface, ClientTime.NowMillisecondsExact);
        var (left, top) = Viewport is { } viewport ? (viewport.X, viewport.Y) : (0, 0);
        var bounds = new Rect(-left * Zoom, -top * Zoom, _surface.Width * Zoom, _surface.Height * Zoom);
        // Painted at less than the screen's resolution: stretched smoothly rather than in uneven blocks.
        context.Custom(new DrawPlayback(bounds, _playback, smooth: scale < exact - 0.01));
    }

    /// <summary>On the render thread: plays the frames recorded since, and draws the canvas's buffer.</summary>
    private sealed class DrawPlayback(Rect bounds, CanvasPlayback playback, bool smooth) : ICustomDrawOperation
    {
        public Rect Bounds => bounds;

        public bool HitTest(Point p) => bounds.Contains(p);

        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);

        public void Render(ImmediateDrawingContext context)
        {
            if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature)
            {
                return;
            }

            using var lease = feature.Lease();
            var destination = new SKRect((float)bounds.Left, (float)bounds.Top, (float)bounds.Right, (float)bounds.Bottom);
            playback.Draw(lease.SkCanvas, lease.GrContext, destination, new SKSamplingOptions(smooth ? SKFilterMode.Linear : SKFilterMode.Nearest));
        }

        public void Dispose()
        {
        }
    }

    // ---- input ----

    private (int X, int Y) Logical(PointerEventArgs args)
    {
        var position = args.GetPosition(this);
        var (left, top) = Viewport is { } viewport ? (viewport.X, viewport.Y) : (0, 0);

        return ((int)Math.Floor(position.X / Zoom) + left, (int)Math.Floor(position.Y / Zoom) + top);
    }

    private static ModifierKeys Modifiers(KeyModifiers keyModifiers)
    {
        var modifiers = ModifierKeys.None;

        if (keyModifiers.HasFlag(KeyModifiers.Shift))
        {
            modifiers |= ModifierKeys.Shift;
        }

        if (keyModifiers.HasFlag(KeyModifiers.Control))
        {
            modifiers |= ModifierKeys.Control;
        }

        if (keyModifiers.HasFlag(KeyModifiers.Meta))
        {
            modifiers |= ModifierKeys.Meta;
        }

        if (keyModifiers.HasFlag(KeyModifiers.Alt))
        {
            modifiers |= ModifierKeys.Alt;
        }

        return modifiers;
    }

    private void Dispatch(UiEvent uiEvent)
    {
        try
        {
            _surface.Container.DispatchEvent(uiEvent);
        }
        catch (Exception exception)
        {
            _surface.Container.Processor.HandleError(exception);
        }
    }

    private void DispatchMouse(MouseEventKind kind, int x, int y, ModifierKeys modifiers, bool touch = false) =>
        Dispatch(new MouseEvent(_surface.Container, ClientTime.NowMilliseconds, kind, x, y, modifiers) { IsTouch = touch });

    private void DispatchHand(MouseEventKind kind, HeldHand hand, ModifierKeys modifiers, int clickCount = 0) =>
        Dispatch(new MouseEvent(_surface.Container, ClientTime.NowMilliseconds, kind, hand.X, hand.Y, modifiers | hand.Modifier)
        {
            Hand = hand.Number,
            ClickCount = clickCount,
            IsTouch = hand.IsTouch,
        });

    private void DispatchKey(KeyEventKind kind, KeyCode key, ModifierKeys modifiers) =>
        Dispatch(new KeyEvent(_surface.Container, ClientTime.NowMilliseconds, kind, key, modifiers));

    /// <summary>Presses (or releases) a key as if typed: for on-screen buttons standing in for keys.</summary>
    public void SendKey(KeyEventKind kind, KeyCode key) => DispatchKey(kind, key, ModifierKeys.None);

    private static bool IsTouchPointer(PointerEventArgs args) => args.Pointer.Type is PointerType.Touch or PointerType.Pen;

    /// <summary>A toolkit text box has the focus.</summary>
    private bool IsTextFocused => IsFocused && _surface.Container.FocusedComponent is YahooTextBox;

    /// <summary>
    /// Whether the platform's text input (a touch screen's keyboard) is wanted: once a press lands on a text box with
    /// the focus, until a press lands anywhere else or the focus leaves it. A text box given the focus without a press
    /// (the room's chat box, as the room opens) doesn't bring the keyboard up over the screen.
    /// </summary>
    private void CheckTextFocus(bool pressed = false)
    {
        var wanted = pressed
            ? IsTextFocused && _surface.Container.PressedComponent == _surface.Container.FocusedComponent
            : IsTextFocused && (SoftKeyboard is null ? InputMethod.GetIsInputMethodEnabled(this) : _keyboardBox is not null);

        if (SoftKeyboard is { } keyboard)
        {
            UpdateSoftKeyboard(keyboard, wanted);

            return;
        }

        // The platform asks for the text input again when this changes.
        if (wanted != InputMethod.GetIsInputMethodEnabled(this))
        {
            InputMethod.SetIsInputMethodEnabled(this, wanted);
        }
    }

    /// <summary>The platform's keyboard comes up for the focused text box, or goes away.</summary>
    private void UpdateSoftKeyboard(ISoftKeyboard keyboard, bool wanted)
    {
        var box = wanted ? _surface.Container.FocusedComponent as YahooTextBox : null;

        if (box == _keyboardBox)
        {
            return;
        }

        _keyboardBox = box;

        if (box is null)
        {
            keyboard.Hide();

            return;
        }

        var container = _surface.Container;
        var top = Viewport?.Y ?? 0;
        var page = TopLevel.GetTopLevel(this);
        var boxTop = new Point(0, (box.GetWorldTop(container) - top) * Zoom);
        var boxBottom = new Point(0, (box.GetWorldTop(container) + box.Height - top) * Zoom);
        var pageTop = page is null ? boxTop : this.TranslatePoint(boxTop, page) ?? boxTop;
        var pageBottom = page is null ? boxBottom : this.TranslatePoint(boxBottom, page) ?? boxBottom;

        keyboard.Show(box.GetText(), box.EchoChar != '\0', pageTop.Y, pageBottom.Y,
            text =>
            {
                if (_keyboardBox == box)
                {
                    Run(() => box.SetTypedText(text));
                }
            },
            () =>
            {
                if (_keyboardBox != box)
                {
                    return;
                }

                DispatchKey(KeyEventKind.Press, KeyCode.Enter, ModifierKeys.None);
                DispatchKey(KeyEventKind.Release, KeyCode.Enter, ModifierKeys.None);

                // Enter often empties the box (the chat sends its line) or moves on (the login): the keyboard follows.
                if (_keyboardBox == box && box == _surface.Container.FocusedComponent)
                {
                    keyboard.SetText(box.GetText());
                }
                else
                {
                    _keyboardBox = null;
                    keyboard.Hide();
                }
            },
            () =>
            {
                if (_keyboardBox == box)
                {
                    _keyboardBox = null;
                }
            });
    }

    /// <summary>Runs toolkit work from outside its events (the platform's keyboard), as an event's would be.</summary>
    private void Run(Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception)
        {
            _surface.Container.Processor.HandleError(exception);
        }
    }

    /// <summary>A finger, or a button of the mouse, that is down.</summary>
    private sealed class HeldHand(IPointer pointer, MouseButton button, bool isTouch)
    {
        /// <summary>The numbers below this are the mouse's buttons.</summary>
        private const int FirstFinger = 16;

        public IPointer Pointer { get; } = pointer;

        public MouseButton Button { get; } = button;

        public bool IsTouch { get; } = isTouch;

        /// <summary>What tells it from the others (<see cref="MouseEvent.Hand"/>).</summary>
        public int Number { get; } = isTouch ? FirstFinger + pointer.Id : button == MouseButton.Left ? 0 : (int)button;

        /// <summary>The original's event model reported the right button as META and the middle one as ALT.</summary>
        public ModifierKeys Modifier { get; } = isTouch ? ModifierKeys.None : button switch
        {
            MouseButton.Right => ModifierKeys.Meta,
            MouseButton.Middle => ModifierKeys.Alt,
            _ => ModifierKeys.None,
        };

        public int X { get; set; }

        public int Y { get; set; }

        /// <summary>
        /// The keys held during a finger's latest move, while that isn't dispatched yet. A touch screen reports moves faster than the
        /// display draws (120 a second on some), and each turns the cue and predicts the shot again: only the last of a frame's moves
        /// is dispatched, as the frame starts, so the cue keeps up with the finger instead of falling behind it.
        /// </summary>
        public ModifierKeys? Pending { get; set; }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        Press(e, e.GetCurrentPoint(this).Properties.PointerUpdateKind.GetMouseButton(), e.ClickCount);
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        // Not the event's InitialPressMouseButton: with two buttons down, that is the one that went down first.
        Release(e, e.GetCurrentPoint(this).Properties.PointerUpdateKind.GetMouseButton());
        e.Handled = true;
    }

    private void Press(PointerEventArgs pointer, MouseButton button, int clickCount)
    {
        FlushTouchDrags();
        TakeAway(hand => hand.Pointer == pointer.Pointer && hand.Button == button);
        var hand = new HeldHand(pointer.Pointer, button, IsTouchPointer(pointer));
        (hand.X, hand.Y) = Logical(pointer);
        _held.Add(hand);
        pointer.Pointer.Capture(this);
        DispatchHand(MouseEventKind.Down, hand, Modifiers(pointer.KeyModifiers), clickCount);
        CheckTextFocus(pressed: true);
    }

    private void Release(PointerEventArgs pointer, MouseButton button)
    {
        FlushTouchDrags();
        var hand = _held.Find(each => each.Pointer == pointer.Pointer && (each.IsTouch || each.Button == button));

        if (hand is not null)
        {
            _held.Remove(hand);
            (hand.X, hand.Y) = Logical(pointer);
        }

        if (!_held.Exists(each => each.Pointer == pointer.Pointer))
        {
            pointer.Pointer.Capture(null);
        }

        if (hand is not null)
        {
            DispatchHand(MouseEventKind.Up, hand, Modifiers(pointer.KeyModifiers));
        }
    }

    /// <summary>The system wanted the finger for something else, or took the mouse from the window: what they held is let go of.</summary>
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        TakeAway(hand => hand.Pointer == e.Pointer);
    }

    private void TakeAway(Predicate<HeldHand> which)
    {
        foreach (var hand in _held.FindAll(which))
        {
            _held.Remove(hand);
            DispatchHand(MouseEventKind.TakenAway, hand, ModifierKeys.None);
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Move(e);

        // While one of the mouse's buttons is down, the others are told of as moves.
        var kind = e.GetCurrentPoint(this).Properties.PointerUpdateKind;

        if (IsTouchPointer(e))
        {
            return;
        }

        switch (kind)
        {
            case PointerUpdateKind.LeftButtonPressed or PointerUpdateKind.RightButtonPressed or PointerUpdateKind.MiddleButtonPressed
                or PointerUpdateKind.XButton1Pressed or PointerUpdateKind.XButton2Pressed:
                Press(e, kind.GetMouseButton(), 1);
                break;
            case PointerUpdateKind.LeftButtonReleased or PointerUpdateKind.RightButtonReleased or PointerUpdateKind.MiddleButtonReleased
                or PointerUpdateKind.XButton1Released or PointerUpdateKind.XButton2Released:
                Release(e, kind.GetMouseButton());
                break;
        }
    }

    private void Move(PointerEventArgs pointer)
    {
        var (x, y) = Logical(pointer);
        var modifiers = Modifiers(pointer.KeyModifiers);
        var isHeld = false;

        foreach (var hand in _held.FindAll(each => each.Pointer == pointer.Pointer))
        {
            isHeld = true;

            if (x == hand.X && y == hand.Y)
            {
                continue;
            }

            (hand.X, hand.Y) = (x, y);

            if (hand.IsTouch)
            {
                hand.Pending = modifiers;
                InvalidateVisual();
            }
            else
            {
                DispatchHand(MouseEventKind.Drag, hand, modifiers);
            }
        }

        if (!isHeld && (x != _lastX || y != _lastY))
        {
            DispatchMouse(MouseEventKind.Move, x, y, modifiers, touch: IsTouchPointer(pointer));
        }

        (_lastX, _lastY) = (x, y);
    }

    /// <summary>Dispatches each finger's latest drag, if it hasn't been.</summary>
    private void FlushTouchDrags()
    {
        foreach (var hand in _held.FindAll(each => each.Pending is not null))
        {
            var modifiers = hand.Pending ?? ModifierKeys.None;
            hand.Pending = null;
            DispatchHand(MouseEventKind.Drag, hand, modifiers);
        }
    }

    protected override void OnPointerEntered(PointerEventArgs e)
    {
        base.OnPointerEntered(e);
        var (x, y) = Logical(e);
        DispatchMouse(MouseEventKind.Enter, x, y, Modifiers(e.KeyModifiers));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        var (x, y) = Logical(e);
        DispatchMouse(MouseEventKind.Exit, x, y, Modifiers(e.KeyModifiers));
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        Dispatch(new FocusEvent(_surface.Container, gained: true));
        CheckTextFocus();
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        Dispatch(new FocusEvent(_surface.Container, gained: false));
        CheckTextFocus();
    }

    /// <summary>The original's key codes for keys that aren't characters (KEY_ACTION).</summary>
    private static KeyCode ActionKey(Key key) => key switch
    {
        Key.Home => KeyCode.Home,
        Key.End => KeyCode.End,
        Key.PageUp => KeyCode.PageUp,
        Key.PageDown => KeyCode.PageDown,
        Key.Up => KeyCode.Up,
        Key.Down => KeyCode.Down,
        Key.Left => KeyCode.Left,
        Key.Right => KeyCode.Right,
        Key.Insert => KeyCode.Insert,
        >= Key.F1 and <= Key.F12 => KeyCode.F1 + (key - Key.F1),
        _ => KeyCode.None,
    };

    /// <summary>Keys the original reported as KEY_PRESS characters that don't come through text input.</summary>
    private static KeyCode ControlChar(Key key, KeyModifiers keyModifiers) => key switch
    {
        Key.Enter => KeyCode.Enter,
        Key.Back => KeyCode.BackSpace,
        Key.Tab => KeyCode.Tab,
        Key.Escape => KeyCode.Escape,
        Key.Delete => KeyCode.Delete,
        >= Key.A and <= Key.Z when keyModifiers.HasFlag(KeyModifiers.Control) => KeyCode.ControlA + (key - Key.A),
        _ => KeyCode.None,
    };

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        // Ctrl+M (Cmd+M on macOS): smooth motion on or off (a client setting, not a key of the original).
        if (e.Key == Key.M && (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0
            && (e.KeyModifiers & (KeyModifiers.Alt | KeyModifiers.Shift)) == 0)
        {
            ClientSettings.SetSmoothMotion(!ClientSettings.SmoothMotion);
            e.Handled = true;

            return;
        }

        var modifiers = Modifiers(e.KeyModifiers);
        var action = ActionKey(e.Key);

        if (action != KeyCode.None)
        {
            DispatchKey(KeyEventKind.ActionPress, action, modifiers);
            e.Handled = true;

            return;
        }

        var controlCharacter = ControlChar(e.Key, e.KeyModifiers);

        if (controlCharacter != KeyCode.None)
        {
            DispatchKey(KeyEventKind.Press, controlCharacter, modifiers);
            e.Handled = true;
        }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        var modifiers = Modifiers(e.KeyModifiers);
        var action = ActionKey(e.Key);

        if (action != KeyCode.None)
        {
            DispatchKey(KeyEventKind.ActionRelease, action, modifiers);
        }
        else if (ControlChar(e.Key, e.KeyModifiers) is var controlCharacter and not KeyCode.None)
        {
            DispatchKey(KeyEventKind.Release, controlCharacter, modifiers);
        }
        else if (e.Key == Key.Space)
        {
            // It goes down as text, but the space bar also shoots, once for each time it goes down.
            DispatchKey(KeyEventKind.Release, KeyCode.Space, modifiers);
        }
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        base.OnTextInput(e);

        if (string.IsNullOrEmpty(e.Text))
        {
            return;
        }

        foreach (var character in e.Text)
        {
            if ((KeyCode)character is >= KeyCode.Space and not KeyCode.Delete)
            {
                DispatchKey(KeyEventKind.Press, (KeyCode)character, ModifierKeys.None);
            }
        }

        e.Handled = true;
    }

    /// <summary>
    /// What the platform's text input sees while a toolkit text box has the focus: enough for a touch screen to show its
    /// keyboard, whose keys come back as text input and key presses. The text box keeps its own text.
    /// </summary>
    private sealed class KeyboardClient(CanvasControl canvas) : TextInputMethodClient
    {
        public override Visual TextViewVisual => canvas;

        public override bool SupportsPreedit => false;

        public override bool SupportsSurroundingText => false;

        public override string SurroundingText => "";

        public override Rect CursorRectangle => default;

        public override TextSelection Selection { get; set; }
    }
}
