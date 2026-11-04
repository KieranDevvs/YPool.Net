using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Table;

/// <summary>
/// The opponent (or partner) whose turn it is left a rated timed game:
/// force them to forfeit, cancel (or save) the game, or wait. Shown at once.
/// </summary>
public class ForceForfeitDialog : YahooDialog
{
    public YahooButton ForceForfeitButton;

    /// <summary>The save button (only if the game can be saved).</summary>
    public YahooButton? SaveButton;

    public YahooButton CancelButton;

    public YahooButton WaitButton;

    public IGamesTable? Table;

    public YahooLabel PlayerAbandonedLabel;

    public YahooLabel WaitForLabel;

    public YahooLabel ForceForfeitLabel;

    /// <summary>The seat that left.</summary>
    public int CurrentTurn;

    /// <param name="table">The table window.</param>
    /// <param name="text">"your opponent" / "your partner".</param>
    /// <param name="currentTurn">The seat that left.</param>
    public ForceForfeitDialog(IGamesTable table, string text, int currentTurn)
        : base(table.GetTableControlContainer())
    {
        var applet = table.Applet;
        ForceForfeitButton = new YahooButton(applet.LookupString(0x66500136));
        CancelButton = new YahooButton(applet.LookupString(0x6650012f));
        WaitButton = new YahooButton(applet.LookupString(0x66500131));

        Table = table;
        CurrentTurn = currentTurn;

        PlayerAbandonedLabel = new YahooLabel($"{applet.LookupString(0x66500c5b)}{text}{applet.LookupString(0x66500133)}");
        Add(PlayerAbandonedLabel, 2, 1, 0, 0);

        var label = new YahooLabel(applet.LookupString(0x66500130), TextAlignment.Right);
        Add(label, 12, 2, 1, 1, 1, 0, 1);
        ForceForfeitLabel = new YahooLabel($"{applet.LookupString(0x6650012c)}{text}{applet.LookupString(0x66500129)}");
        Add(ForceForfeitLabel, 18, 2, 2, 1, 1, 1, 1);

        label = new YahooLabel(applet.LookupString(0x6650012e), TextAlignment.Right);
        Add(label, 12, 2, 1, 1, 1, 0, 2);
        label = new YahooLabel(applet.LookupString(0x66500134));
        Add(label, 18, 1, 2, 1, 1, 1, 2);

        if (table.CanSave())
        {
            label = new YahooLabel(applet.LookupString(0x66500135), TextAlignment.Right);
            Add(label, 12, 2, 1, 1, 1, 0, 3);
            label = new YahooLabel(applet.LookupString(0x66500132));
            Add(label, 18, 1, 2, 1, 1, 1, 3);
        }

        label = new YahooLabel(applet.LookupString(0x66500137), TextAlignment.Right);
        Add(label, 12, 2, 1, 1, 1, 0, 4);
        WaitForLabel = new YahooLabel($"{applet.LookupString(0x6650012b)}{text}{applet.LookupString(0x6650012a)}");
        Add(WaitForLabel, 18, 1, 2, 1, 1, 1, 4);
        var buttons = new YahooControl(1);
        Add(buttons, 3, 1, 0, 5);
        buttons.Add(ForceForfeitButton, 0, 0, 2);
        buttons.Add(CancelButton, 1, 0, 2);
        var column = 1;

        if (table.CanSave())
        {
            SaveButton = new YahooButton(applet.LookupString(0x6650012d));
            buttons.Add(SaveButton, ++column, 0, 2);
        }

        buttons.Add(WaitButton, ++column, 0, 2);
        Show();
    }

    public override void Close()
    {
        Table = null;
        base.Close();
    }

    public override bool OnActionEvent(ActionEvent e)
    {
        if (e.Target == ForceForfeitButton)
        {
            Table!.Resign(CurrentTurn);
        }
        else if (e.Target == CancelButton)
        {
            Table!.Send('X', 1, 0);
        }
        else if (e.Target == SaveButton && SaveButton is not null)
        {
            Table!.Send('X', 1, 1);
        }
        else if (e.Target != WaitButton)
        {
            return false;
        }

        Close();

        return true;
    }
}
