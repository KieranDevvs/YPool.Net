using System;
using YPool.Client.Drawing;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// <c>y.controls.YahooContainer</c>: the root of a window's component tree. Dispatches the canvas's events to
/// components (mouse to the component under the pointer, or the one pressed; keys to the focused one), tracks the
/// area to repaint, and schedules repaints on a timer whose interval adapts to how long painting takes.
/// </summary>
public class YahooContainer : YahooControl, ITimerHandler
{
    private readonly RunningAverage _paintTimes = new(10);
    private int _dirtyLeft = -1;
    private int _dirtyRight = -1;
    private int _dirtyTop = -1;
    private int _dirtyBottom = -1;

    /// <summary>Java <c>yc_a</c>: target share (%) of time spent painting.</summary>
    public int PaintBudgetPercent = 50;

    /// <summary>Java <c>e</c>: the component the mouse was pressed on (gets drags and the release).</summary>
    public YahooComponent? PressedComponent;

    /// <summary>Java <c>yc_f</c>: the component with the keyboard focus.</summary>
    public YahooComponent? FocusedComponent;

    /// <summary>Java <c>yc_g</c>: the canvas has the focus.</summary>
    public bool HasFocus;

    /// <summary>Java <c>h</c>: the focused component loses the focus when another component is clicked.</summary>
    public bool FocusLostOnClickElsewhere;

    /// <summary>Java <c>j</c>.</summary>
    public bool Closed;

    /// <summary>Java <c>invalidateOn</c>.</summary>
    public bool RepaintPending;

    /// <summary>Java <c>yc_n</c>: when the canvas isn't focused, don't paint changes (show the last frame).</summary>
    public bool PaintOnlyWhenFocused;

    /// <summary>Java <c>yc_t</c>: repaint even though nothing is dirty (to run queued work).</summary>
    public bool ForceRepaint;

    /// <summary>Java <c>yc_u</c> / <c>yc_v</c> / <c>yc_w</c>: the component under the pointer, and where.</summary>
    public YahooComponent? HoverComponent;
    public int HoverX;
    public int HoverY;

    public YahooContainer(IEventOwner owner, Processor processor)
    {
        BackColor = RgbColor.LightGray;
        ForeColor = RgbColor.Black;
        FaceColor = RgbColor.LightGray;
        ShadowColor = RgbColor.DarkGray;
        LightColor = RgbColor.White;
        DarkColor = RgbColor.Black;
        Owner = owner;
        Processor = processor;
        Timer = processor.Timers.Add(this);
    }

    public IEventOwner Owner { get; }

    public Processor Processor { get; }

    /// <summary>Set by the canvas that shows this container.</summary>
    public ICanvasHost? Host { get; set; }

    public TimerEntry? Timer { get; private set; }

    /// <summary>Java <c>Bb</c>: make sure a repaint (and so the queued work) happens soon.</summary>
    public void WakeUp()
    {
        if (_dirtyLeft == -1)
        {
            ForceRepaint = true;
        }

        ScheduleRepaint();
    }

    public override YahooControl GetContainer() => this;

    /// <summary>Java <c>getDimension</c>: the preferred size of the window's canvas.</summary>
    public (int Width, int Height) GetPreferredSize() => (GetPreferredWidth(), GetPreferredHeight());

    public void HandleTimer(long elapsedMs)
    {
        if (RepaintPending)
        {
            RepaintPending = false;
            FlushRepaint();
        }
    }

    /// <summary>Java <c>jb</c>.</summary>
    internal void ScheduleRepaint()
    {
        RepaintPending = true;

        if (Timer is null)
        {
            FlushRepaint();
            return;
        }

        // Java: the next repaint waits long enough that painting takes at most PaintBudgetPercent of the time. A
        // host that repaints on display frames turns this off (the display paces repaints, and a slow paint
        // shouldn't halve the frame rate).
        var average = AdaptiveRepaint ? _paintTimes.Average : 0;
        Timer.SetInterval(Math.Max(15, average * 100 / PaintBudgetPercent));
    }

    /// <summary>
    /// Java's adaptive repaint interval (on by default, as in the applet). The desktop host turns it off and calls
    /// <see cref="FlushPendingRepaint"/> once per display frame.
    /// </summary>
    public static bool AdaptiveRepaint { get; set; } = true;

