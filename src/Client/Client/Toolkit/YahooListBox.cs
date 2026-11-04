using System;
using System.Collections.Generic;
using YPool.Client.Drawing;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// <c>y.controls.YahooListBox</c>: a multi-column list with an optional sortable header, a vertical scroll bar,
/// per-cell components (rating squares, avatars) and optional word-wrapping (the chat). Columns share the width
/// in proportion to <see cref="ColumnProportions"/>. A click selects a row (<see cref="ListSelectEvent"/>), a
/// second click on the same row within 500 ms fires <see cref="ActionEvent"/>.
/// </summary>
public class YahooListBox : YahooControl
{
    /// <summary>Java <c>ylb_f</c>: when the canvas was last clicked (for double clicks).</summary>
    public long LastClickTime;

    /// <summary>Java <c>items</c>, in display (sorted) order.</summary>
    public readonly List<ListItem> Items = [];

    /// <summary>Java <c>h</c>: the preferred height in rows.</summary>
    public int VisibleRows;

    /// <summary>Java <c>i</c>: the preferred width.</summary>
    public int ListWidth;

    public int ItemHeight;

    /// <summary>Java <c>listColCount</c>.</summary>
    public int ColumnCount;

    /// <summary>Java <c>cells</c>: the header titles.</summary>
    public readonly string[] HeaderCells;

    /// <summary>Java <c>proportionalColLeft</c>: each column's share of the width (1.0 by default).</summary>
    public readonly double[] ColumnProportions;

    /// <summary>Java <c>ylb_n</c>: column x positions (ColCount + 1 of them, the last is the width).</summary>
    public readonly int[] ColumnLeft;

    /// <summary>Java <c>ylb_o</c>: the column's text is right-aligned.</summary>
    public readonly bool[] ColumnRightAligned;

    /// <summary>Java <c>ylb_p</c>: the sum of <see cref="ColumnProportions"/>.</summary>
    public double ProportionSum;

    /// <summary>Java <c>selected</c>.</summary>
    public ListItem? Selected;

    /// <summary>Java <c>ylb_r</c>: the column of the last selecting click.</summary>
    public int ClickedColumn;

    /// <summary>Java <c>ylb_s</c>: the sort column (-1: the header doesn't sort).</summary>
    public int SortColumn;

    /// <summary>Java <c>ylb_t</c>: clicks select rows.</summary>
    public bool Selectable;

    /// <summary>Java <c>ylb_u</c>: long first-column text is wrapped into several rows.</summary>
    public bool WrapLines;

    public readonly YahooHeader Header;

    public FontMetrics? FontMetrics;

    public Font ListBoxFont = DefaultFont;

    public ListItemSort? Sorter;

    /// <summary>Java <c>count</c>: items created so far (each gets the next <see cref="ListItem.Index"/>).</summary>
    public int CreatedItems;

    /// <summary>Java <c>ylb_A</c>: <see cref="ColumnLeft"/> is up to date.</summary>
    public bool ColumnsValid;

    /// <summary>Java <c>ylb_B</c>: the width text is wrapped to (the canvas width; 0 until laid out).</summary>
    public int WrapWidth;

    /// <summary>Java <c>color</c>: column separators and the line under the header.</summary>
    public RgbColor GridColor = RgbColor.LightGray;

    /// <summary>Java <c>ylb_D</c>.</summary>
    public readonly ListBoxView View;

    /// <summary>Java <c>listBoxComponents</c>: the one-pixel frame cells (and the line under the header).</summary>
    public readonly List<YahooComponent> BorderComponents = [];

    /// <summary>Java <c>ylb_F</c>: the user scrolled up, so new text doesn't scroll to the end.</summary>
    public bool ScrollLocked;

    private int _imageHeight;
    private readonly PixelImage[]? _avatarImages;

    public YahooListBox()
        : this(4, 50, 1, -1, null, false, true, true, null)
    {
    }

