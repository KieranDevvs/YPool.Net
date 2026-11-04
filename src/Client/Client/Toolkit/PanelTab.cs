using System;
using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary>Java <c>_cls28</c>: the tab of a <see cref="YahooPannel"/>, in 8-point text.</summary>
public class PanelTab : YahooComponent
{
    private readonly Font _font = new(DefaultFont.Name, FontStyle.Plain, 8);
    private readonly YahooPannel _panel;
    private int _width;
    private int _height;

    public PanelTab(YahooPannel panel)
        : base(true)
    {
        _panel = panel;
        Measure();
    }

    private void Measure()
    {
        var metrics = GetFontMetrics(_font);
        _width = Math.Max(metrics.StringWidth(_panel.Title), metrics.StringWidth("Audio Alert")) + 8;
        _height = metrics.Height;
    }

    public override int GetPreferredHeight()
    {
        _height = GetFontMetrics(_font).Height;
        return _height;
    }

    public override int GetPreferredWidth()
    {
        var metrics = GetFontMetrics(_font);
        _width = Math.Max(metrics.StringWidth(_panel.Title), metrics.StringWidth("Audio Alert")) + 8;

        return _width;
    }

    public override void Paint(YahooGraphics g)
    {
        PaintBackground(g);
        g.SetFont(_font);
        g.SetColor(_panel.TabColor);
        g.FillRoundRectangle(0, 0, _width, _height * 2, _height, _height);
        g.SetColor(_panel.TitleColor);
        g.DrawString(_panel.Title, 4, _height - GetFontMetrics(_font).Descent);
    }

    public override void Attach()
    {
        base.Attach();
        Measure();
    }
}