    /// <summary>Sends a pending repaint now (the host does this at the end of each display frame).</summary>
    public void FlushPendingRepaint()
    {
        if (RepaintPending)
        {
            RepaintPending = false;
            FlushRepaint();
        }
    }

    /// <summary>Records how long a paint took (drives the repaint interval).</summary>
    public void RecordPaintTime(int milliseconds) => _paintTimes.Add(milliseconds);

    /// <summary>
    /// Routes an event from the canvas (in container coordinates) to its component: a press to the component under the
    /// pointer, which then gets the drags and the release; a move to the component under the pointer, with an exit
    /// for the one it left and an enter for the new one; keys to the focused component; and the window's own focus
    /// changes to the focused component. The event is given in that component's coordinates. Anything without a
    /// component goes to the container itself (and so to the window).
    /// </summary>
    public void DispatchEvent(UiEvent uiEvent)
    {
        YahooComponent? target = null;
        var focused = FocusedComponent;

        switch (uiEvent)
        {
            case MouseEvent { Kind: MouseEventKind.Down } mouse:
                target = PressedComponent = ComponentAt(mouse.X, mouse.Y);

                if (FocusLostOnClickElsewhere && focused is not null && focused != target)
                {
                    focused.DoEvent(new FocusEvent(focused, gained: false));
                    FocusedComponent = null;
                }

                break;
            case MouseEvent { Kind: MouseEventKind.Move } mouse:
                target = ComponentAt(mouse.X, mouse.Y);

                if (HoverComponent != target)
                {
                    if (HoverComponent is not null)
                    {
                        // Where the pointer was last over it.
                        var exit = new MouseEvent(HoverComponent, mouse.Timestamp, MouseEventKind.Exit, HoverX, HoverY, mouse.Modifiers);
                        exit.Offset(-HoverComponent.GetWorldLeft(this), -HoverComponent.GetWorldTop(this));
                        HoverComponent.DoEvent(exit);
                    }

                    var enter = new MouseEvent(target, mouse.Timestamp, MouseEventKind.Enter, mouse.X, mouse.Y, mouse.Modifiers);
                    enter.Offset(-target.GetWorldLeft(this), -target.GetWorldTop(this));
                    target.DoEvent(enter);
                    HoverComponent = target;
                    HoverX = mouse.X;
                    HoverY = mouse.Y;
                }

                break;
            case MouseEvent { Kind: MouseEventKind.Exit }:
                target = HoverComponent;
                HoverComponent = null;
                break;
            case MouseEvent { Kind: MouseEventKind.Enter } mouse:
                target = ComponentAt(mouse.X, mouse.Y);
                HoverComponent = target;
                HoverX = mouse.X;
                HoverY = mouse.Y;
                break;
            case MouseEvent { Kind: MouseEventKind.Drag } mouse:
                if (DragImage is not null)
                {
                    mouse.Offset(DragOffsetX, DragOffsetY);
                    mouse.DraggedImage = DragImage;
                    DragImage.SetLocation(mouse.X, mouse.Y);
                    RequestUpdate();
                }

                target = PressedComponent;
                break;
            case MouseEvent { Kind: MouseEventKind.Up }:
                target = PressedComponent;
                PressedComponent = null;
                break;
            case FocusEvent { Gained: false }:
                if (HasFocus)
                {
                    HasFocus = false;

                    if (focused is not null)
                    {
                        uiEvent.Target = target = focused;
                    }
                }

                break;
            case FocusEvent { Gained: true }:
                if (!HasFocus)
                {
                    HasFocus = true;

                    if (FocusedComponent is not null)
                    {
                        uiEvent.Target = target = FocusedComponent;
                    }

                    if (PaintOnlyWhenFocused)
                    {
                        FlushRepaint();
                    }
                }

                Processor.Container = this;
                break;
            case KeyEvent:
                target = FocusedComponent;
                break;
        }

        if (target is not null)
        {
            uiEvent.Offset(-target.GetWorldLeft(this), -target.GetWorldTop(this));
            uiEvent.Target = target;
            target.DoEvent(uiEvent);
        }
        else
        {
            ProcessEvent(uiEvent);
        }
    }

