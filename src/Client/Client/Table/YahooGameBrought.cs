using YPool.Client.Drawing;
using YPool.Client.Room;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Table;

/// <summary>Java <c>y.ycontrols.YahooGameBrought</c>: "brought to you by" over an 88x31 sponsor logo that links to a page.</summary>
public class YahooGameBrought : YahooControl
{
    /// <summary>Java <c>ygb_a</c>: the sponsor's page.</summary>
    private readonly string? _url;

    /// <summary>Java <c>ygb_b</c>.</summary>
    private readonly RoomApplet _applet;

    /// <summary>Java <c>ygb_c</c>: the logo.</summary>
    private readonly YahooImage _logo;

    public YahooGameBrought(RoomApplet applet, PixelImage? image, string? url)
    {
        _logo = new YahooImage(image, 88, 31);
        Add(_logo, 1, 1, 1, 0, 4, 4, 4, 4);
        var label = new YahooLabel(applet.LookupString(0x66500031), YahooLabel.AlignCenter);
        label.SetFont(0, 0, 10);
        Add(label, 1, 1, 0, 0);
        _url = url;
        _applet = applet;
    }

    /// <summary>The applet (Java <c>ygb_b</c>).</summary>
    public RoomApplet Applet => _applet;

    public override bool OnMouseDown(MouseEvent e)
    {
        int x = e.X, y = e.Y;

        if (e.Target == _logo)
        {
            if (_url is not null)
            {
                ClientPlatform.OpenUrl?.Invoke(_url);
            }

            return true;
        }

        return base.OnMouseDown(e);
    }
}
