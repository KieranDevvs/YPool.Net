using System;
using System.Collections.Generic;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// <c>y.controls.YahooControl</c>: a component with children, laid out on a 16×16 grid (or, in other modes, as
/// uniform cells or cards), plus absolutely placed children on top. Painting is incremental: a child repaints only
/// when dirty; overlays repaint in a separate pass.
/// </summary>
/// <remarks>
/// Layout modes (Java <c>O</c>): 0 grid, centred in spare space unless something grows; 1 uniform cells;
/// 2 cards (every child fills the control, only <see cref="Card"/> shows); 3 grid with columns/rows 0 and 2
/// sized alike.
/// </remarks>
public class YahooControl : YahooComponent
{
    private const int GridSize = 16;

    /// <summary>Java <c>Q</c>: z-order sort of absolutely placed children.</summary>
    private static readonly ZOrderSort ZSort = new();

    /// <summary>Java <c>components</c>, in insertion (or z) order.</summary>
    public readonly List<YahooComponent> Children = [];

    /// <summary>Java <c>yctrl_u</c>: a component sized to the control that paints its background.</summary>
    public YahooComponent? BackgroundComponent;

    /// <summary>Java <c>componentLayout</c>: [row, col].</summary>
    public readonly YahooComponent?[,] Grid = new YahooComponent?[GridSize, GridSize];

    // Java yctrl_w / yctrl_x: minimum column widths / row heights.
    internal readonly int[] ColumnMin = new int[GridSize];
    internal readonly int[] RowMin = new int[GridSize];

    // Java yctrl_y / yctrl_z: prefix sums of the minimums ([16] is the preferred size).
    internal readonly int[] ColumnMinSum = new int[GridSize + 1];
    internal readonly int[] RowMinSum = new int[GridSize + 1];

    // Java yctrl_A / B: actual sizes; C / D: positions.
    internal readonly int[] ColumnSize = new int[GridSize];
    internal readonly int[] RowSize = new int[GridSize];
    internal readonly int[] ColumnPosition = new int[GridSize + 1];
    internal readonly int[] RowPosition = new int[GridSize + 1];

    /// <summary>Java <c>E</c> / <c>F</c> / <c>G</c> / <c>yctrl_H</c>: an in-progress drag.</summary>
    internal YahooComponent? DragImage;
    internal YahooComponent? DragSource;
    internal int DragOffsetX;
    internal int DragOffsetY;

    /// <summary>Java <c>I</c>: in the overlay pass, child controls go after plain components.</summary>
    public bool ControlsOverlayLast;

    // Java yctrl_J / K / L / M: which columns/rows grow, and how many.
    internal readonly bool[] ColumnGrows = new bool[GridSize];
    internal readonly bool[] RowGrows = new bool[GridSize];
    internal int GrowColumns;
    internal int GrowRows;

    /// <summary>Java <c>N</c>: the background must be painted on the next paint.</summary>
    public bool BackgroundDirty = true;

    /// <summary>Java <c>O</c>.</summary>
    public int LayoutMode;

    /// <summary>Java <c>P</c>: the visible card in mode 2.</summary>
    public int Card;

    public YahooControl()
        : this(0)
    {
    }

    public YahooControl(bool clipped)
        : this(0, clipped)
    {
    }

    public YahooControl(int layoutMode)
        : this(layoutMode, false)
    {
    }

    public YahooControl(int layoutMode, bool clipped)
        : base(clipped)
    {
        LayoutMode = layoutMode;
    }

    /// <summary>A control with a fixed preferred size (layout mode 0).</summary>
    public YahooControl(int width, int height)
        : base(width, height)
    {
    }

    /// <summary>Java <c>_qo</c>.</summary>
    public void SetBackgroundComponent(YahooComponent component)
    {
        BackgroundComponent = component;
        component.Parent = this;

        if (Attached)
        {
            component.Width = Width;
            component.Height = Height;
            component.Attach();
            component.Layout();
        }
    }

