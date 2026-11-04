using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary>Java <c>_cls113</c>: the arrow button of a <see cref="YahooComboBox"/>.</summary>
public class ComboArrowButton : YahooComponent
{
    /// <summary>Java <c>b113</c>.</summary>
    public YahooComboBox Combo;

    public ComboArrowButton(YahooComboBox combo)
    {
        Combo = combo;
    }

    public override int GetPreferredHeight() => Combo.TextBox.GetPreferredHeight();

    public override int GetPreferredWidth() => 15;

    public override void Paint(YahooGraphics g)
    {
        BackColor = GetFaceColor();
        PaintBackground(g);

        for (var i = 0; i < 2; i++)
        {
            g.SetColor(Combo.ArrowPressed ^ (i % 2 == 0) ? RgbColor.White : Combo.GetShadowColor());
            g.MirrorLine(0, 0, 0, 0, GetWidth() - 1, 0, GetWidth(), GetHeight(), i * 2);
            g.MirrorLine(0, 0, 0, 0, 0, GetHeight() - 1, GetWidth(), GetHeight(), i * 2);
        }

        g.SetColor(Combo.Disabled ? RgbColor.Gray : RgbColor.Black);

        for (var j = 0; j < 4; j++)
        {
            var lineY = GetPreferredHeight() / 2 + 2 - j;
            g.DrawLine(7 - j, lineY, 7 + j, lineY);
        }
    }
}
