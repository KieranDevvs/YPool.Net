using System;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// <c>y.controls.YahooFrame</c>: a top-level window whose content is one toolkit container. Closing it (the window's
/// close button, or the <see cref="SetDefaultAction">default action</see> button) calls <see cref="Close"/>.
/// </summary>
public class YahooFrame : AwtComponent
{
    /// <summary>Set once at startup by the platform.</summary>
    public static IWindowSystem? WindowSystem { get; set; }

    private readonly bool _disposeOnClose;
    private INativeWindow? _window;
    private YahooComponent? _defaultAction;
    private string _title;

    public YahooFrame(Processor processor)
        : this("", processor)
    {
    }

    public YahooFrame(string title, Processor processor)
        : this(title, false, processor)
    {
    }

    public YahooFrame(string title, bool disposeOnClose, Processor processor)
    {
        _title = title;
        _disposeOnClose = disposeOnClose;
        Processor = processor;
        Container = new YahooContainer(this, processor);
        Surface = new CanvasSurface(Container);
    }

    public Processor Processor { get; }

    /// <summary>Null once disposed (as in Java).</summary>
    public YahooContainer? Container { get; private set; }

    public CanvasSurface Surface { get; }

    public string Title
    {
        get => _title;
        set
        {
            _title = value;

            if (_window is not null)
            {
                _window.Title = value;
            }
        }
    }

    public bool IsVisible => _window?.IsVisible ?? false;

    public bool IsDisposed { get; private set; }

    protected INativeWindow Window => _window ??= (WindowSystem ?? throw new InvalidOperationException("no window system")).CreateWindow(this, Surface);

    /// <summary>
    /// Java <c>pack</c>: sizes the window to the container's preferred size. As in AWT, the tree is realised
    /// first (<c>addNotify</c> → <c>realingChilds</c>), since some sizes (list rows) are only known then.
    /// </summary>
    public void Pack()
    {
        if (Container is null)
        {
            return;
        }

        if (!Container.Attached)
        {
            Container.Attach();
        }

        var (width, height) = Container.GetPreferredSize();
        SetSize(width, height);
    }

    public void SetSize(int width, int height)
    {
        Surface.SetSize(width, height);
        Window.SetCanvasSize(width, height);
    }

    public (int Width, int Height) Size => (Surface.Width, Surface.Height);

    public void SetLocation(int x, int y) => Window.SetLocation(x, y);

    public (int X, int Y) Location => _window?.Location ?? (0, 0);

    public virtual void SetVisible(bool visible)
    {
        if (IsDisposed)
        {
            return;
        }

        if (visible)
        {
            if (Surface.Width == 0)
            {
                Pack();
            }

            // AWT's addNotify runs once (pack may already have done it).
            if (Container is { Attached: false })
            {
                Container.Attach();
            }

            Window.Show();
        }
        else
        {
            _window?.Hide();
        }
    }

    public void Show() => SetVisible(true);

    public void ToFront() => _window?.ToFront();

    /// <summary>Java <c>close</c>: hide, and dispose if the frame was made to.</summary>
    protected virtual void Close()
    {
        SetVisible(false);

        if (_disposeOnClose)
        {
            Dispose();
        }
    }

    /// <summary>Java <c>dispose</c>.</summary>
    public virtual void Dispose()
    {
        if (Container is null)
        {
            return;
        }

        Container.Close();
        Container = null;
        IsDisposed = true;
        _window?.Close();
        _window = null;
        Surface.Dispose();
    }

    protected virtual void DoGotFocus()
    {
    }

    protected virtual void DoLostFocus()
    {
    }

    public override bool HandleEvent(UiEvent uiEvent)
    {
        if ((uiEvent is WindowCloseEvent && uiEvent.Target == this)
            || (uiEvent is ActionEvent && uiEvent.Target == _defaultAction && _defaultAction is not null))
        {
            Close();
            return true;
        }

        if (uiEvent is FocusEvent focus)
        {
            if (focus.Gained)
            {
                DoGotFocus();
            }
            else
            {
                DoLostFocus();
            }

            return true;
        }

        return base.HandleEvent(uiEvent);
    }

    /// <summary>The platform window's close button was pressed.</summary>
    public void OnCloseRequested() => HandleEvent(new WindowCloseEvent(this));

    public void SetDefaultAction(YahooComponent? value) => _defaultAction = value;
}