    // ---- addChildObject overloads (argument order as in Java) ----

    /// <summary>Single cell (col, 0), centred.</summary>
    public void Add(YahooComponent component, int column) => Add(component, 1, 1, column, 0);

    /// <summary>Absolutely placed at (x, y).</summary>
    public void Add(YahooComponent component, int x, int y, bool overlay) =>
        Add(component, 0, 0, 0, 0, 0, 0, 0, y, x, 0, 0, true, overlay);

    /// <summary>Cell (col, row) with <paramref name="gap"/> pixels of margin from the previous row/column.</summary>
    public void Add(YahooComponent component, int column, int row, int gap) =>
        Add(component, 1, 1, column, row, false, row <= 0 ? 0 : gap, column <= 0 ? 0 : gap, 0, 0);

    public void Add(YahooComponent component, int columnSpan, int rowSpan, int column, int row) =>
        Add(component, 10, 0, 0, columnSpan, rowSpan, column, row);

    public void Add(YahooComponent component, int columnSpan, int rowSpan, int column, int row, bool fillAndGrow) =>
        Add(component, columnSpan, rowSpan, column, row, fillAndGrow, 0, 0, 0, 0);

    public void Add(YahooComponent component, int columnSpan, int rowSpan, int column, int row, bool fillAndGrow,
        int marginTop, int marginLeft, int marginBottom, int marginRight) =>
        Add(component, 10, 1, fillAndGrow ? 1 : 0, columnSpan, rowSpan, column, row, marginTop, marginLeft, marginBottom, marginRight);

    public void Add(YahooComponent component, int align, int fill, int grow, int columnSpan, int rowSpan, int column, int row) =>
        Add(component, align, fill, grow, columnSpan, rowSpan, column, row, 0, 0, 0, 0);

    public void Add(YahooComponent component, int columnSpan, int rowSpan, int column, int row,
        int marginTop, int marginLeft, int marginBottom, int marginRight) =>
        Add(component, 10, 0, 0, columnSpan, rowSpan, column, row, marginTop, marginLeft, marginBottom, marginRight);

    public void Add(YahooComponent component, int align, int fill, int grow, int columnSpan, int rowSpan, int column, int row,
        int marginTop, int marginLeft, int marginBottom, int marginRight) =>
        Add(component, align, fill, grow, columnSpan, rowSpan, column, row, marginTop, marginLeft, marginBottom, marginRight, false);

    public void Add(YahooComponent component, int align, int fill, int grow, int columnSpan, int rowSpan, int column, int row,
        int marginTop, int marginLeft, int marginBottom, int marginRight, bool absolute) =>
        Add(component, align, fill, grow, columnSpan, rowSpan, column, row, marginTop, marginLeft, marginBottom, marginRight, absolute, false);

    /// <summary>Java <c>addChildObject</c> (the full form; every other overload ends here, so overriding it redirects them all).</summary>
    public virtual void Add(YahooComponent component, int align, int fill, int grow, int columnSpan, int rowSpan, int column, int row,
        int marginTop, int marginLeft, int marginBottom, int marginRight, bool absolute, bool overlay) =>
        AddChild(component, align, fill, grow, columnSpan, rowSpan, column, row, marginTop, marginLeft, marginBottom, marginRight, absolute, overlay);