    /// <param name="visibleRows">Java <c>i1</c>: preferred height in rows.</param>
    /// <param name="width">Java <c>j1</c>: preferred width.</param>
    /// <param name="columnCount">Number of columns.</param>
    /// <param name="sortColumn">Java <c>l1</c>: initial sort column, or -1 for no sorting by the header.</param>
    /// <param name="sorter">The order (null with a sort column: <see cref="NameSort"/>; null otherwise: insertion order).</param>
    /// <param name="hasHeader">Java <c>flag</c>.</param>
    /// <param name="selectable">Java <c>flag1</c>.</param>
    /// <param name="verticalScrollBar">Java <c>flag2</c>.</param>
    /// <param name="avatarImages">For <see cref="PutAvatarSquare"/>.</param>
    public YahooListBox(int visibleRows, int width, int columnCount, int sortColumn, ListItemSort? sorter, bool hasHeader,
        bool selectable, bool verticalScrollBar, PixelImage[]? avatarImages)
    {
        View = new ListBoxView(this, verticalScrollBar);
        HeaderCells = new string[columnCount];
        ColumnProportions = new double[columnCount];
        ColumnRightAligned = new bool[columnCount];

        for (var i = 0; i < columnCount; i++)
        {
            HeaderCells[i] = "";
            ColumnProportions[i] = 1.0;
        }

        Selectable = selectable;
        SortColumn = sortColumn;
        Sorter = sorter = sortColumn != -1 && sorter is null ? new NameSort() : sorter;
        ListWidth = width;
        var control = new YahooControl();
        Header = new YahooHeader(this);

        if (hasHeader)
        {
            control.Add(Header, 10, 2, 2, 1, 1, 0, 0);
            var line = new YahooComponent(1, 1);
            control.Add(line, 10, 2, 2, 1, 1, 0, 1);
            line.SetBackColor(GridColor);
            BorderComponents.Add(line);
        }

        VisibleRows = visibleRows;
        ColumnCount = columnCount;
        _avatarImages = avatarImages;
        ColumnLeft = new int[columnCount + 1];

        var cell = new YahooComponent(1, 1);
        BorderComponents.Add(cell);
        Add(cell, 3, 1, 0, 0, false);

        cell = new YahooComponent(1, 1);
        BorderComponents.Add(cell);
        Add(cell, 1, 2, 0, 1, false);

        cell = new YahooComponent(1, 1);
        BorderComponents.Add(cell);
        Add(cell, 3, 1, 0, 3, false);

        cell = new YahooComponent(1, 1);
        BorderComponents.Add(cell);
        Add(cell, 1, 2, 2, 1, false);

        Add(control, 10, 2, 2, 1, 1, 1, 1);
        Add(View, 1, 1, 1, 2, true);
        SetBackColor(RgbColor.White);
    }

    /// <summary>Java <c>add(ListItem)</c>: inserts in sort order (or at the end).</summary>
    internal void Add(ListItem item) => InsertAt(item, Sorter is null ? Size() : Sorter.BinarySearch(Items, item));

    public ListItem Add(string text) => Add(text, null);

    public ListItem Add(string text, object? obj)
    {
        var item = new ListItem(this, obj);
        item.Cells[0] = text;
        Add(item);

        return item;
    }

    /// <summary>Java <c>append(Id, String)</c>: a chat line "caption: message" with the player's avatar.</summary>
    public ListItem Append(Id id, string message) => Append(id, message, GetForeColor());

    public ListItem Append(Id id, string message, RgbColor? color) => Insert(id, message, Items.Count, color);

    public void Append(string text) => Append(text, GetForeColor());

    public void Append(string text, RgbColor? color) => Insert(text, Items.Count, color);

    /// <summary>Java <c>canvasMouseDown</c>: selects the row under (x, y) (content coordinates).</summary>
    public void CanvasMouseDown(MouseEvent uiEvent, int x, int y)
    {
        UiEvent? fire = null;
        var row = Selected is not null ? IndexOf(Selected) : -1;
        var previous = row;

        if (y < 0)
        {
            row = -1;
        }
        else
        {
            row = y / ItemHeight;
        }

        if (row >= Items.Count)
        {
            row = -1;
        }

        Invalidate();

        if (uiEvent.Timestamp - LastClickTime < 500L && previous == row && previous != -1)
        {
            fire = new ActionEvent(this, previous);
            LastClickTime = 0L;
        }
        else if (row != -1)
        {
            for (var i = 1; i <= ColumnCount; i++)
            {
                if (x >= ColumnLeft[i])
                {
                    continue;
                }

                ClickedColumn = i - 1;

                break;
            }

            fire = new ListSelectEvent(this, row);
        }

        LastClickTime = uiEvent.Timestamp;

        if (Selectable)
        {
            if (row >= 0)
            {
                Selected = Items[row];
            }
            else
            {
                Selected = null;
            }
        }

        if (fire is not null)
        {
            DoEvent(fire);
        }
    }

