using System;
using System.Collections.Generic;
using YPool.Client.Drawing;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// A multi-column list with an optional sortable header, a vertical scroll bar,
/// per-cell components (rating squares, avatars) and optional word-wrapping (the chat). Columns share the width
/// in proportion to <see cref="ColumnProportions"/>. A click selects a row (<see cref="ListSelectEvent"/>), a
/// second click on the same row within 500 ms fires <see cref="ActionEvent"/>.
/// </summary>
public class YahooListBox : YahooControl
{
    /// <summary>When the canvas was last clicked (for double clicks).</summary>
    public long LastClickTime;

    /// <summary>The items, in display (sorted) order.</summary>
    public readonly List<ListItem> Items = [];

    /// <summary>The preferred height in rows.</summary>
    public int VisibleRows;

    /// <summary>The preferred width.</summary>
    public int ListWidth;

    public int ItemHeight;

    public int ColumnCount;

    /// <summary>The header titles.</summary>
    public readonly string[] HeaderCells;

    /// <summary>Each column's share of the width (1.0 by default).</summary>
    public readonly double[] ColumnProportions;

    /// <summary>Column x positions (ColCount + 1 of them, the last is the width).</summary>
    public readonly int[] ColumnLeft;

    /// <summary>The column's text is right-aligned.</summary>
    public readonly bool[] ColumnRightAligned;

    /// <summary>The sum of <see cref="ColumnProportions"/>.</summary>
    public double ProportionSum;

    public ListItem? Selected;

    /// <summary>The column of the last selecting click.</summary>
    public int ClickedColumn;

    /// <summary>The sort column (-1: the header doesn't sort).</summary>
    public int SortColumn;

    /// <summary>Clicks select rows.</summary>
    public bool Selectable;

    /// <summary>Long first-column text is wrapped into several rows.</summary>
    public bool WrapLines;

    public readonly YahooHeader Header;

    public FontMetrics? FontMetrics;

    public Font ListBoxFont = DefaultFont;

    public ListItemSort? Sorter;

    /// <summary>Items created so far (each gets the next <see cref="ListItem.Index"/>).</summary>
    public int CreatedItems;

    /// <summary><see cref="ColumnLeft"/> is up to date.</summary>
    public bool ColumnsValid;

    /// <summary>The width text is wrapped to (the canvas width; 0 until laid out).</summary>
    public int WrapWidth;

    /// <summary>Column separators and the line under the header.</summary>
    public RgbColor GridColor = RgbColor.LightGray;

    public readonly ListBoxView View;

    /// <summary>The latest lines of a chat as they were said, not cut into rows. Other lists have none.</summary>
    public List<SaidLine> Said { get; } = [];

    /// <summary>How many lines have been said, with those that are gone.</summary>
    public int SaidCount { get; private set; }

    private const int MostSaid = 100;

    /// <summary>The one-pixel frame cells (and the line under the header).</summary>
    public readonly List<YahooComponent> BorderComponents = [];

    /// <summary>The user scrolled up, so new text doesn't scroll to the end.</summary>
    public bool ScrollLocked;

    private int _imageHeight;
    private readonly PixelImage[]? _avatarImages;

    public YahooListBox()
        : this(4, 50, 1, -1, null, false, true, true, null)
    {
    }

    /// <param name="visibleRows">Preferred height in rows.</param>
    /// <param name="width">Preferred width.</param>
    /// <param name="columnCount">Number of columns.</param>
    /// <param name="sortColumn">Initial sort column, or -1 for no sorting by the header.</param>
    /// <param name="sorter">The order (null with a sort column: <see cref="NameSort"/>; null otherwise: insertion order).</param>
    /// <param name="hasHeader">Shows a column header above the rows.</param>
    /// <param name="selectable">A click selects a row (<see cref="Selectable"/>).</param>
    /// <param name="verticalScrollBar">Has a vertical scroll bar.</param>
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

    /// <summary>Inserts in sort order (or at the end).</summary>
    internal void Add(ListItem item) => InsertAt(item, Sorter is null ? Size() : Sorter.BinarySearch(Items, item));

    public ListItem Add(string text) => Add(text, null);

    public ListItem Add(string text, object? obj)
    {
        var item = new ListItem(this, obj);
        item.Cells[0] = text;
        Add(item);

        return item;
    }

    /// <summary>A chat line "caption: message" with the player's avatar.</summary>
    public ListItem Append(Id id, string message) => Append(id, message, GetForeColor());

    public ListItem Append(Id id, string message, RgbColor? color) => Insert(id, message, Items.Count, color);

    public void Append(string text) => Append(text, GetForeColor());

    public void Append(string text, RgbColor? color) => Insert(text, Items.Count, color);

    /// <summary>Selects the row under (x, y) (content coordinates).</summary>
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

    public void CanvasMouseUp(MouseEvent uiEvent, int x, int y)
    {
    }

    public void Clear()
    {
        Items.Clear();
        Said.Clear();
        Selected = null;
        View.ClearContent();
    }

    public int CanvasHeight => VisibleRows * ItemHeight;

    public int CanvasWidth => ListWidth;

    /// <summary>Back to following new text, and scroll to the end.</summary>
    public void ResumeAutoScroll()
    {
        ScrollLocked = false;
        ScrollToEnd();
    }

    public void SetWrapLines(bool wrap)
    {
        WrapLines = wrap;

        if (wrap)
        {
            Invalidate();
        }
    }

    /// <summary>With a sorter it binary-searches, so the item must be in its sorted place.</summary>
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

