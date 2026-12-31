using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// The clipped viewport of a <see cref="YahooList"/>. Paints the list's content shifted by
/// the scroll position and passes presses on in content coordinates.
/// </summary>
public class ListCanvas : YahooComponent
{
    public readonly YahooList List;

    public ListCanvas(YahooList list)
        : base(true)
    {
        List = list;
    }

    public override bool OnMouseDown(MouseEvent e)
    {
        var x = e.X;
        var y = e.Y;

        List.CanvasMouseDown(e, x, y + List.ScrollTop);

        return true;
    }

    public override bool OnMouseUp(MouseEvent e)
    {
        var x = e.X;
        var y = e.Y;

        List.CanvasMouseUp(e, x, y + List.ScrollTop);

        return true;
    }

    public override string? WholeTextAt(int x, int y) => List.CanvasTextAt(x + List.ScrollLeft, y + List.ScrollTop);

    public override int GetPreferredHeight() => List.CanvasHeight;

    public override int GetPreferredWidth() => List.CanvasWidth;

    public override void Layout()
    {
        base.Layout();
        List.OnViewResized(Width, Height);
        List.ViewHeight = Height;
        List.ViewWidth = Width;
        List.ClampScroll();
        List.UpdateScrollBar();
    }

    public override void Paint(YahooGraphics g)
    {
        g.Left -= List.ScrollLeft;
        g.Top -= List.ScrollTop;
        List.PaintArea(g, List.ScrollLeft, List.ScrollLeft + List.ViewWidth, List.ScrollTop, List.ScrollTop + List.ViewHeight);
    }
}