    /// <summary>Java <c>canvasMouseUp</c>.</summary>
    public void CanvasMouseUp(MouseEvent uiEvent, int x, int y)
    {
    }

    public void Clear()
    {
        Items.Clear();
        Selected = null;
        View.ClearContent();
    }

    /// <summary>Java <c>Ds</c>.</summary>
    public int GetCanvasHeight() => VisibleRows * ItemHeight;

    /// <summary>Java <c>Es</c>.</summary>
    public int GetCanvasWidth() => ListWidth;

    public ListItem? GetSelected() => Selected;

    /// <summary>Java <c>Hs</c>: back to following new text, and scroll to the end.</summary>
    public void ResumeAutoScroll()
    {
        ScrollLocked = false;
        ScrollToEnd();
    }

    /// <summary>Java <c>ht</c>.</summary>
    public void SetWrapLines(bool wrap)
    {
        WrapLines = wrap;

        if (wrap)
        {
            Invalidate();
        }
    }

    /// <summary>Java <c>indexOf</c> (with a sorter it binary-searches, so the item must be in its sorted place).</summary>
    public int IndexOf(ListItem item)
    {
        if (Sorter is not null)
        {
            var index = Sorter.BinarySearch(Items, item);

            if (Items[index] == item)
            {
                return index;
            }
        }
        else
        {
            for (var i = 0; i < Items.Count; i++)
            {
                if (Items[i] == item)
                {
                    return i;
                }
            }
        }

        return -1;
    }

    /// <summary>Java <c>insert(Id, String, int, Color)</c>.</summary>
    public ListItem Insert(Id id, string message, int index, RgbColor? color)
    {
        var result = Insert($"{id.Caption}: {message}", index, color)!;
        PutAvatarSquare(id.Avatar, result, 0);

        return result;
    }

    /// <summary>Java <c>insert(ListItem, int)</c>.</summary>
    internal void InsertAt(ListItem item, int index)
    {
        Items.Insert(index, item);
        View.InsertSpace(index * ItemHeight, ItemHeight);
    }

    /// <summary>Java <c>insert(String, int)</c> (despite its name, a search): the first item whose column
    /// <paramref name="column"/> is <paramref name="text"/>.</summary>
    public ListItem? Find(string text, int column)
    {
        foreach (var item in Items)
        {
            if (item.Cells[column] == text)
            {
                return item;
            }
        }

        return null;
    }

    /// <summary>
    /// Java <c>insert(String, int, Color)</c>: adds text. Before the list is laid out (or without wrapping width)
    /// it is one sorted row; otherwise it is wrapped at spaces into rows at <paramref name="index"/> (continuation
    /// rows indented by two spaces when the list is wider than 50), the list is capped at 256 rows, and it scrolls
    /// to the end unless the user scrolled up. Returns the first row.
    /// </summary>
    public ListItem? Insert(string text, int index, RgbColor? color)
    {
        color ??= GetForeColor();
        ListItem? result = null;

        if (WrapWidth == 0 || FontMetrics is null)
        {
            result = Add(text);
            result.Color = color;
        }
        else
        {
            while (text.Length > 0)
            {
                int breakIndex;

                for (breakIndex = text.Length;
                     (FontMetrics.StringWidth(text[..breakIndex]) > WrapWidth - 4 || breakIndex != text.Length && text[breakIndex] != ' ') && breakIndex > 1;
                     breakIndex--)
                {
                }

                if (breakIndex == 1)
                {
                    breakIndex = text.Length;
                }

                var item = InsertLine(text[..breakIndex], index);
                item.Color = color;
                result ??= item;
                index++;

                if (breakIndex == text.Length)
                {
                    break;
                }

                text = text[(breakIndex + 1)..];

                if (WrapWidth > 50)
                {
                    text = $"  {text}";
                }
            }

            if (Size() > 256)
            {
                Remove(0);
            }

            if (!ScrollLocked)
            {
                View.ScrollToEnd();
            }
        }

        return result;
    }

