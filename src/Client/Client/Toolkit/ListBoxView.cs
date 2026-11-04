using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>Java <c>_cls44</c>: the scrolling part of a <see cref="YahooListBox"/>; forwards everything to it.</summary>
public class ListBoxView : YahooList
{
    /// <summary>Java <c>listBox</c>.</summary>
    private readonly YahooListBox _listBox;

    public ListBoxView(YahooListBox listBox, bool verticalScrollBar)
        : base(verticalScrollBar)
    {
        _listBox = listBox;
    }

    public override void CanvasMouseDown(MouseEvent e, int x, int y) => _listBox.CanvasMouseDown(e, x, y);

    public override void CanvasMouseUp(MouseEvent e, int x, int y) => _listBox.CanvasMouseUp(e, x, y);

    public override int GetCanvasHeight() => _listBox.GetCanvasHeight();

    public override int GetCanvasWidth() => _listBox.GetCanvasWidth();

    public override void PaintArea(YahooGraphics g, int left, int right, int top, int bottom) =>
        _listBox.PaintArea(g, left, right, top, bottom);

    public override void OnViewResized(int width, int height) => _listBox.OnViewResized(width, height);

    public override void OnScrolled(int top) => _listBox.OnScrolled(top);
}
