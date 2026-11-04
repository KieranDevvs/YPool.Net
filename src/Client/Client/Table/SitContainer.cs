using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Table;

/// <summary>
/// A seat: the Sit button (while free) or the player's avatar (a click
/// changes our own: next, or previous with the right button), and the player's name (a click opens the player's
/// information). Without face icons only the picture and the name are shown.
/// </summary>
public class SitContainer : YahooControl
{
    public YahooButton SitButton;

    /// <summary>The player's name.</summary>
    public SeatNameLabel NameLabel;

    /// <summary>Card 0 the Sit button, card 1 the avatar.</summary>
    public YahooControl SitCard;

    /// <summary>The avatar.</summary>
    public YahooImage Image;

    private IGamesTable? _table;

    /// <summary>The seat.</summary>
    private readonly int _index;

    /// <param name="color">The name's colour.</param>
    /// <param name="pressedColor">Passed to the name label, which doesn't use it.</param>
    /// <param name="lineCount">Lines of the name label.</param>
    /// <param name="width">Width of the name label.</param>
    /// <param name="table">The table window.</param>
    /// <param name="index">The seat.</param>
    /// <param name="hasSitButton">With face icons on (<see cref="YPool.Client.Room.RoomApplet.NoFaceIcons"/>, which despite its name is
    /// true unless the page turns them off), show the Sit button / avatar card rather than just the avatar.</param>
    public SitContainer(RgbColor color, RgbColor pressedColor, int lineCount, int width, IGamesTable table, int index, bool hasSitButton)
    {
        SitCard = new YahooControl(2);
        _table = table;
        _index = index;
        SitButton = new YahooButton(table.Applet.LookupString(TextId.Sit));
        NameLabel = new SeatNameLabel(pressedColor, width, lineCount, table, index);
        NameLabel.SetForeColor(color);
        NameLabel.SetBackColor(table.BackColor);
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
        var x = e.X;
        var y = e.Y;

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

    /// <summary>The name label's second line.</summary>
    public void SetSecondLine(string text) => NameLabel.SetLine(1, text);

    /// <summary>The player's name (first line).</summary>
    public void SetText(string text) => NameLabel.SetLine(0, text);
}
