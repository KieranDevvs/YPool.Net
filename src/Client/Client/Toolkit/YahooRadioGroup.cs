using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary>
/// Despite the name, the 15×15 indicator of one <see cref="YahooCheckBox"/>: a
/// bevelled box with a tick, or (for a box in a ring) the radio circle with a dot. It paints no background of its own.
/// </summary>
public class YahooRadioGroup : YahooComponent
{
    public YahooCheckBox CheckBox;

    public YahooRadioGroup(YahooCheckBox checkBox)
        : base(15, 15)
    {
        CheckBox = checkBox;
    }

    /// <summary>The ring's shadow (top left, outside).</summary>
    private static readonly RgbColor RadioShadow = new(0x7f7f7f);

    /// <summary>The ring's highlight (bottom right, inside).</summary>
    private static readonly RgbColor RadioLight = new(0xdfdfdf);

    /// <summary>
    /// The original's 12-pixel radio circle (it was an image in the original), at (<paramref name="x"/>,
    /// <paramref name="y"/>) on <paramref name="graphics"/>: a sunken ring of two pixel bands, grey then black on the top left, light grey then white
    /// on the bottom right. Only the ring is drawn: inside it and its corners show what is under it.
    /// </summary>
    internal static void DrawRadioCircle(YahooGraphics graphics, int x, int y)
    {
        void Line(int x1, int y1, int x2, int y2) => graphics.DrawLine(x + x1, y + y1, x + x2, y + y2);

        // Outer band, top left.
        graphics.SetColor(RadioShadow);
        Line(4, 0, 7, 0);
        Line(2, 1, 3, 1);
        Line(8, 1, 9, 1);
        Line(1, 2, 1, 3);
        Line(0, 4, 0, 7);
        Line(1, 8, 1, 9);

        // Inner band, top left.
        graphics.SetColor(RgbColor.Black);
        Line(4, 1, 7, 1);
        Line(2, 2, 3, 2);
        Line(8, 2, 9, 2);
        Line(2, 3, 2, 3);
        Line(1, 4, 1, 7);
        Line(2, 8, 2, 8);

        // Inner band, bottom right.
        graphics.SetColor(RadioLight);
        Line(9, 3, 9, 3);
        Line(10, 4, 10, 7);
        Line(9, 8, 9, 8);
        Line(2, 9, 3, 9);
        Line(8, 9, 9, 9);
        Line(4, 10, 7, 10);

        // Outer band, bottom right.
        graphics.SetColor(RgbColor.White);
        Line(10, 2, 10, 3);
        Line(11, 4, 11, 7);
        Line(10, 8, 10, 9);
        Line(2, 10, 3, 10);
        Line(8, 10, 9, 10);
        Line(4, 11, 7, 11);
    }

    public override void Paint(YahooGraphics g)
    {
        if (CheckBox.NextInGroup != CheckBox)
        {
            var color = RgbColor.White;

            if (CheckBox.Pressed || !CheckBox.IsEnabled)
            {
                color = RgbColor.LightGray;
            }

            g.SetColor(color);
            g.FillRectangle(3, 3, 8, 8);
            DrawRadioCircle(g, 1, 1);
        }
        else
        {
            g.SetColor(CheckBox.Pressed ? GetBackColor() : GetLightColor());
            g.FillRectangle(1, 1, Width - 2, Height - 2);
            g.DrawRoundedFrame(0, 0, Width, Height, GetLightColor(), GetDarkColor());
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