    public ListItem Insert(Id id, string message, int index, RgbColor? color)
    {
        var result = Insert($"{id.Caption}: {message}", index, color)!;
        PutAvatarSquare(id.Avatar, result, 0);

        if (WrapLines)
        {
            Said[^1] = Said[^1] with { Avatar = id.Avatar };
        }

        return result;
    }

    internal void InsertAt(ListItem item, int index)
    {
        Items.Insert(index, item);
        View.InsertSpace(index * ItemHeight, ItemHeight);
    }

    /// <summary>The first item whose column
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
    /// Adds text. Before the list is laid out (or without wrapping width)
    /// it is one sorted row; otherwise it is wrapped at spaces into rows at <paramref name="index"/> (continuation
    /// rows indented by two spaces when the list is wider than 50), the list is capped at 256 rows, and it scrolls
    /// to the end unless the user scrolled up. Returns the first row.
    /// </summary>
    public ListItem? Insert(string text, int index, RgbColor? color)
    {
        color ??= GetForeColor();
        ListItem? result = null;

        if (WrapLines)
        {
            Said.Add(new SaidLine(text, color));
            SaidCount++;

            if (Said.Count > MostSaid)
            {
                Said.RemoveAt(0);
            }
        }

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

    /// <summary>Column positions for the width <paramref name="width"/>.</summary>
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

    public void SetColumnRightAligned(int column, bool rightAligned)
    {
        ColumnRightAligned[column] = rightAligned;
        Invalidate();
    }

    /// <summary>Repaints row <paramref name="row"/> if it is visible.</summary>
    public void InvalidateRow(int row)
    {
        if (FontMetrics is not null)
        {
            View.InvalidateRange(row * FontMetrics.Height, FontMetrics.Height);
        }
    }

    /// <summary>Sorts by column <paramref name="column"/>.</summary>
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
    /// Paints the rows in content area <paramref name="left"/> …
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
                var componentsWidth = ComponentsWidth(item, column);
                var text = FittingText(item, column, width);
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

    private static int ComponentsWidth(ListItem item, int column)
    {
        var width = 0;

        foreach (var component in item.Components[column])
        {
            if (component is not null)
            {
                width += component.GetPreferredWidth();
            }
        }

        return width;
    }

    /// <summary>As much of a cell's text as there is room for in a list <paramref name="width"/> pixels wide.</summary>
    private string FittingText(ListItem item, int column, int width) =>
        YahooList.FitText(item.Cells[column], FontMetrics, (int)(width * ColumnProportions[column] / ProportionSum) - ComponentsWidth(item, column));

    /// <summary>The whole text of the cell at (x, y) of the content, if it is cut off, or null.</summary>
    public string? CanvasTextAt(int x, int y)
    {
        if (!ColumnsValid || y < 0 || y / ItemHeight >= Items.Count)
        {
            return null;
        }

        var item = Items[y / ItemHeight];
        var column = Array.FindIndex(ColumnLeft, 1, right => x < right) - 1;

        return column >= 0 && FittingText(item, column, View.ViewWidth) != item.Cells[column] ? item.Cells[column] : null;
    }

    public void ScrollToEnd() => View.ScrollToEnd();

    /// <summary>Shows the list from its first line, and stops following new lines (not in the original).</summary>
    public void ScrollToStart()
    {
        ScrollLocked = true;
        View.ScrollToStart();
    }

    /// <summary>
    /// Shows avatar <paramref name="avatarIndex"/> in slot 5 of column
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

    /// <summary>Puts <paramref name="component"/> in a free slot of a cell.</summary>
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

    /// <summary>The rating square in slot 4 (null removes it).</summary>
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

    /// <summary>A header title.</summary>
    public void SetCell(int column, string text)
    {
        HeaderCells[column] = text;
        Header.Invalidate();
    }

    /// <summary>An item's text (the item moves to its sorted place).</summary>
    public void SetCell(string text, ListItem item, int column)
    {
        var index = IndexOf(item);
        item.Cells[column] = text;
        Reposition(item, index);
    }

    /// <summary>An item's text colour.</summary>
    public void SetColor(RgbColor? color, ListItem item)
    {
        var index = IndexOf(item);
        item.Color = color;
        Reposition(item, index);
    }

    /// <summary>Column <paramref name="column"/>'s share of the width.</summary>
    public void SetColumnProportion(int column, double proportion)
    {
        ColumnProportions[column] = proportion;
        ColumnsValid = false;
        Invalidate();
    }

    public int Size() => Items.Count;

    /// <summary>A row with <paramref name="text"/> at <paramref name="index"/> (not sorted).</summary>
    public ListItem InsertLine(string text, int index) => InsertLine(text, index, null);

    public void PutRatingSquare(RgbColor? color, int row, int column) => PutRatingSquare(color, Items[row], column);

    /// <summary>Moves an item that was at <paramref name="index"/> to its sorted place.</summary>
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

    /// <summary>Sets a sort key through the sorter and re-sorts the item.</summary>
    public void Update(ListItem item, int value, object? obj)
    {
        var index = IndexOf(item);
        Sorter!.SetValue(item, value, obj);
        Reposition(item, index);
    }

    public ListItem InsertLine(string text, int index, object? obj)
    {
        var item = new ListItem(this, obj);
        item.Cells[0] = text;
        InsertAt(item, index);

        return item;
    }

    /// <summary>The view was laid out <paramref name="width"/> wide: recompute the columns and re-wrap.</summary>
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

    /// <summary>The user scrolled: stop following new text unless at the end.</summary>
    public void OnScrolled(int top) => ScrollLocked = View.ContentHeight > top + View.ViewHeight;

    /// <summary><see cref="Insert(string, int, RgbColor?)"/> in the foreground colour.</summary>
    public void InsertWrapped(string text, int index) => Insert(text, index, GetForeColor());
}