    /// <summary>The non-virtual body of the full <see cref="Add(YahooComponent, int, int, int, int, int, int, int, int, int, int, int, bool, bool)"/> (Java <c>super.addChildObject</c>).</summary>
    protected void AddChild(YahooComponent component, int align, int fill, int grow, int columnSpan, int rowSpan, int column, int row,
        int marginTop, int marginLeft, int marginBottom, int marginRight, bool absolute, bool overlay)
    {
        if (Children.Contains(component))
        {
            return;
        }

        component.Align = align;
        component.Fill = fill;
        component.Grow = grow;
        component.ColumnSpan = columnSpan;
        component.RowSpan = rowSpan;
        component.Column = column;
        component.Row = row;
        component.MarginTop = marginTop;
        component.MarginLeft = marginLeft;
        component.MarginBottom = marginBottom;
        component.MarginRight = marginRight;
        component.Parent = this;
        component.Overlay = overlay;

        if (Attached)
        {
            component.Attach();
        }

        Children.Add(component);

        if (!absolute)
        {
            for (var i = column; i < column + columnSpan; i++)
            {
                for (var j = row; j < row + rowSpan; j++)
                {
                    Grid[j, i] = component;
                }
            }
        }
        else
        {
            component.Absolute = true;
        }

        if (Attached)
        {
            if (component.Absolute)
            {
                PlaceAbsolute(component);

                if (!Overlay)
                {
                    component.Invalidate();
                }
            }
            else
            {
                InvalidateLayout();
            }
        }
    }

    /// <summary>Java <c>Ah</c>: shows <paramref name="image"/> at the pointer and starts a drag from <paramref name="source"/>.</summary>
    internal void BeginDrag(YahooComponent source, YahooComponent image, MouseEvent uiEvent, int x, int y)
    {
        var container = GetContainer()!;
        container.Add(image, x + source.GetWorldLeft(container), y + source.GetWorldTop(container), true);
        DragImage = image;
        DragSource = source;
        DragOffsetX = x - uiEvent.X;
        DragOffsetY = y - uiEvent.Y;
    }

    public override YahooComponent ComponentAt(int x, int y)
    {
        for (var k = Children.Count - 1; k >= 0; k--)
        {
            var component = Children[k];

            if (component.Absolute && component.Contains(x, y) && !component.HitTestDisabled)
            {
                return component.ComponentAt(x - component.Left, y - component.Top);
            }
        }

        foreach (var component in Children)
        {
            if (!component.Absolute && component.Contains(x, y) && (LayoutMode != 2 || component.Column == Card) && !component.HitTestDisabled)
            {
                return component.ComponentAt(x - component.Left, y - component.Top);
            }
        }

        return this;
    }

    public override void MarkDirty()
    {
        Dirty = BackgroundDirty = true;

        foreach (var component in Children)
        {
            component.MarkDirty();
        }
    }

    public override void Detach()
    {
        base.Detach();

        foreach (var component in Children)
        {
            component.Detach();
        }
    }

    public override bool OnMouseUp(MouseEvent e)
    {
        int x = e.X, y = e.Y;

        if (DragImage is null)
        {
            return false;
        }

        Remove(DragImage);
        DragSource!.DoEvent(new DragDropEvent(DragImage, ClientTime.NowMilliseconds,
            x - DragSource.GetWorldLeft(this) + DragOffsetX, y - DragSource.GetWorldTop(this) + DragOffsetY));
        DragImage = null;

        return true;
    }

    public override int GetPreferredHeight()
    {
        if (PreferredHeight != 0)
        {
            return PreferredHeight;
        }

        Measure();

        return RowMinSum[GridSize];
    }

    public override int GetPreferredWidth()
    {
        if (PreferredWidth != 0)
        {
            return PreferredWidth;
        }

        Measure();

        return ColumnMinSum[GridSize];
    }

    public override YahooComponent? GetBackgroundProvider() =>
        BackgroundComponent ?? (Parent is null ? null : BackColor is not null ? null : Parent.GetBackgroundProvider());

    /// <summary>Java <c>ho</c>.</summary>
    internal void PlaceAbsolute(YahooComponent component)
    {
        component.Width = component.GetPreferredWidth();
        component.Height = component.GetPreferredHeight();
        component.Top = component.MarginTop;
        component.Left = component.MarginLeft;
        component.Layout();
    }

    public override void Invalidate()
    {
        if (Attached)
        {
            MarkDirty();
            base.Invalidate();
        }
    }

