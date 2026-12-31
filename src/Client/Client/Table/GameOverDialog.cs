using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Room;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Table;

/// <summary>
/// "Game Over" with the result (a component the table made), an optional
/// sponsor logo (<see cref="YahooGameBrought"/>) and OK. Shown at once.
/// </summary>
public class GameOverDialog : YahooDialog
{
    private readonly YahooButton _okButton;

    private readonly RoomApplet _applet;

    /// <param name="owner">What it is shown over.</param>
    /// <param name="applet">The room.</param>
    /// <param name="result">Who won.</param>
    /// <param name="image">The sponsor's logo, if there is one.</param>
    /// <param name="url">Where a click on it goes.</param>
    /// <param name="title">Its title, if not "Game Over".</param>
    public GameOverDialog(YahooControl owner, RoomApplet applet, YahooComponent result, PixelImage? image, string? url, string? title = null)
        : base(owner, title ?? applet.LookupString(TextId.GameOverTitle))
    {
        _okButton = new YahooButton(applet.LookupString(TextId.GameOverOk));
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

    /// <summary>The applet.</summary>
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
