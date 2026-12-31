using YPool.Client.Core.Text;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Room;

/// <summary>
/// "X has invited you to table #n": Accept goes to the table, or at the table says that we may sit; Decline, or the window's close
/// button, declines with the optional reason; a check box declines all invitations. The room closes it once the invitation no longer
/// counts, which declines nothing.
/// </summary>
public class InvitedFrame : YahooFrame
{
    private readonly RoomApplet _applet;

    private bool _isAnswered;

    public InvitedFrame(RoomTable table, Id id, RoomApplet applet)
        : base(applet.LookupString(TextId.InvitedTitle), true, applet.Processor)
    {
        ReasonTextBox = new YahooTextBox(applet.TimerHandler, 240);
        AcceptButton = new YahooButton(applet.LookupString(TextId.AcceptInvitation));
        DeclineAllCheckBox = new YahooCheckBox(applet.LookupString(TextId.DeclineAllInvitations));

        Table = table;
        _applet = applet;

        var container = Container!;
        var options = table.OptionsText.Length > 0 ? $"{applet.LookupString(TextId.InvitationGameOptions)}{table.OptionsText}" : "";
        var who = id.RatingText == "" ? id.Caption : $"{id.Caption}({id.RatingText})";
        container.Add(new YahooLabel(table.Window is not null
            ? $"{applet.LookupString(TextId.TableColumn)} {table.Number}: {applet.UiText("invited_to_sit", "{0} has invited you to take a seat.", id.Caption)}"
            : $"{applet.UiText("invited_to_table", "{0} has invited you to table #{1}.", who, $"{table.Number}")}{options}{applet.LookupString(TextId.WouldYouLikeToJoin)}"),
            2, 1, 0, 0);
        container.Add(new YahooLabel(applet.LookupString(TextId.InvitationReason), TextAlignment.Right), 1, 1, 0, 2);
        container.Add(new YahooLabel(applet.LookupString(TextId.InvitationReasonOptional)), 17, 0, 0, 1, 1, 1, 3);
        container.Add(ReasonTextBox, 10, 2, 0, 1, 1, 1, 2, 0, 0, 0, 8);
        container.Add(DeclineAllCheckBox, 17, 0, 0, 1, 1, 1, 4, 6, 0, 6, 0);

        var buttons = new YahooControl(1);
        container.Add(buttons, 2, 1, 0, 5);
        buttons.Add(AcceptButton, 0, 0, 2);
        DeclineButton = new YahooButton(applet.LookupString(TextId.DeclineInvitation));
        SetDefaultAction(DeclineButton);
        buttons.Add(DeclineButton, 1, 0, 2);

        Pack();
        SetVisible(true);
    }

    /// <summary>The table we are invited to.</summary>
    public RoomTable Table { get; }

    public YahooButton AcceptButton { get; }

    public YahooButton DeclineButton { get; }

    public YahooCheckBox DeclineAllCheckBox { get; }

    /// <summary>The decline reason.</summary>
    public YahooTextBox ReasonTextBox { get; }

    public override bool Action(ActionEvent e)
    {
        if (e.Target == AcceptButton)
        {
            _applet.AnsweredInvitations.Add(Table);
            _applet.AcceptInvite(Table.Number);
            Withdraw();

            return true;
        }

        if (e.Target == DeclineAllCheckBox)
        {
            _applet.DeclineAllInvites(DeclineAllCheckBox.IsChecked);
            _applet.DeclineAllInvitesCheckBox.SetChecked(DeclineAllCheckBox.IsChecked);

            return true;
        }

        return false;
    }

    /// <summary>Closes without an answer: there has been one, or none is asked for any more.</summary>
    internal void Withdraw()
    {
        _isAnswered = true;
        Close();
    }

    /// <summary>Declining (Decline button or the window's close button), unless there is nothing left to answer.</summary>
    protected override void Close()
    {
        if (!_isAnswered)
        {
            _isAnswered = true;
            var reason = TextTrimming.Trim(ReasonTextBox.GetText());
            _applet.AnsweredInvitations.Add(Table);
            _applet.DeclineInvite(Table.Number, reason == "" ? "None" : reason);
        }

        _applet.OnInvitationClosed(this);
        base.Close();
    }
}