    /// <summary>Java <c>nb</c>: the window closed.</summary>
    public void Close()
    {
        Closed = true;
        Detach();
        Timer?.Stop();

        if (Processor.Container == this)
        {
            Processor.Container = null;
        }
    }

    internal override void AddDirtyArea(int x, int y, int width, int height)
    {
        if (x < _dirtyLeft || _dirtyLeft == -1)
        {
            _dirtyLeft = x;
        }

        if (y < _dirtyTop || _dirtyTop == -1)
        {
            _dirtyTop = y;
        }

        if (x + width > _dirtyRight)
        {
            _dirtyRight = x + width;
        }

        if (y + height > _dirtyBottom)
        {
            _dirtyBottom = y + height;
        }

        if (_dirtyLeft < 0)
        {
            _dirtyLeft = 0;
        }

        if (_dirtyTop < 0)
        {
            _dirtyTop = 0;
        }
    }

    /// <summary>Java <c>ob</c>: asks the canvas to repaint the dirty area.</summary>
    internal void FlushRepaint()
    {
        if (Closed)
        {
            return;
        }

        if (_dirtyLeft != -1)
        {
            if (!HasFocus && PaintOnlyWhenFocused)
            {
                Host?.Repaint(0, 0, 1, 1);
            }
            else
            {
                int left = _dirtyLeft, right = _dirtyRight, top = _dirtyTop, bottom = _dirtyBottom;
                _dirtyLeft = _dirtyTop = _dirtyRight = _dirtyBottom = -1;
                Host?.Repaint(left, top, right - left + 1, bottom - top + 1);
            }
        }
        else if (ForceRepaint)
        {
            Host?.Repaint(0, 0, 1, 1);
        }
    }

    public override bool ProcessEvent(UiEvent uiEvent)
    {
        if (!base.ProcessEvent(uiEvent))
        {
            Owner.HandleEvent(uiEvent);
        }

        return true;
    }

    public override void InvalidateLayout()
    {
        base.InvalidateLayout();
        Host?.InvalidateLayout();
    }

    /// <summary>Java <c>setGraphics</c>: the incremental paint of everything dirty, onto the persistent buffer.</summary>
    public void PaintAll(YahooGraphics graphics)
    {
        graphics.Left = 0;
        graphics.Top = 0;
        Paint(graphics);
    }

    /// <summary>Java <c>tb</c>: the overlay pass for the area (left, top)–(right, bottom).</summary>
    public void PaintOverlayArea(YahooGraphics graphics, int left, int top, int right, int bottom)
    {
        graphics.Left = -left;
        graphics.Top = -top;
        base.PaintOverlays(graphics, left, top, right, bottom);
    }

    public override void RequestRepaint()
    {
        base.RequestRepaint();
        ScheduleRepaint();
    }

    public override void RequestUpdate() => ScheduleRepaint();

    public override void SetFocus(YahooComponent component, bool focusLostOnClickElsewhere)
    {
        var previous = FocusedComponent;
        FocusedComponent = component;
        FocusLostOnClickElsewhere = focusLostOnClickElsewhere;

        if (!HasFocus)
        {
            Host?.RequestFocus();
        }

        if (HasFocus && previous != FocusedComponent)
        {
            previous?.DoEvent(new FocusEvent(previous, gained: false));
            FocusedComponent.DoEvent(new FocusEvent(FocusedComponent, gained: true));
        }
    }

    /// <summary>Java <c>yb</c>: the canvas was resized.</summary>
    public void Resize(int width, int height)
    {
        Width = width;
        Height = height;
        Layout();
    }

    /// <summary>Java <c>_cls67</c>: a running average of the last N values.</summary>
    private sealed class RunningAverage(int size)
    {
        private readonly int[] _values = new int[size];
        private int _sum;
        private int _next;
        private int _count;

        public void Add(int value)
        {
            _sum -= _values[_next];
            _values[_next] = value;
            _sum += value;
            _next = (_next + 1) % _values.Length;
            _count++;
        }

        public int Average => _sum / Math.Max(1, Math.Min(_count, _values.Length));
    }
}
