using YPool.Client.Drawing;
using YPool.Client.Room;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Table;

/// <summary>
/// Java <c>y.ydialogs.GameOverDialog</c>: "Game Over" with the result (a component the table made), an optional
/// sponsor logo (<see cref="YahooGameBrought"/>) and OK. Shown at once.
/// </summary>
public class GameOverDialog : YahooDialog
{
    /// <summary>Java <c>god_a</c>.</summary>
    private readonly YahooButton _okButton;

    /// <summary>Java <c>god_b</c>.</summary>
    private readonly RoomApplet _applet;

    public GameOverDialog(YahooControl owner, RoomApplet applet, YahooComponent result, PixelImage? image, string? url)
        : base(owner, applet.LookupString(0x66500032))
    {
        _okButton = new YahooButton(applet.LookupString(0x66500140));
        _applet = applet;

        if (image is not null)
        {
            var brought = new YahooGameBrought(applet, image, url);
            Add(brought, 1, 1, 0, 1);
        }

        Add(result, 1, 1, 0, 0);
        Add(_okButton, 1, 1, 0, 2);
        Show();
    }

    /// <summary>The OK button.</summary>
    public YahooButton OkButton => _okButton;

    /// <summary>The applet (Java <c>god_b</c>).</summary>
    public RoomApplet Applet => _applet;

    public override bool OnActionEvent(ActionEvent e)
    {
        var argument = e.Argument;

        if (e.Target == _okButton)
        {
            Close();
            return true;
        }

        return base.OnActionEvent(e);
    }
}
