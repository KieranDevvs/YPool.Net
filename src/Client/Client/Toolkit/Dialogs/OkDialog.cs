using YPool.Client.Core.Text;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit.Dialogs;

/// <summary>A message with an OK button (shown at once).</summary>
public class OkDialog : YahooDialog
{
    private readonly YahooButton _ok;

    public OkDialog(YahooControl owner, string message, IStringLookup strings)
        : base(owner, strings.LookupString(TextId.AlertDialogTitle))
    {
        Add(new YahooLabel(message), 1, 1, 0, 0);
        Add(_ok = new YahooButton(strings.LookupString(TextId.AlertDialogOk)), 1, 1, 0, 1);
        Show();
    }

    public override bool OnActionEvent(ActionEvent e)
    {
        var argument = e.Argument;

        if (e.Target == _ok)
        {
            Close();
            return true;
        }

        return base.OnActionEvent(e);
    }
}
