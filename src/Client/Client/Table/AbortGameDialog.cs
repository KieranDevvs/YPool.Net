using System;
using YPool.Client.Core.Text;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Table;

/// <summary>
/// Asked when a player tries to leave a rated game of theirs: quit and
/// forfeit, quit and ask to cancel the game, or stay. Shown at once.
/// </summary>
public class AbortGameDialog : YahooDialog
{
    public YahooButton QuitAndForfeitButton;

    public YahooButton QuitAndCancelButton;

    public YahooButton NeverMindButton;

    private readonly IGamesTable _table;
    private readonly Action _leave;

    /// <param name="table">The table window.</param>
    /// <param name="leave">What the player was about to do: done once they have forfeited.</param>
    public AbortGameDialog(IGamesTable table, Action leave)
        : base(table.GetTableControlContainer(), table.TitleOf(table.Applet.LookupString(TextId.QuitConfirmationTitle)))
    {
        var applet = table.Applet;
        NeverMindButton = new YahooButton(applet.LookupString(TextId.NeverMind));
        QuitAndForfeitButton = new YahooButton(applet.LookupString(TextId.QuitAndForfeit));
        QuitAndCancelButton = new YahooButton(applet.LookupString(TextId.QuitAndCancel));
        _table = table;
        _leave = leave;

        Add(new YahooLabel(applet.LookupString(TextId.QuittingUnfinishedRatedGame)), 2, 1, 0, 0);
        Add(new YahooLabel(applet.LookupString(TextId.QuitAndForfeitLabel), TextAlignment.Right), 12, 2, 1, 1, 1, 0, 1);
        Add(new YahooLabel(applet.LookupString(TextId.QuitAndForfeitDescription)), 18, 2, 2, 1, 1, 1, 1);
        Add(new YahooLabel(applet.LookupString(TextId.QuitAndCancelLabel), TextAlignment.Right), 12, 2, 1, 1, 1, 0, 2);
        Add(new YahooLabel(applet.LookupString(TextId.QuitAndCancelDescription)), 18, 1, 2, 1, 1, 1, 2);

        var buttons = new YahooControl(1);
        Add(buttons, 3, 1, 0, 4);
        buttons.Add(QuitAndForfeitButton, 0, 0, 2);
        buttons.Add(QuitAndCancelButton, 1, 0, 2);
        buttons.Add(NeverMindButton, 2, 0, 2);
        Follow();
        Show();
    }

    /// <summary>There is news of the table: the opponent may be asked to cancel, or may have refused already.</summary>
    internal void Follow() => _table.Offer(QuitAndCancelButton, TableCommandKind.AskToCancel);

    public override bool OnActionEvent(ActionEvent e)
    {
        if (e.Target == QuitAndForfeitButton)
        {
            Close();
            _table.Resign();
            _leave();
        }
        else if (e.Target == QuitAndCancelButton)
        {
            Close();
            _table.RequestCancel(toLeave: true);
        }
        else if (e.Target == NeverMindButton)
        {
            Close();
        }
        else
        {
            return false;
        }

        return true;
    }
}
