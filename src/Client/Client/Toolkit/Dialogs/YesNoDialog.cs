using YPool.Client.Core.Text;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit.Dialogs;

/// <summary>A question with two buttons; closes after either.</summary>
public class YesNoDialog : YahooDialog
{
    private readonly YahooButton _yes;
    private readonly YahooButton _no;
    private readonly IYesNoHandler _handler;

    /// <summary>The caller's data.</summary>
    public object? Tag { get; }

    /// <summary>The row of buttons.</summary>
    protected YahooControl Buttons { get; }

    public YesNoDialog(string yes, string no, YahooControl owner, string question, IYesNoHandler handler, object? tag, string title = "")
        : base(owner, title)
    {
        _handler = handler;
        Tag = tag;

        Add(new YahooLabel(question), 10, 2, 0, 1, 1, 0, 0, 16, 0, 0, 0);
        Buttons = new YahooControl(1);
        Add(Buttons, 10, 0, 0, 1, 1, 0, 1, 0, 0, 16, 0);
        _yes = new YahooButton(yes);
        Buttons.Add(_yes, 0, 0, 2);
        _no = new YahooButton(no);
        Buttons.Add(_no, 1, 0, 2);

        Show();
    }

    public YesNoDialog(IStringLookup strings, YahooControl owner, string question, IYesNoHandler handler, object? tag = null, string title = "")
        : this(strings.LookupString(TextId.Yes), strings.LookupString(TextId.No), owner, question, handler, tag, title)
    {
    }

    public override bool OnActionEvent(ActionEvent e)
    {
        var argument = e.Argument;

        if (e.Target == _yes)
        {
            _handler.HandleYes(this);
        }
        else if (e.Target == _no)
        {
            _handler.HandleNo(this);
        }
        else
        {
            return base.OnActionEvent(e);
        }

        Close();

        return true;
    }
}
