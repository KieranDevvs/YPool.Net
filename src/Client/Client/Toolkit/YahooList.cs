using System;
using System.Text;
using YPool.Client.Drawing;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// The base of the scrolling lists: a clipped canvas (<see cref="ListCanvas"/>)
/// showing a window onto content of <see cref="ContentHeight"/> pixels, with a vertical and optionally a
/// horizontal <see cref="YahooScrollBar"/>. Subclasses paint the content and handle clicks on it in content
/// coordinates.
/// </summary>
public abstract class YahooList : YahooControl
{
    /// <summary>
    /// <paramref name="text"/>, or as much of it as fits in <paramref name="width"/> − 2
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

    /// <summary>Always created, but only added when the list scrolls vertically.</summary>
    public readonly YahooScrollBar VScrollBar;

    public readonly YahooScrollBar? HScrollBar;

    public readonly ListCanvas Canvas;

    /// <summary>The content y at the top of the canvas.</summary>
    public int ScrollTop;

    public int ContentHeight;

    /// <summary>The content x at the left of the canvas.</summary>
    public int ScrollLeft;

    /// <summary>The canvas height.</summary>
    public int ViewHeight;

    /// <summary>The canvas width.</summary>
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
        VScrollBar = new YahooScrollBar(ScrollBarOrientation.Vertical);

        if (vertical)
        {
            Add(VScrollBar, 1, 1, 1, 1, false);
        }

        if (horizontal)
        {
            HScrollBar = new YahooScrollBar(ScrollBarOrientation.Horizontal);
            Add(HScrollBar, 1, 1, 0, 2, false);
        }
    }

    /// <summary>Pulls the view up if it is past the end of the content; true if it moved.</summary>
    public bool ClampScroll()
    {
        if (ContentHeight < ScrollTop + ViewHeight)
        {
            ScrollTop = Math.Max(0, ContentHeight - ViewHeight);
            return true;
        }

        return false;
    }

    /// <summary>A press on the canvas, in content coordinates.</summary>
    public abstract void CanvasMouseDown(MouseEvent uiEvent, int x, int y);

    public abstract void CanvasMouseUp(MouseEvent uiEvent, int x, int y);

    /// <summary>The whole of a text that is cut off at (x, y) of the content, or null where none is.</summary>
    public virtual string? CanvasTextAt(int x, int y) => null;

    /// <summary><paramref name="height"/> pixels of content were inserted at <paramref name="y"/>.</summary>
    public void InsertSpace(int y, int height)
    {
        ContentHeight += height;

        if (y < ScrollTop + ViewHeight)
        {
            Invalidate();
        }

        UpdateScrollBar();
    }

    /// <summary>The canvas's preferred height.</summary>
    public abstract int CanvasHeight { get; }

    /// <summary>The canvas's preferred width.</summary>
    public abstract int CanvasWidth { get; }

    /// <summary>Content rows <paramref name="y"/> … y + height changed: repaint if visible.</summary>
    public void InvalidateRange(int y, int height)
    {
        if (y + height > ScrollTop && y < ScrollTop + ViewHeight)
        {
            Invalidate();
        }
    }

    public void SetLineIncrement(int increment) => VScrollBar.SetLineIncrement(increment);

    /// <summary>Scrolls back to the start of the content (not in the original).</summary>
    public void ScrollToStart()
    {
        ScrollTop = 0;
        UpdateScrollBar();
        Invalidate();
    }

    /// <summary>Scrolls to the end of the content.</summary>
    public void ScrollToEnd()
    {
        ScrollTop = Math.Max(0, ContentHeight - ViewHeight);
        UpdateScrollBar();
        Invalidate();
    }

    /// <summary>
    /// Paints the content area <paramref name="left"/> … <paramref name="right"/>
    /// × <paramref name="top"/> … <paramref name="bottom"/> (content coordinates; note the argument order
    /// as the canvas calls it).
    /// </summary>
    public abstract override void PaintArea(YahooGraphics g, int left, int right, int top, int bottom);

    /// <summary>Only takes the scroll bars' scroll events (everything else bubbles).</summary>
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

    /// <summary>The canvas was laid out at <paramref name="width"/> × <paramref name="height"/>.</summary>
    public virtual void OnViewResized(int width, int height)
    {
    }

    /// <summary>The user scrolled to <paramref name="top"/>.</summary>
    public virtual void OnScrolled(int top)
    {
    }

    /// <summary>All content was removed.</summary>
    public void ClearContent() => RemoveSpace(0, ContentHeight);

    public void UpdateScrollBar() => VScrollBar.SetValues(ScrollTop, Canvas.Height, 0, ContentHeight);

    /// <summary><paramref name="height"/> pixels of content were removed at <paramref name="y"/>.</summary>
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
