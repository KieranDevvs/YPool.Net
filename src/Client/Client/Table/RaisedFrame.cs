using YPool.Client.Drawing;
using YPool.Client.Toolkit;

namespace YPool.Client.Table;

/// <summary>Java <c>y.ycontrols._cls43</c>: a component drawn as a raised frame (dark outline, white top-left, grey bottom-right).</summary>
public class RaisedFrame : YahooComponent
{
    /// <summary>Java <c>a43</c>: the highlight (white).</summary>
    private static readonly RgbColor HighlightColor = RgbColor.White;

    /// <summary>Java <c>b43</c>: the inner shadow.</summary>
    private static readonly RgbColor ShadowLineColor = new(0xb0b4b9);

    /// <summary>Java <c>c43</c>: the outline.</summary>
    private static readonly RgbColor OutlineColor = new(0x56616e);

    /// <summary>Java <c>d43</c>: the fill (none if null).</summary>
    public RgbColor? FillColor;

    /// <summary>Java <c>cf</c>: draws the frame over (x, y)–(x + width, y + height), filled with <paramref name="color"/> unless null.</summary>
    public static void DrawRaisedFrame(YahooGraphics graphics, RgbColor? color, int x, int y, int width, int height)
    {
        if (color is not null)
        {
            graphics.SetColor(color);
            graphics.FillRectangle(x, y, width, height);
        }

        graphics.SetColor(OutlineColor);
        graphics.DrawRectangle(x, y, width, height);
        graphics.SetColor(HighlightColor);
        graphics.DrawLine(x + 1, y + 1, x + width - 1, y + 1);
        graphics.DrawLine(x + 1, y + 1, x + 1, y + height - 1);
        graphics.SetColor(ShadowLineColor);
        graphics.DrawLine(x + 2, y + height - 1, x + width - 1, y + height - 1);
        graphics.DrawLine(x + width - 1, y + 2, x + width - 1, y + height - 1);
    }

    public override void Paint(YahooGraphics g) => DrawRaisedFrame(g, FillColor, 0, 0, GetWidth(), GetHeight());
}
