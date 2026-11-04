using System;
using System.Text;
using YPool.Client.Drawing;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// <c>y.controls.YahooList</c>: the base of the scrolling lists: a clipped canvas (<see cref="ListCanvas"/>)
/// showing a window onto content of <see cref="ContentHeight"/> pixels, with a vertical and optionally a
/// horizontal <see cref="YahooScrollBar"/>. Subclasses paint the content and handle clicks on it in content
/// coordinates.
/// </summary>
public abstract class YahooList : YahooControl
{
    /// <summary>
    /// Java <c>getText</c>: <paramref name="text"/>, or as much of it as fits in <paramref name="width"/> − 2
    /// pixels followed by "..".
    /// </summary>
    public static string FitText(string text, FontMetrics? metrics, int width)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (metrics is null)
        {
            throw new ArgumentException("null fm", nameof(metrics));
        }

        var trimmed = new StringBuilder(text);
        var result = text;

        while (metrics.StringWidth(result) > width - 2 && trimmed.Length > 0)
        {
            trimmed.Length--;
            result = $"{trimmed}..";
        }

        return result;
    }

    /// <summary>Java <c>a123</c>: always created, but only added when the list scrolls vertically.</summary>
    public readonly YahooScrollBar VScrollBar;

    /// <summary>Java <c>b123</c>.</summary>
    public readonly YahooScrollBar? HScrollBar;

    /// <summary>Java <c>c123</c>.</summary>
    public readonly ListCanvas Canvas;

    /// <summary>Java <c>d123</c>: the content y at the top of the canvas.</summary>
    public int ScrollTop;

    /// <summary>Java <c>e123</c>.</summary>
    public int ContentHeight;

    /// <summary>Java <c>f123</c>: the content x at the left of the canvas.</summary>
    public int ScrollLeft;

    /// <summary>Java <c>g123</c>: the canvas height.</summary>
    public int ViewHeight;

    /// <summary>Java <c>h</c>: the canvas width.</summary>
    public int ViewWidth;

    protected YahooList()
        : this(true)
    {
    }

    protected YahooList(bool vertical)
        : this(false, vertical)
    {
    }

    protected YahooList(bool horizontal, bool vertical)
    {
        Canvas = new ListCanvas(this);
        Add(Canvas, 1, 1, 0, 1, true);
        VScrollBar = new YahooScrollBar(YahooScrollBar.Vertical);

        if (vertical)
        {
            Add(VScrollBar, 1, 1, 1, 1, false);
        }

        if (horizontal)
        {
            HScrollBar = new YahooScrollBar(YahooScrollBar.Horizontal);
            Add(HScrollBar, 1, 1, 0, 2, false);
        }
    }

    /// <summary>Java <c>_v</c>: pulls the view up if it is past the end of the content; true if it moved.</summary>
    public bool ClampScroll()
    {
        if (ContentHeight < ScrollTop + ViewHeight)
        {
            ScrollTop = Math.Max(0, ContentHeight - ViewHeight);
            return true;
        }

        return false;
    }

    /// <summary>Java <c>av</c>.</summary>
    public int GetContentHeight() => ContentHeight;

    /// <summary>Java <c>canvasMouseDown</c>: a press on the canvas, in content coordinates.</summary>
    public abstract void CanvasMouseDown(MouseEvent uiEvent, int x, int y);

    /// <summary>Java <c>canvasMouseUp</c>.</summary>
    public abstract void CanvasMouseUp(MouseEvent uiEvent, int x, int y);

    /// <summary>Java <c>cv</c>: <paramref name="height"/> pixels of content were inserted at <paramref name="y"/>.</summary>
    public void InsertSpace(int y, int height)
    {
        ContentHeight += height;

        if (y < ScrollTop + ViewHeight)
        {
            Invalidate();
        }

        UpdateScrollBar();
    }

    /// <summary>Java <c>Ds</c>: the canvas's preferred height.</summary>
    public abstract int GetCanvasHeight();

    /// <summary>Java <c>Es</c>: the canvas's preferred width.</summary>
    public abstract int GetCanvasWidth();

    /// <summary>Java <c>fv</c>: content rows <paramref name="y"/> … y + height changed: repaint if visible.</summary>
    public void InvalidateRange(int y, int height)
    {
        if (y + height > ScrollTop && y < ScrollTop + ViewHeight)
        {
            Invalidate();
        }
    }

    /// <summary>Java <c>getHeight</c> (an override in Java): the canvas height, not the list's.</summary>
    public int GetViewHeight() => ViewHeight;

    /// <summary>Java <c>gv</c>.</summary>
    public void SetLineIncrement(int increment) => VScrollBar.SetLineIncrement(increment);

    /// <summary>Scrolls back to the start of the content (not in Java).</summary>
    public void ScrollToStart()
    {
        ScrollTop = 0;
        UpdateScrollBar();
        Invalidate();
    }

    /// <summary>Java <c>jv</c>: scrolls to the end of the content.</summary>
    public void ScrollToEnd()
    {
        ScrollTop = Math.Max(0, ContentHeight - ViewHeight);
        UpdateScrollBar();
        Invalidate();
    }

    /// <summary>
    /// Java <c>paint(g, l, t, r, b)</c>: paints the content area <paramref name="left"/> … <paramref name="right"/>
    /// × <paramref name="top"/> … <paramref name="bottom"/> (content coordinates; note the argument order
    /// as the canvas calls it).
    /// </summary>
    public abstract override void PaintArea(YahooGraphics g, int left, int right, int top, int bottom);

    /// <summary>Java <c>processEvent</c>: only takes the scroll bars' scroll events (everything else bubbles).</summary>
    public override bool ProcessEvent(UiEvent e)
    {
        if (e.Target == VScrollBar && e is ScrollEvent vertical)
        {
            ScrollTop = vertical.Value;
            OnScrolled(ScrollTop);
            Invalidate();
        }
        else if (e.Target == HScrollBar && e is ScrollEvent horizontal)
        {
            ScrollLeft = horizontal.Value;
            Invalidate();
        }
        else
        {
            return false;
        }

        return true;
    }

    /// <summary>Java <c>Us</c>: the canvas was laid out at <paramref name="width"/> × <paramref name="height"/>.</summary>
    public virtual void OnViewResized(int width, int height)
    {
    }

    /// <summary>Java <c>Vs</c>: the user scrolled to <paramref name="top"/>.</summary>
    public virtual void OnScrolled(int top)
    {
    }

    /// <summary>Java <c>Xu</c>: all content was removed.</summary>
    public void ClearContent() => RemoveSpace(0, ContentHeight);

    /// <summary>Java <c>Yu</c>.</summary>
    public void UpdateScrollBar() => VScrollBar.SetValues(ScrollTop, Canvas.Height, 0, ContentHeight);

    /// <summary>Java <c>Zu</c>: <paramref name="height"/> pixels of content were removed at <paramref name="y"/>.</summary>
    public void RemoveSpace(int y, int height)
    {
        ContentHeight -= height;

        if (ClampScroll() || y < ScrollTop + ViewHeight)
        {
            Invalidate();
        }

        UpdateScrollBar();
    }
}
