using System.Collections.Generic;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// A <see cref="YahooList"/> of components stacked vertically (the avatar chooser). Each
/// component's <see cref="YahooComponent.Row"/> holds its y in the content; hit testing places it under the
/// pointer on demand.
/// </summary>
public sealed class ComponentList : YahooList
{
    /// <summary>The widest component's width (the preferred width).</summary>
    private int _contentWidth;

    /// <summary>The total height of the components added while attached.</summary>
    private int _totalHeight;

    public readonly List<YahooComponent> Items = [];

    /// <summary>The preferred canvas height.</summary>
    private readonly int _canvasHeight;

    public ComponentList()
        : this(100)
    {
    }

    public ComponentList(int canvasHeight)
        : base(true)
    {
        _canvasHeight = canvasHeight;
    }

    /// <summary>The total height of the components added while attached (nothing reads it).</summary>
    public int TotalHeight => _totalHeight;

    /// <summary>Only rewrites the event to content coordinates.</summary>
    public override void CanvasMouseDown(MouseEvent e, int x, int y)
    {
        e.X = x;
        e.Y = y;
    }

    public override void CanvasMouseUp(MouseEvent e, int x, int y)
    {
        e.X = x;
        e.Y = y;
    }

    public override YahooComponent ComponentAt(int x, int y)
    {
        if (BaseComponentAt(x, y) == Canvas)
        {
            y += ScrollTop;

            foreach (var component in Items)
            {
                if (component.Row <= y && component.Row + component.Height >= y)
                {
                    component.Left = 0;
                    component.Top = component.Row - ScrollTop;

                    return component.ComponentAt(x, y - component.Top - ScrollTop);
                }
            }
        }

        return base.ComponentAt(x, y);
    }

    public override void MarkDirty()
    {
        foreach (var component in Items)
        {
            component.MarkDirty();
        }

        base.MarkDirty();
    }

    public override int CanvasHeight => _canvasHeight;

    public override void Detach()
    {
        foreach (var component in Items)
        {
            component.Detach();
        }

        ClearContent();
        base.Detach();
    }

    public override int CanvasWidth => _contentWidth;

    public void Append(YahooComponent component) => Insert(component, Items.Count);

    public void Insert(YahooComponent component, int index)
    {
        if (index > Items.Count)
        {
            index = Items.Count;
        }

        Items.Insert(index, component);
        component.Parent = this;
        component.Overlay = false;

        if (Attached)
        {
            var y = 0;

            for (var k = 0; k < index; k++)
            {
                y += Items[k].GetPreferredHeight();
            }

            component.Attach();
            component.Width = component.GetPreferredWidth();
            component.Height = component.GetPreferredHeight();
            component.Layout();
            component.Column = 0;
            component.Row = y;
            InsertSpace(y, component.GetPreferredHeight());
            _totalHeight += component.GetPreferredHeight();

            if (component.GetPreferredWidth() > _contentWidth)
            {
                _contentWidth = component.GetPreferredWidth();
            }

            Restack();
        }
    }

    public void RemoveAt(int index)
    {
        if (index > Items.Count)
        {
            return;
        }

        var component = Items[index];
        Items.RemoveAt(index);

        if (Attached)
        {
            RemoveSpace(component.Row, component.Height);
            _totalHeight -= component.GetPreferredHeight();
            component.Detach();
        }

        Invalidate();
    }

    /// <summary>Gives every component the full width and recomputes their content y.</summary>
    private void Restack()
    {
        var y = 0;

        foreach (var component in Items)
        {
            component.Width = _contentWidth;
            component.Column = 0;
            component.Row = y;
            component.Layout();
            y += component.Height;
        }
    }

    /// <summary>Hit testing of the list itself (canvas, scroll bar).</summary>
    public YahooComponent BaseComponentAt(int x, int y) => base.ComponentAt(x, y);

    public override void PaintArea(YahooGraphics g, int left, int right, int top, int bottom)
    {
        var y = 0;
        var graphicsTop = g.Top;

        foreach (var component in Items)
        {
            g.Top = graphicsTop + y;
            var height = component.GetPreferredHeight();
            var endsBelowTop = y + height >= top;
            var startsAboveBottom = y < bottom;

            if (startsAboveBottom && endsBelowTop)
            {
                component.Paint(g);
            }

            y += height;
        }
    }

    public override void Attach()
    {
        base.Attach();
        var y = 0;

        foreach (var component in Items)
        {
            component.Attach();
            component.Width = component.GetPreferredWidth();
            component.Height = component.GetPreferredHeight();
            component.Layout();
            component.Column = 0;
            component.Row = y;
            InsertSpace(y, component.GetPreferredHeight());
            _totalHeight += component.GetPreferredHeight();
            y += component.GetPreferredHeight();

            if (component.GetPreferredWidth() > _contentWidth)
            {
                _contentWidth = component.GetPreferredWidth();
            }
        }

        Restack();
    }

    public override void RequestRepaint()
    {
        Canvas.Dirty = true;
        base.RequestRepaint();
    }
}
