using System;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Table;

/// <summary>
/// Java <c>y.ycontrols._cls88</c>: the status message shown centred over the game area between games ("Click a
/// 'Sit' button to join the game."): a label in an octagon (or, framed, in a <see cref="RaisedFrame"/> box);
/// nothing at all while the text is empty. Clicks on it count as clicks on the bubble itself.
/// </summary>
public class StatusBubble : CenteredControl
{
    /// <summary>Java <c>f88</c>: the framed style's fill.</summary>
    private static readonly RgbColor FramedColor = new(0x94a7be);

    /// <summary>Java <c>a88</c>.</summary>
    private readonly YahooLabel _label;

    /// <summary>Java <c>e</c>: framed style (small margins, <see cref="RaisedFrame"/> look).</summary>
    private readonly bool _framed;

    public StatusBubble()
        : this(false)
    {
    }

    public StatusBubble(bool framed)
        : this("", framed)
    {
    }

    public StatusBubble(string text, bool framed)
    {
        _framed = false;
        var padded = new PaddedControl(framed ? 4 : 8, framed ? 4 : 8, framed ? 4 : 8, framed ? 4 : 8);
        Add(padded, 1, 1, 0, 0);
        SetTransparent(true);
        padded.SetTransparent(true);
        _label = new YahooLabel("", YahooLabel.AlignCenter);

        if (!framed)
        {
            _label.SetBackColor(GetBackColor());
        }
        else
        {
            SetBackColor(FramedColor);
        }

        padded.Add(_label, 1, 1, 0, 0, true);
        SetText(text);
        _framed = framed;
    }

    public override void Paint(YahooGraphics g)
    {
        if (!_label.GetFirstLine().Equals("", StringComparison.Ordinal))
        {
            if (_framed)
            {
                RaisedFrame.DrawRaisedFrame(g, FramedColor, 0, 0, GetWidth() - 1, GetHeight() - 1);
            }
            else
            {
                g.SetColor(GetBackColor());
                g.FillRectangle(1, 1, GetWidth() - 2, GetHeight() - 2);
                g.SetColor(GetForeColor());
                g.DrawOctagon(0, 0, GetWidth(), GetHeight(), 2);
            }

            base.Paint(g);
        }
    }

    public override bool ProcessEvent(UiEvent e)
    {
        e.Target = this;
        return false;
    }

    /// <summary>Java <c>Ro</c>: sets the message (re-measures if it changed).</summary>
    public void SetText(string text)
    {
        if (_label.SetCaption(text))
        {
            _label.InvalidateLayout();
        }
    }
}