    /// <summary>Java <c>Is</c>: column positions for the width <paramref name="width"/>.</summary>
    internal void ComputeColumns(int width)
    {
        ProportionSum = 0.0;

        for (var i = 0; i < ColumnCount; i++)
        {
            ProportionSum += ColumnProportions[i];
        }

        var runningProportion = 0.0;

        for (var i = 0; i <= ColumnCount; i++)
        {
            ColumnLeft[i] = (int)(width * runningProportion / ProportionSum);

            if (i < ColumnCount)
            {
                runningProportion += ColumnProportions[i];
            }
        }

        ColumnsValid = true;
    }

    /// <summary>Java <c>it</c>.</summary>
    public void SetColumnRightAligned(int column, bool rightAligned)
    {
        ColumnRightAligned[column] = rightAligned;
        Invalidate();
    }

    /// <summary>Java <c>km</c>.</summary>
    public int GetClickedColumn() => ClickedColumn;

    /// <summary>Java <c>Km</c>: repaints row <paramref name="row"/> if it is visible.</summary>
    public void InvalidateRow(int row)
    {
        if (FontMetrics is not null)
        {
            View.InvalidateRange(row * FontMetrics.Height, FontMetrics.Height);
        }
    }

    /// <summary>Java <c>kt</c>: sorts by column <paramref name="column"/>.</summary>
    public void SetSortColumn(int column)
    {
        if (SortColumn != column)
        {
            SortColumn = column;

            if (Sorter is not null)
            {
                Sorter.QuickSort(Items);
                Invalidate();
            }
        }
    }

    /// <summary>
    /// Java <c>paint(g, l, t, r, b)</c>: paints the rows in content area <paramref name="left"/> …
    /// <paramref name="right"/> × <paramref name="top"/> … <paramref name="bottom"/> (called by the view).
    /// </summary>
    public override void PaintArea(YahooGraphics g, int left, int right, int top, int bottom)
    {
        var metrics = FontMetrics!;
        var width = right - left;
        g.SetFont(ListBoxFont);
        g.SetColor(View.GetBackColor());
        g.FillRectangle(left, top, right - left, bottom - top);

        if (!ColumnsValid)
        {
            ComputeColumns(right);
        }

        g.SetColor(GridColor);

        for (var column = 1; column < ColumnCount; column++)
        {
            var x1 = ColumnLeft[column];
            var x2 = ColumnLeft[column + 1];
            g.DrawLine(x1, top, x1, bottom);
            g.DrawLine(x2, top, x2, bottom);
        }

        var row = top / ItemHeight;

        for (var y = row * ItemHeight; row < Items.Count && row * ItemHeight < bottom; y += ItemHeight)
        {
            var item = Items[row];
            var color = item.Color ?? GetForeColor();

            if (item == Selected)
            {
                g.SetColor(color);
                g.FillRectangle(0, y, width, ItemHeight);
                color = View.GetBackColor();
            }

            for (var column = 0; column < ColumnCount; column++)
            {
                var componentsWidth = 0;

                foreach (var component in item.Components[column])
                {
                    if (component is not null)
                    {
                        componentsWidth += component.GetPreferredWidth();
                    }
                }

                var textWidth = (int)(width * ColumnProportions[column] / ProportionSum) - componentsWidth;
                var text = YahooList.FitText(item.Cells[column], metrics, textWidth);
                var x = ColumnRightAligned[column] ? ColumnLeft[column + 1] - 2 - metrics.StringWidth(text) - componentsWidth : ColumnLeft[column] + 2;
                var graphicsLeft = g.Left;
                var graphicsTop = g.Top;

                foreach (var component in item.Components[column])
                {
                    if (component is not null)
                    {
                        g.Left = graphicsLeft + x;
                        g.Top = graphicsTop + y + (ItemHeight - component.GetPreferredHeight()) / 2;
                        component.Paint(g);
                        x += component.GetPreferredWidth();
                    }
                }

                g.Left = graphicsLeft;
                g.Top = graphicsTop;
                g.SetColor(color);
                var baseline = y + (ItemHeight + metrics.Height) / 2 - metrics.Descent;

                if (item.HighlightColors.Count == 0)
                {
                    g.DrawString(text, x, baseline);
                }
                else
                {
                    var done = 0;

                    for (var highlightIndex = 0; highlightIndex < item.HighlightColors.Count; highlightIndex++)
                    {
                        var start = item.HighlightStarts[highlightIndex];
                        var end = item.HighlightEnds[highlightIndex];
                        var highlight = item.HighlightColors[highlightIndex];

                        var segment = text[done..start];
                        g.DrawString(segment, x, baseline);
                        x += metrics.StringWidth(segment);

                        segment = text[start..end];
                        g.SetColor(highlight);
                        var segmentWidth = metrics.StringWidth(segment);
                        g.FillRectangle(x, y, segmentWidth, ItemHeight);
                        g.SetColor(GetBackColor());
                        g.DrawString(segment, x, baseline);
                        x += segmentWidth;
                        done = end;
                    }

                    g.SetColor(color);
                    g.DrawString(text[done..], x, baseline);
                }
            }

            row++;
        }
    }

