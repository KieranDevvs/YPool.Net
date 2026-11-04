using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary><c>y.controls.YahooRatingSquare</c>: the 8×8 coloured square (in a 12×12 component) of a rating band.</summary>
public class YahooRatingSquare : YahooComponent
{
    public YahooRatingSquare(RgbColor color)
        : base(12, 12)
    {
        SetForeColor(color);
    }

    public override void Paint(YahooGraphics g)
    {
        base.Paint(g);
        g.SetColor(GetForeColor());
        g.FillRectangle(2, 2, 8, 8);
    }
}
