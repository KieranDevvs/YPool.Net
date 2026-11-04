using YPool.Client.Core.Text;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Table;

/// <summary>
/// Asked when a seated player tries to leave a game in progress: quit and
/// forfeit, quit and ask to cancel (or save) the game, or stay. Shown at once.
/// </summary>
public class AbortGameDialog : YahooDialog
{
    public YahooButton QuitAndForfeitButton;

    /// <summary>The quit-and-save button (only if the game can be saved).</summary>
    public YahooButton? QuitAndSaveButton;

    public YahooButton QuitAndCancelButton;

    public YahooButton NeverMindButton;

    private IGamesTable? _table;

    public AbortGameDialog(IGamesTable table)
        : base(table.GetTableControlContainer(), table.Applet.LookupString(TextId.QuitConfirmationTitle))
    {
        var applet = table.Applet;
        NeverMindButton = new YahooButton(applet.LookupString(TextId.NeverMind));
        QuitAndForfeitButton = new YahooButton(applet.LookupString(TextId.QuitAndForfeit));
        QuitAndCancelButton = new YahooButton(applet.LookupString(TextId.QuitAndCancel));
        _table = table;

        Add(new YahooLabel(applet.LookupString(TextId.QuittingUnfinishedRatedGame)), 2, 1, 0, 0);
        Add(new YahooLabel(applet.LookupString(TextId.QuitAndForfeitLabel), TextAlignment.Right), 12, 2, 1, 1, 1, 0, 1);
        Add(new YahooLabel(applet.LookupString(TextId.QuitAndForfeitDescription)), 18, 2, 2, 1, 1, 1, 1);
        Add(new YahooLabel(applet.LookupString(TextId.QuitAndCancelLabel), TextAlignment.Right), 12, 2, 1, 1, 1, 0, 2);
        Add(new YahooLabel(applet.LookupString(TextId.QuitAndCancelDescription)), 18, 1, 2, 1, 1, 1, 2);

        if (table.CanSave())
        {
            Add(new YahooLabel(applet.LookupString(TextId.QuitAndSaveLabel), TextAlignment.Right), 12, 2, 1, 1, 1, 0, 3);
            Add(new YahooLabel(applet.LookupString(TextId.QuitAndSaveDescription)), 18, 1, 2, 1, 1, 1, 3);
        }

        var buttons = new YahooControl(1);
        Add(buttons, 3, 1, 0, 4);
        buttons.Add(QuitAndForfeitButton, 0, 0, 2);
        buttons.Add(QuitAndCancelButton, 1, 0, 2);
        var column = 1;

        if (table.CanSave())
        {
            QuitAndSaveButton = new YahooButton(applet.LookupString(TextId.QuitAndSave));
            buttons.Add(QuitAndSaveButton, ++column, 0, 2);
        }

        buttons.Add(NeverMindButton, ++column, 0, 2);
        Show();
    }

    public override void Close()
    {
        _table = null;
        base.Close();
    }

    public override bool OnActionEvent(ActionEvent e)
    {
        if (e.Target == QuitAndForfeitButton)
        {
            _table!.Resign();
            _table.Hide();
            Close();
        }
        else if (e.Target == QuitAndCancelButton)
        {
            _table!.Send('!', 0);
            Close();
        }
        else if (e.Target == QuitAndSaveButton && QuitAndSaveButton is not null)
        {
            _table!.Send('!', 1);
            Close();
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