    /// <summary>Java <c>io</c>: forget the measured layout.</summary>
    internal void ResetLayout()
    {
        base.InvalidateLayout();

        GrowColumns = 0;
        GrowRows = 0;
        Array.Clear(RowGrows);
        Array.Clear(ColumnGrows);
        Array.Clear(ColumnMin);
        Array.Clear(RowMin);
        Array.Clear(ColumnMinSum);
        Array.Clear(RowMinSum);
        Array.Clear(ColumnSize);
        Array.Clear(RowSize);
        Array.Clear(ColumnPosition);
        Array.Clear(RowPosition);
    }

    /// <summary>Java <c>jo</c>: sizes and positions the children in their cells.</summary>
    internal void PlaceChildren()
    {
        foreach (var component in Children)
        {
            if (component.Absolute)
            {
                component.Width = component.GetPreferredWidth();
                component.Height = component.GetPreferredHeight();
            }
            else if (LayoutMode == 2)
            {
                component.Left = 0;
                component.Top = 0;
                component.Width = Width;
                component.Height = Height;
            }
            else if (LayoutMode is 1 or 0 or 3)
            {
                var cellW = ColumnPosition[component.Column + component.ColumnSpan] - ColumnPosition[component.Column] - component.MarginLeft - component.MarginRight;
                var cellH = RowPosition[component.Row + component.RowSpan] - RowPosition[component.Row] - component.MarginTop - component.MarginBottom;
                component.Width = component.Fill is 1 or 2 ? cellW : component.GetPreferredWidth();
                component.Height = component.Fill is 1 or 3 ? cellH : component.GetPreferredHeight();

                if (component.Align is 13 or 12 or 14)
                {
                    component.Left = ColumnPosition[component.Column + component.ColumnSpan] - component.Width - component.MarginRight;
                }
                else if (component.Align is 17 or 18 or 16)
                {
                    component.Left = ColumnPosition[component.Column] + component.MarginLeft;
                }
                else
                {
                    component.Left = ColumnPosition[component.Column] + component.MarginLeft + (cellW - component.Width) / 2;
                }

                if (component.Align is 15 or 14 or 16)
                {
                    component.Top = RowPosition[component.Row + component.RowSpan] - component.Height - component.MarginBottom;
                }
                else if (component.Align is 11 or 12 or 18)
                {
                    component.Top = RowPosition[component.Row] + component.MarginTop;
                }
                else
                {
                    component.Top = RowPosition[component.Row] + component.MarginTop + (cellH - component.Height) / 2;
                }
            }
        }
    }

    /// <summary>Java <c>ko</c>.</summary>
    internal static void PaintChild(YahooComponent component, YahooGraphics graphics)
    {
        if (component.Dirty && component.PaintEnabled)
        {
            component.Dirty = false;

            if (component.Clipped)
            {
                graphics = graphics.Create(0, 0, component.Width, component.Height);
            }

            component.Paint(graphics);
        }
    }

    /// <summary>Java <c>lo</c>: paints the background (if needed) and the dirty children.</summary>
    public void PaintChildren(YahooGraphics graphics, bool skipBackground)
    {
        if (!LayoutValid)
        {
            Layout();
        }

        if (BackgroundDirty)
        {
            if (!skipBackground)
            {
                PaintBackground(graphics);
            }

            MarkDirty();
            BackgroundDirty = Dirty = false;
        }

        int left = graphics.Left, top = graphics.Top;

        foreach (var component in Children)
        {
            if (!component.Overlay && (LayoutMode != 2 || component.Absolute || Card == component.Column))
            {
                graphics.Left = left + component.Left;
                graphics.Top = top + component.Top;
                PaintChild(component, graphics);
            }
        }

        graphics.Left = left;
        graphics.Top = top;
    }

