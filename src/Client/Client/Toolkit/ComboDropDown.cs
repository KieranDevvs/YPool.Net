using System;
using YPool.Client.Drawing;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// Java <c>_cls92</c>: the open list of a <see cref="YahooComboBox"/>, an overlay in the container. It has the
/// focus while open and closes when it loses it (a click elsewhere). A scroll bar on the right, when there are
/// more than 14 items, scrolls by dragging.
/// </summary>
public class ComboDropDown : YahooComponent
{
    private const int ScrollBarWidth = 12;

    /// <summary>Java <c>b92</c>.</summary>
    public YahooComboBox Combo;

    /// <summary>Java <c>c92</c>: the width, scroll bar included.</summary>
    public int ListWidth;

    /// <summary>Java <c>d92</c>.</summary>
    public int ListHeight;

    /// <summary>Java <c>e92</c>.</summary>
    private FontMetrics? _metrics;

    /// <summary>Java <c>f92</c>: the scroll bar is being dragged.</summary>
    private bool _draggingScrollBar;

    public ComboDropDown(YahooComboBox combo, int width, int height)
    {
        Combo = combo;
        ListWidth = width;
        ListHeight = height;
        SetBackColor(combo.BackColor);
    }

    private FontMetrics Metrics => _metrics ??= GetFontMetrics(DefaultFont);

    /// <summary>Java <c>cp</c>: highlights the item at <paramref name="y"/>.</summary>
    internal void HighlightAt(int y)
    {
        Combo.HighlightIndex = -1;

        if (y >= 0)
        {
            var itemIndex = Combo.TopIndex + y / Metrics.Height;

            if (itemIndex < Combo.Items.Count)
            {
                Combo.HighlightIndex = itemIndex;
            }
        }
    }

    private int GetVisibleCount() => Combo.GetPopupVisibleCount();

    /// <summary>The width of the item area (without the scroll bar).</summary>
    private int GetItemsWidth() => ListWidth - (Combo.HasPopupScrollBar() ? ScrollBarWidth : 0);

    private bool IsScrollBarHit(int x) => Combo.HasPopupScrollBar() && x >= GetItemsWidth();

    private void ScrollTo(int y)
    {
        if (!Combo.HasPopupScrollBar())
        {
            return;
        }

        var visibleCount = GetVisibleCount();
        var maxOffset = Combo.Items.Count - visibleCount;

        if (maxOffset <= 0)
        {
            Combo.TopIndex = 0;
            return;
        }

        var thumbHeight = Math.Max(16, ListHeight * visibleCount / Combo.Items.Count);
        var trackHeight = ListHeight - thumbHeight;

        if (trackHeight <= 0)
        {
            Combo.TopIndex = 0;
            return;
        }

        var thumbTop = y - thumbHeight / 2;

        if (thumbTop < 0)
        {
            thumbTop = 0;
        }

        if (thumbTop > trackHeight)
        {
            thumbTop = trackHeight;
        }

        Combo.TopIndex = (thumbTop * maxOffset + trackHeight / 2) / trackHeight;
    }

    public override bool OnMouseDown(MouseEvent e)
    {
        int x = e.X, y = e.Y;

        if (IsScrollBarHit(x))
        {
            _draggingScrollBar = true;
            ScrollTo(y);
            Invalidate();

            return true;
        }

        HighlightAt(y);
        var action = Combo.PickHighlighted();

        if (action is not null)
        {
            Combo.DoEvent(action);
        }

        return true;
    }

    public override bool OnMouseDrag(MouseEvent e)
    {
        var y = e.Y;

        if (_draggingScrollBar)
        {
            ScrollTo(y);
            Invalidate();

            return true;
        }

        HighlightAt(y);
        Invalidate();

        return true;
    }

    public override bool OnMouseMove(MouseEvent e)
    {
        int x = e.X, y = e.Y;

        if (IsScrollBarHit(x))
        {
            Combo.HighlightIndex = -1;
        }
        else
        {
            HighlightAt(y);
        }

        Invalidate();

        return true;
    }

    public override bool OnMouseUp(MouseEvent e)
    {
        _draggingScrollBar = false;
        return true;
    }

    public override int GetPreferredHeight() => ListHeight;

    public override int GetPreferredWidth() => ListWidth;

    public override void Paint(YahooGraphics g)
    {
        PaintBackground(g);
        g.SetColor(RgbColor.Black);
        g.DrawRectangle(0, 0, ListWidth, ListHeight);
        g.SetFont(DefaultFont);
        var itemHeight = Combo.ItemMetrics.Height;
        var visibleCount = GetVisibleCount();
        var itemsWidth = GetItemsWidth();

        for (var j = 0; j < visibleCount; j++)
        {
            var index = Combo.TopIndex + j;

            if (index >= Combo.Items.Count)
            {
                break;
            }

            var itemTop = j * itemHeight;
            g.SetColor(RgbColor.Black);

            if (index == Combo.HighlightIndex)
            {
                g.SetColor(DefaultColor);
                g.FillRectangle(0, itemTop, itemsWidth, itemHeight + 2);
                g.SetColor(RgbColor.White);
            }

            g.DrawString(Combo.Items[index], 2, itemTop + Combo.ItemMetrics.Ascent + 2);
        }

        if (Combo.HasPopupScrollBar())
        {
            var barLeft = itemsWidth;
            g.SetColor(new RgbColor(230, 230, 230));
            g.FillRectangle(barLeft, 1, ScrollBarWidth - 1, ListHeight - 1);
            g.SetColor(RgbColor.Gray);
            g.DrawLine(barLeft, 0, barLeft, ListHeight);

            var thumbHeight = Math.Max(16, ListHeight * visibleCount / Combo.Items.Count);
            var maxOffset = Combo.Items.Count - visibleCount;
            var trackHeight = ListHeight - thumbHeight;
            var thumbTop = maxOffset <= 0 ? 0 : Combo.TopIndex * trackHeight / maxOffset;

            g.SetColor(new RgbColor(140, 140, 140));
            g.FillRectangle(barLeft + 2, thumbTop + 2, ScrollBarWidth - 5, thumbHeight - 4);
            g.SetColor(RgbColor.DarkGray);
            g.DrawRectangle(barLeft + 1, thumbTop + 1, ScrollBarWidth - 4, thumbHeight - 2);
        }
    }

    public override bool ProcessEvent(UiEvent e)
    {
        if (e.Target == this && e is FocusEvent { Gained: false })
        {
            if (Combo.DropDown is not null)
            {
                Combo.CloseDropDown();
            }

            return true;
        }

        return base.ProcessEvent(e);
    }

    public override void Attach()
    {
        base.Attach();
        _metrics = GetFontMetrics(DefaultFont);
    }
}
