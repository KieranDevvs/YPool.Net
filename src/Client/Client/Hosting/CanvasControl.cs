using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Hosting;

/// <summary>
/// Shows a toolkit container (a <see cref="CanvasSurface"/>) in Avalonia and feeds it events in the original applet's event model. The toolkit
/// paints on the UI thread at device resolution (logical size × zoom × the screen's scaling); the render thread only
/// draws the resulting snapshot.
/// </summary>
public sealed class CanvasControl : Control
{
    private readonly CanvasSurface _surface;
    private bool _buttonDown;
    private int _lastX;
    private int _lastY;

    public CanvasControl(CanvasSurface surface)
    {
        _surface = surface;
        Focusable = true;
        ClipToBounds = true;
        surface.RepaintRequested += OnRepaintRequested;
        surface.FocusRequested += () => Focus();
        surface.LayoutInvalidated += InvalidateMeasure;
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.None);
        AttachedToVisualTree += (_, _) => FrameClock.FlushRepaints += FlushRepaints;
        DetachedFromVisualTree += (_, _) => FrameClock.FlushRepaints -= FlushRepaints;
    }

    /// <summary>At the end of a display frame's ticks: pending repaints go out, so this frame draws them.</summary>
    private void FlushRepaints()
    {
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
        new(_surface.Width * Zoom, _surface.Height * Zoom);

    public override void Render(DrawingContext context)
    {
        var scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        var scale = (float)(Zoom * scaling);
        SKImage? image;
        _inRender = true;
        var paintStart = ClientTime.NowMillisecondsExact;

        try
        {
            // Only builds new settings when they change (this runs every frame).
            if (_surface.Settings is var settings && (settings.Scale != scale || settings.TextAntialias != SmoothText))
            {
                _surface.SetSettings(settings with { Scale = scale, TextAntialias = SmoothText });
            }

            image = _surface.Paint();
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

        if (image is null)
        {
            return;
        }

        if (ReferenceEquals(_surface, MotionProbe.Surface))
        {
            Diagnostics.CountRender(ClientTime.NowMillisecondsExact - paintStart);
        }

        MotionProbe.OnRendered(_surface, ClientTime.NowMillisecondsExact);
        var bounds = new Rect(0, 0, _surface.Width * Zoom, _surface.Height * Zoom);
        context.Custom(new DrawImage(bounds, image));
    }

    /// <summary>Draws a snapshot on the render thread; owns it, and releases it when Avalonia drops the operation.</summary>
    private sealed class DrawImage(Rect bounds, SKImage image) : ICustomDrawOperation
    {
        private SKImage? _image = image;

        public Rect Bounds => bounds;

        public bool HitTest(Point p) => bounds.Contains(p);

        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);

        public void Render(ImmediateDrawingContext context)
        {
            if (_image is null || context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature)
            {
                return;
            }

            using var lease = feature.Lease();
            var canvas = lease.SkCanvas;
            var destination = new SKRect((float)bounds.Left, (float)bounds.Top, (float)bounds.Right, (float)bounds.Bottom);
            canvas.DrawImage(_image, destination, new SKSamplingOptions(SKFilterMode.Nearest));
        }

        public void Dispose()
        {
            _image?.Dispose();
            _image = null;
        }
    }

    // ---- input ----

    private (int X, int Y) Logical(PointerEventArgs args)
    {
        var position = args.GetPosition(this);
        return ((int)Math.Floor(position.X / Zoom), (int)Math.Floor(position.Y / Zoom));
    }

    private static ModifierKeys Modifiers(KeyModifiers keyModifiers, PointerPointProperties? props = null)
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

        // The original's event model reported the right button as META and the middle one as ALT.
        if (props is { } pointerProperties)
        {
            if (pointerProperties.IsRightButtonPressed || pointerProperties.PointerUpdateKind == PointerUpdateKind.RightButtonReleased)
            {
                modifiers |= ModifierKeys.Meta;
            }

            if (pointerProperties.IsMiddleButtonPressed || pointerProperties.PointerUpdateKind == PointerUpdateKind.MiddleButtonReleased)
            {
                modifiers |= ModifierKeys.Alt;
            }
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

    private void DispatchMouse(MouseEventKind kind, int x, int y, ModifierKeys modifiers, int clickCount = 0) =>
        Dispatch(new MouseEvent(_surface.Container, ClientTime.NowMilliseconds, kind, x, y, modifiers) { ClickCount = clickCount });

    private void DispatchKey(KeyEventKind kind, KeyCode key, ModifierKeys modifiers) =>
        Dispatch(new KeyEvent(_surface.Container, ClientTime.NowMilliseconds, kind, key, modifiers));

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        var (x, y) = Logical(e);
        _buttonDown = true;
        e.Pointer.Capture(this);
        DispatchMouse(MouseEventKind.Down, x, y, Modifiers(e.KeyModifiers, e.GetCurrentPoint(this).Properties), e.ClickCount);
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var (x, y) = Logical(e);
        _buttonDown = false;
        e.Pointer.Capture(null);
        DispatchMouse(MouseEventKind.Up, x, y, Modifiers(e.KeyModifiers, e.GetCurrentPoint(this).Properties));
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var (x, y) = Logical(e);

        if (x == _lastX && y == _lastY)
        {
            return;
        }

        _lastX = x;
        _lastY = y;
        DispatchMouse(_buttonDown ? MouseEventKind.Drag : MouseEventKind.Move, x, y, Modifiers(e.KeyModifiers, e.GetCurrentPoint(this).Properties));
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
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        Dispatch(new FocusEvent(_surface.Container, gained: false));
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
}
