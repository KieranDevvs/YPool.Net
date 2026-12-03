using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary>A component under a small rounded tab with a title.</summary>
public class YahooPannel : YahooControl
{
    /// <summary>Tab colour.</summary>
    public RgbColor TabColor;

    /// <summary>Title colour.</summary>
    public RgbColor TitleColor;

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