    public override void Layout()
    {
        base.Layout();
        BackgroundDirty = true;
        Measure();
        var spareW = Width - ColumnMinSum[GridSize];
        var spareH = Height - RowMinSum[GridSize];
        ColumnPosition[0] = RowPosition[0] = 0;

        if (LayoutMode == 1)
        {
            int columns = 0, rows = 0;

            for (var row = 0; row < GridSize; row++)
            {
                for (var column = 0; column < GridSize; column++)
                {
                    if (Grid[row, column] is not null)
                    {
                        if (row > rows)
                        {
                            rows = row;
                        }

                        if (column > columns)
                        {
                            columns = column;
                        }
                    }
                }
            }

            rows++;
            columns++;
            var cellWidth = (Width + columns - 1) / columns;
            var cellHeight = (Height + rows - 1) / rows;

            for (var i = 0; i < GridSize; i++)
            {
                ColumnPosition[i + 1] = ColumnPosition[i] + cellWidth;
                RowPosition[i + 1] = RowPosition[i] + cellHeight;
                ColumnSize[i] = cellWidth;
                RowSize[i] = cellHeight;
            }
        }
        else if (LayoutMode is 0 or 3)
        {
            if (GrowColumns == 0)
            {
                ColumnPosition[0] = spareW / 2;
            }

            if (GrowRows == 0)
            {
                RowPosition[0] = spareH / 2;
            }

            int grownColumns = 0, grownRows = 0;

            for (var i = 0; i < GridSize; i++)
            {
                if (ColumnGrows[i] && spareW > 0)
                {
                    var extra = spareW / (GrowColumns - grownColumns);
                    ColumnSize[i] = ColumnMin[i] + extra;
                    spareW -= extra;
                    grownColumns++;
                }
                else
                {
                    ColumnSize[i] = ColumnMin[i];
                }

                ColumnPosition[i + 1] = ColumnPosition[i] + ColumnSize[i];

                if (RowGrows[i] && spareH > 0)
                {
                    var extra = spareH / (GrowRows - grownRows);
                    RowSize[i] = RowMin[i] + extra;
                    spareH -= extra;
                    grownRows++;
                }
                else
                {
                    RowSize[i] = RowMin[i];
                }

                RowPosition[i + 1] = RowPosition[i] + RowSize[i];
            }
        }

        PlaceChildren();

        foreach (var component in Children)
        {
            component.Layout();
            component.Dirty = true;
        }

        if (BackgroundComponent is not null)
        {
            BackgroundComponent.Width = Width;
            BackgroundComponent.Height = Height;
            BackgroundComponent.Layout();
        }
    }

    public override void Paint(YahooGraphics g) => PaintChildren(g, false);

    /// <summary>Java <c>qo</c>.</summary>
    public void ShowCard(int card)
    {
        Card = card;
        Invalidate();
    }

    public override void InvalidateLayout() => ResetLayout();

    public override void Attach()
    {
        base.Attach();

        foreach (var component in Children)
        {
            component.Attach();

            if (component.Absolute)
            {
                PlaceAbsolute(component);
            }

            BackgroundComponent?.Attach();
        }
    }

    /// <summary>Java <c>removeChildObject</c>.</summary>
    public void Remove(YahooComponent component)
    {
        Children.Remove(component);

        if (Attached)
        {
            component.Detach();
        }

        if (!component.Absolute)
        {
            for (var i = 0; i < GridSize; i++)
            {
                for (var j = 0; j < GridSize; j++)
                {
                    if (Grid[i, j] == component)
                    {
                        Grid[i, j] = null;
                    }
                }
            }

            ResetLayout();
        }
        else
        {
            AddDirtyArea(component.Left, component.Top, component.Width, component.Height);

            if (!component.Overlay)
            {
                Invalidate();
            }
        }
    }

    /// <summary>Java <c>ro</c>: re-sorts the children by z-order (Java's own, unstable, quicksort).</summary>
    public void SortByZOrder() => ZSort.QuickSort(Children);

