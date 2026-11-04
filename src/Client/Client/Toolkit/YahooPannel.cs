using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary><c>y.controls.YahooPannel</c>: a component under a small rounded tab with a title.</summary>
public class YahooPannel : YahooControl
{
    /// <summary>Java <c>yp_a</c>: tab colour.</summary>
    public RgbColor TabColor;

    /// <summary>Java <c>yp_b</c>: title colour.</summary>
    public RgbColor TitleColor;

    /// <summary>Java <c>yp_c</c>.</summary>
    public string Title;

    public YahooPannel(string title, YahooComponent content, RgbColor tabColor, RgbColor titleColor)
    {
        Title = title;
        TabColor = tabColor;
        TitleColor = titleColor;
        Add(new PanelTab(this), 17, 0, 0, 1, 1, 0, 0, 0, 0, 0, 0);
        Add(content, 1, 1, 0, 1, true);
    }
}
