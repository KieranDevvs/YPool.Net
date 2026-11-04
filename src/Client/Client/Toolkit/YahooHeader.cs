using YPool.Client.Drawing;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// <c>y.controls.YahooHeader</c>: the column titles of a <see cref="YahooListBox"/>, on pale yellow, with a small
/// two-tone arrow on the sort column. Clicking a title sorts by that column (if the list sorts at all).
/// </summary>
public class YahooHeader : YahooComponent
{
    /// <summary>Java <c>defaultHeaderColor</c>.</summary>
    public static readonly RgbColor DefaultHeaderColor = new(0xffffcc);

    /// <summary>Java <c>defaultDarkerHeaderColor</c>.</summary>
    public static readonly RgbColor DefaultDarkerHeaderColor = DefaultHeaderColor.Darker();

    /// <summary>Java <c>list</c>.</summary>
    private readonly YahooListBox _list;

    /// <summary>Java <c>fontMetrics</c>: of the default font, fetched when attached.</summary>
    private FontMetrics? _fontMetrics;

    public YahooHeader(YahooListBox list)
    {
        _list = list;
        SetBackColor(DefaultHeaderColor);
    }

    public override bool OnMouseDown(MouseEvent e)
    {
        var x = e.X;

        if (_list.SortColumn != -1)
        {
            for (var column = 0; column < _list.ColumnCount; column++)
            {
                if (x >= _list.ColumnLeft[column + 1])
                {
                    continue;
                }

                _list.SetSortColumn(column);

                break;
            }
        }

        Invalidate();

        return true;
    }

    public override int GetPreferredHeight() => _fontMetrics!.Height + 8;

    public override int GetPreferredWidth() => _list.ListWidth;

    public override void Paint(YahooGraphics g)
    {
        g.SetFont(DefaultFont);
        PaintBackground(g);
        var metrics = _fontMetrics!;

        for (var column = 0; column < _list.ColumnCount; column++)
        {
            var baseline = metrics.Height - metrics.Descent + 2;

            if (column == _list.SortColumn)
            {
                var x = _list.ColumnLeft[column + 1] - 9;
                var y = baseline - metrics.Ascent + 2;

                g.SetColor(DefaultDarkerHeaderColor);
                g.DrawLine(x, y, x + 8, y);
                g.DrawLine(x, y + 1, x + 6, y + 1);
                g.DrawLine(x + 1, y + 2, x + 3, y + 7);
                g.DrawLine(x + 2, y + 2, x + 3, y + 5);

                g.SetColor(RgbColor.White);
                g.DrawLine(x + 5, y + 7, x + 7, y + 2);
                g.DrawLine(x + 5, y + 5, x + 4, y + 2);
                g.DrawLine(x + 7, y + 1, x + 8, y + 1);
            }

            var left = _list.ColumnLeft[column];

            if (column > 0)
            {
                g.SetColor(_list.GridColor);
                g.DrawLine(left, 0, left, GetHeight() - 1);
            }

            var headerText = YahooList.FitText(_list.HeaderCells[column], _list.FontMetrics, _list.ColumnLeft[column + 1] - _list.ColumnLeft[column]);
            g.SetColor(GetForeColor());
            g.DrawString(headerText, left + 2, baseline);
        }
    }

    public override void Attach()
    {
        base.Attach();
        _fontMetrics = GetFontMetrics(DefaultFont);
    }
}