    /// <summary>Java <c>so</c>: measures minimum column widths and row heights.</summary>
    internal void Measure()
    {
        if (LayoutValid)
        {
            return;
        }

        LayoutValid = true;
        ColumnMinSum[0] = RowMinSum[0] = 0;

        if (LayoutMode is 0 or 3)
        {
            for (var i = 0; i < GridSize; i++)
            {
                RowMin[i] = 0;
                var spanMax = new int[i + 1];

                for (var column = 0; column < GridSize; column++)
                {
                    var component = Grid[i, column];

                    if (component is not null && component.Row + component.RowSpan == i + 1)
                    {
                        var height = component.OuterHeight();
                        var growsEarlier = false;

                        for (var j = component.Row; j < i; j++)
                        {
                            if (RowGrows[j])
                            {
                                growsEarlier = true;
                            }
                        }

                        if (!growsEarlier && component.Grow is 1 or 3 && !RowGrows[i])
                        {
                            RowGrows[i] = true;
                            GrowRows++;
                        }

                        if (height > spanMax[component.RowSpan - 1])
                        {
                            spanMax[component.RowSpan - 1] = height;
                        }
                    }
                }

                for (var span = 1; span <= i + 1; span++)
                {
                    var have = 0;

                    for (var k = 0; k < span; k++)
                    {
                        have += RowMin[i - k];
                    }

                    var need = spanMax[span - 1] - have;

                    if (need > 0)
                    {
                        var growing = 0;

                        for (var k = 0; k < span; k++)
                        {
                            if (RowGrows[i - k])
                            {
                                growing++;
                            }
                        }

                        if (growing == 0)
                        {
                            RowMin[i] += need;
                        }

                        var given = 0;

                        for (var k = 0; k < span; k++)
                        {
                            if (RowGrows[i - k])
                            {
                                var share = need / (growing - given);
                                RowMin[i - k] += share;
                                need -= share;
                                given++;
                            }
                        }
                    }
                }
            }

            for (var i = 0; i < GridSize; i++)
            {
                ColumnMin[i] = 0;
                var spanMax = new int[i + 1];

                for (var row = 0; row < GridSize; row++)
                {
                    var component = Grid[row, i];

                    if (component is not null && component.Column + component.ColumnSpan == i + 1)
                    {
                        var width = component.OuterWidth();
                        var growsEarlier = false;

                        for (var j = component.Column; j < i; j++)
                        {
                            if (ColumnGrows[j])
                            {
                                growsEarlier = true;
                            }
                        }

                        if (!growsEarlier && component.Grow is 1 or 2 && !ColumnGrows[i])
                        {
                            ColumnGrows[i] = true;
                            GrowColumns++;
                        }

                        if (width > spanMax[component.ColumnSpan - 1])
                        {
                            spanMax[component.ColumnSpan - 1] = width;
                        }
                    }
                }

                for (var span = 1; span <= i + 1; span++)
                {
                    var have = 0;

                    for (var k = 0; k < span; k++)
                    {
                        have += ColumnMin[i - k];
                    }

                    var need = spanMax[span - 1] - have;

                    if (need > 0)
                    {
                        var growing = 0;

                        for (var k = 0; k < span; k++)
                        {
                            if (ColumnGrows[i - k])
                            {
                                growing++;
                            }
                        }

                        if (growing == 0)
                        {
                            ColumnMin[i] += need;
                        }

                        var given = 0;

                        for (var k = 0; k < span; k++)
                        {
                            if (ColumnGrows[i - k])
                            {
                                var share = need / (growing - given);
                                ColumnMin[i - k] += share;
                                need -= share;
                                given++;
                            }
                        }
                    }
                }
            }

            if (LayoutMode == 3)
            {
                if (ColumnGrows[2])
                {
                    ColumnMin[0] = ColumnMin[2] = Math.Max(ColumnMin[0], ColumnMin[2]);
                }

                if (RowGrows[2])
                {
                    RowMin[0] = RowMin[2] = Math.Max(RowMin[0], RowMin[2]);
                }
            }

            for (var i = 0; i < GridSize; i++)
            {
                ColumnMinSum[i + 1] = ColumnMinSum[i] + ColumnMin[i];
                RowMinSum[i + 1] = RowMinSum[i] + RowMin[i];
            }
        }
        else if (LayoutMode == 2)
        {
            int width = 0, height = 0;

            foreach (var component in Children)
            {
                width = Math.Max(width, component.OuterWidth());
                height = Math.Max(height, component.OuterHeight());
            }

            ColumnMinSum[GridSize] = width;
            RowMinSum[GridSize] = height;
        }
        else if (LayoutMode == 1)
        {
            int cellWidth = 0, cellHeight = 0, columns = 0, rows = 0;

            for (var row = 0; row < GridSize; row++)
            {
                for (var column = 0; column < GridSize; column++)
                {
                    var component = Grid[row, column];

                    if (component is null)
                    {
                        continue;
                    }

                    columns = Math.Max(columns, column + component.ColumnSpan);
                    cellWidth = Math.Max(cellWidth, (component.OuterWidth() + component.ColumnSpan - 1) / component.ColumnSpan);
                    rows = Math.Max(rows, row + component.RowSpan);
                    cellHeight = Math.Max(cellHeight, (component.OuterHeight() + component.RowSpan - 1) / component.RowSpan);
                }
            }

            ColumnMin[0] = cellWidth;
            RowMin[0] = cellHeight;

            for (var i = 1; i <= GridSize; i++)
            {
                ColumnMinSum[i] = ColumnMinSum[i - 1];
                RowMinSum[i] = RowMinSum[i - 1];

                if (i <= columns)
                {
                    if (i < columns)
                    {
                        ColumnMin[i] = cellWidth;
                    }

                    ColumnMinSum[i] += cellWidth;
                }

                if (i <= rows)
                {
                    if (i < rows)
                    {
                        RowMin[i] = cellHeight;
                    }

                    RowMinSum[i] += cellHeight;
                }
            }
        }
    }

