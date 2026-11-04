using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary>
/// <c>y.controls.YahooRadioGroup</c>: despite the name, the 15×15 indicator of one <see cref="YahooCheckBox"/>: a
/// bevelled box with a tick, or (for a box in a ring) the radio circle with a dot. It paints no background of its own.
/// </summary>
public class YahooRadioGroup : YahooComponent
{
    /// <summary>Java <c>yrg_a</c>.</summary>
    public YahooCheckBox CheckBox;

    public YahooRadioGroup(YahooCheckBox checkBox)
        : base(15, 15)
    {
        CheckBox = checkBox;
    }

    public override void Paint(YahooGraphics g)
    {
        if (CheckBox.NextInGroup != CheckBox)
        {
            var color = RgbColor.White;

            if (CheckBox.Pressed || !CheckBox.IsEnabled())
            {
                color = RgbColor.LightGray;
            }

            g.SetColor(color);
            g.FillRectangle(3, 3, 8, 8);
            g.DrawImage(CheckBox.RadioImage, 1, 1);
        }
        else
        {
            g.SetColor(CheckBox.Pressed ? GetBackColor() : GetLightColor());
            g.FillRectangle(1, 1, GetWidth() - 2, GetHeight() - 2);
            g.DrawRoundedFrame(0, 0, GetWidth(), GetHeight(), GetLightColor(), GetDarkColor());
        }

        if (CheckBox.Checked)
        {
            g.SetColor(RgbColor.Black);

            if (CheckBox.NextInGroup == CheckBox)
            {
                for (var i = 0; i < 3; i++)
                {
                    g.DrawLine(4, 6 + i, 6, 8 + i);
                    g.DrawLine(6, 8 + i, 10, 4 + i);
                }
            }
            else
            {
                g.FillRectangle(5, 5, 4, 4);
            }
        }
    }
}
