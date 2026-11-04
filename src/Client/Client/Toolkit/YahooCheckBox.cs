using YPool.Client.Drawing;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// A check box, or a radio button when linked with others. Boxes passed a
/// previous box form a ring (<see cref="NextInGroup"/>) in which at most one is checked, and a checked radio button
/// can't be unchecked by clicking. A click toggles it and fires an <see cref="ActionEvent"/> whose argument is
/// the new state (a boxed bool).
/// </summary>
public class YahooCheckBox : YahooControl
{
    /// <summary>The 12×12 radio-button circle, in <see cref="ImageReader"/> format (the original's literal).</summary>
    public const string RadioImageData = "\u000C\u000C\u0005\uFFFF\uFFFF\uFF00\u0000\uFF7F\u7F7F\u00FF\uFFFF\uFFDF\uDFDF\u000F~<n?{'\u007Fc\u007Fx\u001F~'\u007F\u000C\u000F\u0007p\u0007\u000F\u007F\u007FC\u001F\u000Fwg~S\u007Ft\u001F}g~\u001C\u000F\u0007p\u0007\u000F\u0000\u0000\u0000\u0000\u0000\u0000\u0008\u0000\u0004\u0000\u0001 \u0000\u0008\u0000a0`\u0003\u0000\u0000";

    /// <summary>The box (or circle) drawn left of the caption.</summary>
    internal YahooRadioGroup Indicator;

    internal YahooComponent Caption;

    /// <summary>The next box of the ring (itself for a plain check box).</summary>
    internal YahooCheckBox NextInGroup;

    /// <summary>The previous box of the ring.</summary>
    internal YahooCheckBox PreviousInGroup;

    public bool Checked;

    /// <summary>The mouse is down on it.</summary>
    internal bool Pressed;

    internal bool Enabled = true;

    /// <summary>The radio-button image (decoded for every box, as in the original).</summary>
    internal PixelImage RadioImage;

    public YahooCheckBox(string caption)
        : this(caption, null, false)
    {
    }

    public YahooCheckBox(string caption, YahooCheckBox? previous, bool isChecked)
        : this(new YahooLabel(caption), previous, isChecked)
    {
    }

    /// <summary>A box with <paramref name="caption"/>; with <paramref name="previous"/>, a radio button inserted after it in its ring.</summary>
    public YahooCheckBox(YahooComponent caption, YahooCheckBox? previous, bool isChecked)
    {
        NextInGroup = this;
        PreviousInGroup = this;
        RadioImage = ImageReader.GetImage(RadioImageData);

        if (previous is not null)
        {
            NextInGroup = previous.NextInGroup;
            PreviousInGroup = previous;
            previous.NextInGroup = this;
            NextInGroup.PreviousInGroup = this;
        }

        Indicator = new YahooRadioGroup(this);
        Caption = caption;
        Checked = isChecked;
        Add(Indicator, 18, 0, 0, 1, 1, 0, 0, 1, 0, 0, 0);
        Add(Caption, 17, 2, 2, 1, 1, 1, 0, 0, 2, 0, 0);
    }

    public override bool OnMouseDown(MouseEvent e)
    {
        if (Enabled)
        {
            Pressed = true;
            Indicator.Invalidate();
        }

        return true;
    }

    public override bool OnMouseUp(MouseEvent e)
    {
        int x = e.X, y = e.Y;

        if (Pressed)
        {
            Pressed = false;

            if (x >= 0 && y >= 0 && x < Width && y < Height && (!Checked || NextInGroup == this))
            {
                Click();
                DoEvent(new ActionEvent(this, Checked));
            }

            Indicator.Invalidate();
        }

        return true;
    }

    public bool IsChecked => Checked;

    public bool IsEnabled => Enabled;

    public override void Paint(YahooGraphics g)
    {
        base.Paint(g);

        if (!Enabled)
        {
            g.SetColor(GetBackColor());
            YahooButton.DrawHatch(g, Caption.GetWorldLeft(this), Caption.GetWorldTop(this), Caption.Width, Caption.Height);
        }
    }

    public void SetChecked(bool isChecked)
    {
        if (isChecked != Checked)
        {
            Click();
        }
    }

    public void SetEnabled(bool enabled)
    {
        Enabled = enabled;
        Invalidate();
    }

    public void Toggle()
    {
        Checked = !Checked;
        Invalidate();
    }

    /// <summary>Toggles, and if now checked unchecks the rest of the ring.</summary>
    public void Click()
    {
        Toggle();

        if (Checked)
        {
            for (var other = NextInGroup; other != this; other = other.NextInGroup)
            {
                if (other.Checked)
                {
                    other.Toggle();
                }
            }
        }

        Indicator.Invalidate();
    }
}
