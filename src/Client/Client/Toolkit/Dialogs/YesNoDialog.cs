using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit.Dialogs;

/// <summary><c>y.dialogs.YesNoDialog</c>: a question with two buttons; closes after either.</summary>
public class YesNoDialog : YahooDialog
{
    private readonly YahooButton _yes;
    private readonly YahooButton _no;
    private readonly IYesNoHandler _handler;

    /// <summary>Java <c>ynd_e</c>: the caller's data.</summary>
    public object? Tag { get; }

    public YesNoDialog(string yes, string no, YahooControl owner, string question, IYesNoHandler handler, object? tag)
        : base(owner)
    {
        _handler = handler;
        Tag = tag;

        Add(new YahooLabel(question), 10, 2, 0, 1, 1, 0, 0, 16, 0, 0, 0);
        var buttons = new YahooControl(1);
        Add(buttons, 10, 0, 0, 1, 1, 0, 1, 0, 0, 16, 0);
        _yes = new YahooButton(yes);
        buttons.Add(_yes, 0, 0, 2);
        _no = new YahooButton(no);
        buttons.Add(_no, 1, 0, 2);

        Show();
    }

    public YesNoDialog(IStringLookup strings, YahooControl owner, string question, IYesNoHandler handler, object? tag = null)
        : this(strings.LookupString(0x66500041), strings.LookupString(0x66500042), owner, question, handler, tag)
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
