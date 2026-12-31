using YPool.Client.Core.Text;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Table;

/// <summary>"Do you really want to forfeit this game?", with the other way to end it: asking the opponent to cancel.</summary>
public sealed class ResignDialog : YesNoDialog
{
    private readonly IGamesTable _table;

    public ResignDialog(IGamesTable table, YahooControl owner, string question)
        : base(table.Applet, owner, question, table, title: table.TitleOf(""))
    {
        _table = table;

        if (table.MayAsk(TableCommandKind.AskToCancel))
        {
            CancelButton = new YahooButton(table.Applet.LookupString(TextId.CancelGame));
            Buttons.Add(CancelButton, 2, 0, 2);
            InvalidateLayout();
        }
    }

    /// <summary>Asks the opponent to cancel the game (null where that can't be asked).</summary>
    public YahooButton? CancelButton { get; }

    /// <summary>There is news of the table: the opponent may have been asked already.</summary>
    internal void Follow()
    {
        if (CancelButton is not null)
        {
            _table.Offer(CancelButton, TableCommandKind.AskToCancel);
        }
    }

    public override bool OnActionEvent(ActionEvent e)
    {
        if (e.Target != CancelButton || CancelButton is null)
        {
            return base.OnActionEvent(e);
        }

        _table.HandleNo(this);
        Close();
        _table.RequestCancel(toLeave: false);

        return true;
    }
}