    /// <summary>Java <c>pt</c>.</summary>
    public void ScrollToEnd() => View.ScrollToEnd();

    /// <summary>Shows the list from its first line, and stops following new lines (not in Java).</summary>
    public void ScrollToStart()
    {
        ScrollLocked = true;
        View.ScrollToStart();
    }

    /// <summary>
    /// Java <c>putAvatarSquare</c>: shows avatar <paramref name="avatarIndex"/> in slot 5 of column
    /// <paramref name="column"/>. A taller image than any before raises the row height (and re-attaches the list).
    /// </summary>
    public void PutAvatarSquare(int avatarIndex, ListItem item, int column)
    {
        if (item.Components[column][5] is not null)
        {
            RemoveComponent(item, column, 5);
        }

        var image = _avatarImages![avatarIndex];
        var taller = image.Height > _imageHeight;

        if (taller)
        {
            _imageHeight = image.Height;
        }

        PutComponent(new YahooImage(image), item, column, 5);

        if (taller)
        {
            Attach();
        }
    }

    /// <summary>Java <c>putComponent</c>: puts <paramref name="component"/> in a free slot of a cell.</summary>
    public void PutComponent(YahooComponent component, ListItem item, int column, int slot)
    {
        if (item.Components[column][slot] is null)
        {
            var index = IndexOf(item);
            item.Components[column][slot] = component;

            if (Attached)
            {
                component.Attach();
            }

            Reposition(item, index);
        }
    }

    /// <summary>Java <c>putRatingSquare</c>: the rating square in slot 4 (null removes it).</summary>
    public void PutRatingSquare(RgbColor? color, ListItem item, int column)
    {
        if (item.Components[column][4] is not null)
        {
            RemoveComponent(item, column, 4);
        }

        if (color is not null)
        {
            PutComponent(new YahooRatingSquare(color), item, column, 4);
        }
    }

    public override void Attach()
    {
        FontMetrics = GetFontMetrics(ListBoxFont);
        ItemHeight = Math.Max(FontMetrics.Height, _imageHeight);
        View.SetLineIncrement(ItemHeight);
        View.ClearContent();
        View.InsertSpace(0, Items.Count * ItemHeight);

        foreach (var item in Items)
        {
            for (var column = 0; column < ColumnCount; column++)
            {
                foreach (var component in item.Components[column])
                {
                    component?.Attach();
                }
            }
        }

        base.Attach();
    }

    public void Remove(int index)
    {
        if (index == -1)
        {
            return;
        }

        if (Items[index] == Selected)
        {
            Selected = null;
        }

        Items.RemoveAt(index);
        View.RemoveSpace(index * ItemHeight, ItemHeight);
    }

