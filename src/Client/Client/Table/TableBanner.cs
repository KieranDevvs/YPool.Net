using YPool.Client.Drawing;
using YPool.Client.Toolkit;

namespace YPool.Client.Table;

/// <summary>
/// The strip over the top of a pool table window: the Yahoo! Games Pool banner, at its top left, as in the
/// original. An absolutely placed component at (0, 0) as wide as the window content; the banner is drawn over the
/// window's background (its own is transparent).
/// </summary>
public class TableBanner : YahooComponent
{
    /// <summary>The banner image (394 by 64).</summary>
    public static PixelImage Image { get; } = ImageAssets.Load("Pool/banner");

    /// <summary>The window content (the strip is as wide as it wants to be).</summary>
    private readonly YahooComponent _content;

    private readonly int _height;

    /// <param name="content">The window content the strip is laid over.</param>
    /// <param name="height">The strip's height.</param>
    public TableBanner(YahooComponent content, int height)
    {
        _content = content;
        _height = height;
    }

    public override int GetPreferredWidth() => _content.GetPreferredWidth();

    public override int GetPreferredHeight() => _height;

    public override void Layout()
    {
        Width = GetPreferredWidth();
        Height = GetPreferredHeight();
        Left = 0;
        Top = 0;
    }

    public override void Paint(YahooGraphics g) => g.DrawImage(Image, 0, 0);
}
