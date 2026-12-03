using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Room;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Table;

/// <summary>"brought to you by" over an 88x31 sponsor logo that links to a page.</summary>
public class YahooGameBrought : YahooControl
{
    /// <summary>The sponsor's page.</summary>
    private readonly string? _url;

    private readonly RoomApplet _applet;

    /// <summary>The logo.</summary>
    private readonly YahooImage _logo;

    public YahooGameBrought(RoomApplet applet, PixelImage? image, string? url)
    {
        _logo = new YahooImage(image, 88, 31);
        Add(_logo, 1, 1, 1, 0, 4, 4, 4, 4);
        var label = new YahooLabel(applet.LookupString(TextId.GameBroughtToYouBy), TextAlignment.Center);
        label.SetFont(0, 0, 10);
        Add(label, 1, 1, 0, 0);
        _url = url;
        _applet = applet;
    }

    /// <summary>The applet.</summary>
    public RoomApplet Applet => _applet;

    public override bool OnMouseDown(MouseEvent e)
    {
        var x = e.X;
        var y = e.Y;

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