    protected internal override void PaintOverlays(YahooGraphics g, int left, int top, int right, int bottom)
    {
        if (Overlay)
        {
            base.PaintOverlays(g, left, top, right, bottom);
            return;
        }

        int graphicsLeft = g.Left, graphicsTop = g.Top;

        foreach (var component in Children)
        {
            if (component.Intersects(left, top, right, bottom) && (LayoutMode != 2 || component.Column == Card) && (!ControlsOverlayLast || component is not YahooControl))
            {
                g.Left = graphicsLeft + component.Left;
                g.Top = graphicsTop + component.Top;
                component.PaintOverlays(g, left - component.Left, top - component.Top, right - component.Left, bottom - component.Top);
            }
        }

        foreach (var component in Children)
        {
            if (component.Intersects(left, top, right, bottom) && (LayoutMode != 2 || component.Column == Card) && ControlsOverlayLast && component is YahooControl)
            {
                g.Left = graphicsLeft + component.Left;
                g.Top = graphicsTop + component.Top;
                component.PaintOverlays(g, left - component.Left, top - component.Top, right - component.Left, bottom - component.Top);
            }
        }
        // Java restored nothing here: the caller resets the origin itself.
    }

    /// <summary>Java <c>Sort.quickSort</c> with <c>ComponentSort</c>: kept exactly, since its (unstable) order decides painting.</summary>
    private sealed class ZOrderSort
    {
        private static int Compare(YahooComponent first, YahooComponent second) => first.RowSpan < second.RowSpan ? -1 : first.RowSpan != second.RowSpan ? 1 : 0;

        public void QuickSort(List<YahooComponent> items) => QuickSort(items, 0, items.Count - 1);

        private static void QuickSort(List<YahooComponent> items, int low, int high)
        {
            if (high <= low)
            {
                return;
            }

            int left = low, right = high;
            var pivot = items[(low + high) / 2];

            while (left <= right)
            {
                while (left < high && Compare(pivot, items[left]) > 0)
                {
                    left++;
                }

                while (right > low && Compare(pivot, items[right]) < 0)
                {
                    right--;
                }

                if (left <= right)
                {
                    (items[left], items[right]) = (items[right], items[left]);
                    left++;
                    right--;
                }
            }

            QuickSort(items, low, right);
            QuickSort(items, left, high);
        }
    }
}
