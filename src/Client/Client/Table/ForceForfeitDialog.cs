using YPool.Client.Core.Text;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Table;

/// <summary>
/// The opponent has kept us waiting for so long that we may end the game without them: they forfeit it (where the table allows that),
/// or it is cancelled, or we wait on. Shown at once.
/// </summary>
public class ForceForfeitDialog : YahooDialog
{
    /// <summary>Makes the opponent forfeit (null at a table without forfeits).</summary>
    public YahooButton? ForceForfeitButton;

    public YahooButton CancelButton;

    public YahooButton WaitButton;

    private readonly IGamesTable _table;

    public YahooLabel PlayerAbandonedLabel;

    public YahooLabel WaitForLabel;

    /// <param name="table">The table window.</param>
    /// <param name="name">The opponent's name.</param>
    /// <param name="isAway">They aren't in their seat (otherwise they are, but don't move).</param>
    public ForceForfeitDialog(IGamesTable table, string name, bool isAway)
        : base(table.GetTableControlContainer(), table.TitleOf(""))
    {
        var applet = table.Applet;
        CancelButton = new YahooButton(applet.LookupString(TextId.CancelGame));
        WaitButton = new YahooButton(applet.LookupString(TextId.Wait));
        _table = table;

        PlayerAbandonedLabel = new YahooLabel(!isAway ? applet.UiText("opponent_slow", "{0} hasn't moved for three minutes.", name)
            : table.State.Settings.Rated ? applet.UiText("opponent_abandoned", "Your opponent has abandoned an unfinished rated game:")
            : applet.UiText("opponent_away", "{0} has left the game.", name));
        Add(PlayerAbandonedLabel, 2, 1, 0, 0);

        YahooLabel label;

        if (table.State.Settings.Forfeits)
        {
            ForceForfeitButton = new YahooButton(applet.LookupString(TextId.ForceForfeit));
            label = new YahooLabel(applet.LookupString(TextId.ForceForfeitLabel), TextAlignment.Right);
            Add(label, 12, 2, 1, 1, 1, 0, 1);
            label = new YahooLabel(applet.UiText("force_opponent", "Force your opponent to\nresign the game."));
            Add(label, 18, 2, 2, 1, 1, 1, 1);
        }

        label = new YahooLabel(applet.LookupString(TextId.CancelGameLabel), TextAlignment.Right);
        Add(label, 12, 2, 1, 1, 1, 0, 2);
        label = new YahooLabel(applet.LookupString(TextId.CancelGameDescription));
        Add(label, 18, 1, 2, 1, 1, 1, 2);

        label = new YahooLabel(applet.LookupString(TextId.WaitLabel), TextAlignment.Right);
        Add(label, 12, 2, 1, 1, 1, 0, 4);
        WaitForLabel = new YahooLabel(isAway ? applet.UiText("wait_for_opponent", "Wait for your opponent to return.")
            : applet.UiText("wait_for_move", "Wait for {0} to move.", name));
        Add(WaitForLabel, 18, 1, 2, 1, 1, 1, 4);
        var buttons = new YahooControl(1);
        Add(buttons, 3, 1, 0, 5);
        var column = 0;

        if (ForceForfeitButton is not null)
        {
            buttons.Add(ForceForfeitButton, column++, 0, 2);
        }

        buttons.Add(CancelButton, column++, 0, 2);
        buttons.Add(WaitButton, column, 0, 2);
        Show();
    }

    public override bool OnActionEvent(ActionEvent e)
    {
        if (e.Target == ForceForfeitButton && ForceForfeitButton is not null)
        {
            _table.EndAlone(forfeit: true);
        }
        else if (e.Target == CancelButton)
        {
            _table.EndAlone(forfeit: false);
        }
        else if (e.Target != WaitButton)
        {
            return false;
        }

        Close();

        return true;
    }
}
