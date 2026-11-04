using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Room;

/// <summary>
/// <c>y.ycontrols.TableLabelDialog</c>: the generic new-table dialog (a description and two buttons), for games
/// without their own options dialog.
/// </summary>
public class TableLabelDialog : YahooDialog
{
    /// <summary>Java <c>tld_a</c>.</summary>
    private readonly TableCreator _creator;

    /// <summary>Java <c>tld_b</c>.</summary>
    private readonly TableDescription _description;

    /// <summary>Java <c>tld_c</c>.</summary>
    private readonly YahooButton _okButton;

    /// <summary>Java <c>tld_d</c>.</summary>
    private readonly YahooButton _cancelButton;

    public TableLabelDialog(TableCreator creator, YahooControl owner)
        : base(owner, creator.GetApplet().LookupString(0x66501762))
    {
        _creator = creator;
        _description = new TableDescription(creator.Applet!.GetTimerHandler(), creator.GetApplet());
        Add(_description, 1, 1, 0, 0);

        var buttons = new YahooControl(1);
        Add(buttons, 1, 1, 0, 1);
        _okButton = new YahooButton(creator.GetApplet().LookupString(0x66501763));
        buttons.Add(_okButton, 0, 0, 2);
        _cancelButton = new YahooButton(creator.GetApplet().LookupString(0x66501761));
        buttons.Add(_cancelButton, 1, 0, 2);

        Show();
    }

    public override bool OnActionEvent(ActionEvent e)
    {
        if (e.Target == _okButton)
        {
            _description.AddTo(_creator);
            _creator.MakeTable();
            Close();

            return true;
        }

        if (e.Target == _cancelButton)
        {
            _creator.Cancel();
            return true;
        }

        return false;
    }
}
