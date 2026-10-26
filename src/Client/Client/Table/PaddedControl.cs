using YPool.Client.Toolkit;

namespace YPool.Client.Table;

/// <summary>
/// Java <c>y.ycontrols._cls139</c>: a control with fixed margins around an inner control; everything added to it
/// goes into the inner control.
/// </summary>
public class PaddedControl : YahooControl
{
    /// <summary>Java <c>control</c>.</summary>
    private readonly YahooControl _inner;

    public PaddedControl(int marginTop, int marginLeft, int marginBottom, int marginRight)
    {
        _inner = new YahooControl();
        AddChild(_inner, 10, 1, 1, 1, 1, 0, 1, marginTop, marginLeft, marginBottom, marginRight, false, false);
    }

    public override void Add(YahooComponent c, int align, int fill, int grow, int colSpan, int rowSpan, int col, int row,
        int marginTop, int marginLeft, int marginBottom, int marginRight, bool absolute, bool overlay) =>
        _inner.Add(c, align, fill, grow, colSpan, rowSpan, col, row, marginTop, marginLeft, marginBottom, marginRight, absolute, overlay);
}
