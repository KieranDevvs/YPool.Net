using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary>
/// <c>y.controls.ArrowControl</c>: a filled block arrow with a black outline, hidden until
/// <see cref="SetVisible"/>(true). The pool table uses it to point at the player to move and as the aiming arrow.
/// </summary>
public class ArrowControl : YahooComponent
{
    /// <summary>Java <c>arrow_a</c>.</summary>
    private readonly Polygon _shape;

    /// <summary>Java <c>arrow_left</c>: the preferred width (after rotation).</summary>
    private readonly int _arrowWidth;

    /// <summary>Java <c>arrow_top</c>: the preferred height (after rotation).</summary>
    private readonly int _arrowHeight;

    /// <summary>Java <c>arrow_visible</c>.</summary>
    private bool _arrowVisible;

    /// <summary>An arrow pointing in <paramref name="direction"/> (see <see cref="Arrow.Create"/>), cyan-dark by default.</summary>
    public ArrowControl(int direction, int width, int height)
    {
        if (direction % 2 == 0)
        {
            _arrowWidth = width;
            _arrowHeight = height;
        }
        else
        {
            _arrowWidth = height;
            _arrowHeight = width;
        }

        _shape = Arrow.Create(0, 0, width, height, direction);
        SetForeColor(RgbColor.Cyan.Darker());
    }

    public bool ArrowVisible => _arrowVisible;

    public override int GetPreferredHeight() => _arrowHeight;

    public override int GetPreferredWidth() => _arrowWidth;

    public override void Paint(YahooGraphics g)
    {
        PaintBackground(g);

        if (_arrowVisible)
        {
            g.SetColor(GetForeColor());
            g.FillPolygon(_shape);
            g.SetColor(RgbColor.Black);
            g.DrawPolygon(_shape);
        }
    }

    public void SetVisible(bool visible)
    {
        _arrowVisible = visible;
        Invalidate();
    }
}
