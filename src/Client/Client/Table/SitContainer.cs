using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Table;

/// <summary>
/// Java <c>y.ycontrols.SitContainer</c>: a seat: the Sit button (while free) or the player's avatar (a click
/// changes our own: next, or previous with the right button), and the player's name (a click opens the player's
/// information). Without face icons only the picture and the name are shown.
/// </summary>
public class SitContainer : YahooControl
{
    /// <summary>Java <c>btnSit</c>.</summary>
    public YahooButton SitButton;

    /// <summary>Java <c>sc_b</c>: the player's name.</summary>
    public SeatNameLabel NameLabel;

    /// <summary>Java <c>sc_c</c>: card 0 the Sit button, card 1 the avatar.</summary>
    public YahooControl SitCard;

    /// <summary>Java <c>image</c>: the avatar.</summary>
    public YahooImage Image;

    /// <summary>Java <c>table</c>.</summary>
    private IGamesTable? _table;

    /// <summary>Java <c>index</c>: the seat.</summary>
    private readonly int _index;

    /// <param name="color">The name's colour.</param>
    /// <param name="pressedColor">Passed to the name label, which doesn't use it.</param>
    /// <param name="lineCount">Lines of the name label (Java <c>Qz</c>).</param>
    /// <param name="width">Width of the name label (Java <c>Rz</c>).</param>
    /// <param name="table">The table window.</param>
    /// <param name="index">The seat.</param>
    /// <param name="hasSitButton">Java <c>Mz()</c>: with face icons on (Java <c>nofaceicons</c>, which is true unless the
    /// page turns them off), show the Sit button / avatar card rather than just the avatar.</param>
    public SitContainer(RgbColor color, RgbColor pressedColor, int lineCount, int width, IGamesTable table, int index, bool hasSitButton)
    {
        SitCard = new YahooControl(2);
        _table = table;
        _index = index;
        SitButton = new YahooButton(table.Applet.LookupString(0x66500017));
        NameLabel = new SeatNameLabel(pressedColor, width, lineCount, table, index);
        NameLabel.SetForeColor(color);
        NameLabel.SetBackColor(table.GetBackColor());
        Image = new YahooImage(null, table.GetAvatarWidth(index), table.GetAvatarHeight(index));

        if (table.Applet.NoFaceIcons)
        {
            if (hasSitButton)
            {
                Add(SitCard, 1, 1, 0, 0);
                SitCard.Add(SitButton, 0);
                SitCard.Add(Image, 1);
            }
            else
            {
                Add(Image, 1, 1, 0, 0);
            }
        }

        Add(NameLabel, 1, 1, 1, 0);
    }

    public void Close() => _table = null;

    public override bool OnMouseDown(MouseEvent e)
    {
        int x = e.X, y = e.Y;

        if (e.Target == Image)
        {
            _table!.ChangeAvatar(_index, e.Modifiers == ModifierKeys.Meta);
            return true;
        }

        return base.OnMouseDown(e);
    }

    public override bool ProcessEvent(UiEvent e)
    {
        if (e is ActionEvent && e.Target == NameLabel)
        {
            _table!.HandleInformation(_index);
            return true;
        }

        return base.ProcessEvent(e);
    }

    /// <summary>Java <c>Pw</c>: the name label's second line.</summary>
    public void SetSecondLine(string text) => NameLabel.SetLine(1, text);

    /// <summary>Java <c>setText</c>: the player's name (first line).</summary>
    public void SetText(string text) => NameLabel.SetLine(0, text);
}
