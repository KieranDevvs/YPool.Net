using YPool.Client.Core.Text;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Room;

/// <summary>
/// "X has invited you to table #n": Accept joins the table; closing the frame
/// (Decline, or the window's close button) declines with the optional reason; a check box declines all invitations.
/// </summary>
public class InvitedFrame : YahooFrame
{
    private readonly RoomApplet _applet;

    /// <summary>The table number.</summary>
    private readonly int _table;

    /// <summary>Who invited us.</summary>
    private readonly string _inviter;

    public InvitedFrame(RoomTable table, Id id, RoomApplet applet)
        : base(applet.LookupString(TextId.InvitedTitle), true, applet.Processor)
    {
        ReasonTextBox = new YahooTextBox(applet.TimerHandler, 240);
        AcceptButton = new YahooButton(applet.LookupString(TextId.AcceptInvitation));
        DeclineAllCheckBox = new YahooCheckBox(applet.LookupString(TextId.DeclineAllInvitations));

        _table = table.Number;
        _inviter = id.Name;
        _applet = applet;

        var container = Container!;
        container.Add(new YahooLabel($"{id.Caption}"
            + $"{(id.RatingText == "" ? "" : $"({id.RatingText})")}"
            + $"{applet.LookupString(TextId.HasInvitedYouToTable)}"
            + $"{_table}"
            + "."
            + $"{(table.PropertiesText is not null ? $"{applet.LookupString(TextId.InvitationGameOptions)}{table.PropertiesText}" : "")}"
            + $"{applet.LookupString(TextId.WouldYouLikeToJoin)}"), 2, 1, 0, 0);
        container.Add(new YahooLabel(applet.LookupString(TextId.InvitationReason), TextAlignment.Right), 1, 1, 0, 2);
        container.Add(new YahooLabel(applet.LookupString(TextId.InvitationReasonOptional)), 17, 0, 0, 1, 1, 1, 3);
        container.Add(ReasonTextBox, 10, 2, 0, 1, 1, 1, 2, 0, 0, 0, 8);
        container.Add(DeclineAllCheckBox, 17, 0, 0, 1, 1, 1, 4, 6, 0, 6, 0);

        var buttons = new YahooControl(1);
        container.Add(buttons, 2, 1, 0, 5);
        buttons.Add(AcceptButton, 0, 0, 2);
        var decline = new YahooButton(applet.LookupString(TextId.DeclineInvitation));
        SetDefaultAction(decline);
        buttons.Add(decline, 1, 0, 2);

        Pack();
        SetVisible(true);
    }

    public YahooButton AcceptButton { get; }

    public YahooCheckBox DeclineAllCheckBox { get; }

    /// <summary>The decline reason.</summary>
    public YahooTextBox ReasonTextBox { get; }

    public override bool Action(ActionEvent e)
    {
        if (e.Target == AcceptButton)
        {
            _applet.JoinTable(_table);
            base.Close();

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

    /// <summary>Declining (Decline button or the window's close button).</summary>
    protected override void Close()
    {
        var reason = TextTrimming.Trim(ReasonTextBox.GetText());
        _applet.DeclineInvite(_inviter, reason == "" ? "None" : reason);
        base.Close();
    }
}