    public void Remove(ListItem item) => Remove(IndexOf(item));

    public void RemoveComponent(ListItem item, int column, int slot)
    {
        var component = item.Components[column][slot];

        if (component is not null)
        {
            var index = IndexOf(item);
            item.Components[column][slot] = null;

            if (Attached)
            {
                component.Detach();
            }

            Reposition(item, index);
        }
    }

    /// <summary>Java <c>setCell(int, String)</c>: a header title.</summary>
    public void SetCell(int column, string text)
    {
        HeaderCells[column] = text;
        Header.Invalidate();
    }

    /// <summary>Java <c>setCell(String, ListItem, int)</c>: an item's text (the item moves to its sorted place).</summary>
    public void SetCell(string text, ListItem item, int column)
    {
        var index = IndexOf(item);
        item.Cells[column] = text;
        Reposition(item, index);
    }

    /// <summary>Java <c>setColor</c>: an item's text colour.</summary>
    public void SetColor(RgbColor? color, ListItem item)
    {
        var index = IndexOf(item);
        item.Color = color;
        Reposition(item, index);
    }

    /// <summary>Java <c>setProportionalColLeft</c>: column <paramref name="column"/>'s share of the width.</summary>
    public void SetColumnProportion(int column, double proportion)
    {
        ColumnProportions[column] = proportion;
        ColumnsValid = false;
        Invalidate();
    }

    public int Size() => Items.Count;

    /// <summary>Java <c>ts</c>: a row with <paramref name="text"/> at <paramref name="index"/> (not sorted).</summary>
    public ListItem InsertLine(string text, int index) => InsertLine(text, index, null);

    /// <summary>Java <c>um</c>.</summary>
    public void PutRatingSquare(RgbColor? color, int row, int column) => PutRatingSquare(color, Items[row], column);

    /// <summary>Java <c>update(ListItem, int)</c>: moves an item that was at <paramref name="index"/> to its sorted place.</summary>
    internal void Reposition(ListItem item, int index)
    {
        if (Sorter is not null)
        {
            Items.RemoveAt(index);
            var newIndex = Sorter.BinarySearch(Items, item);

            if (index != newIndex)
            {
                View.RemoveSpace(index * ItemHeight, ItemHeight);
            }

            Items.Insert(newIndex, item);

            if (index != newIndex)
            {
                View.InsertSpace(newIndex * ItemHeight, ItemHeight);
            }
        }

        Invalidate();
    }

    /// <summary>Java <c>update(ListItem, int, Object)</c>: sets a sort key through the sorter and re-sorts the item.</summary>
    public void Update(ListItem item, int value, object? obj)
    {
        var index = IndexOf(item);
        Sorter!.SetValue(item, value, obj);
        Reposition(item, index);
    }

    /// <summary>Java <c>us</c>.</summary>
    public ListItem InsertLine(string text, int index, object? obj)
    {
        var item = new ListItem(this, obj);
        item.Cells[0] = text;
        InsertAt(item, index);

        return item;
    }

    /// <summary>Java <c>Us</c>: the view was laid out <paramref name="width"/> wide: recompute the columns and re-wrap.</summary>
    public void OnViewResized(int width, int height)
    {
        ComputeColumns(width);
        WrapWidth = width;

        if (WrapLines)
        {
            for (var k = 0; k < Items.Count; k++)
            {
                var item = Items[k];

                if (FontMetrics!.StringWidth(item.Cells[0]) > width - 4)
                {
                    Remove(k);
                    InsertWrapped(item.Cells[0], k);
                }
            }

            View.ScrollToEnd();
        }

        Invalidate();
        Header.Invalidate();
    }

    /// <summary>Java <c>Vs</c>: the user scrolled: stop following new text unless at the end.</summary>
    public void OnScrolled(int top) => ScrollLocked = View.GetContentHeight() > top + View.GetViewHeight();

    /// <summary>Java <c>ys</c>: <see cref="Insert(string, int, RgbColor?)"/> in the foreground colour.</summary>
    public void InsertWrapped(string text, int index) => Insert(text, index, GetForeColor());
}
