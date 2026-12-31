using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Room;

/// <summary>
/// The room's Options dialog: Messenger link, invitations, profanity filter,
/// the extra options (small windows) and the avatar chooser. The check boxes belong to the applet, which acts on
/// them; Done sends the chosen avatar.
/// </summary>
public class OptionsDialog : YahooDialog
{
    private readonly RoomApplet _applet;

    public OptionsDialog(YahooControl owner, RoomApplet applet)
        : base(owner, applet.LookupString(TextId.OptionsDialogTitle))
    {
        _applet = applet;
        DoneButton = new YahooButton(applet.LookupString(TextId.Done));
        Add(new YahooLabel("Yahoo! Messenger Preferences:"), 17, 0, 0, 2, 1, 0, 0);
        Add(applet.ShowLinkToYahooMessengerCheckBox, 17, 0, 0, 1, 1, 0, 1, 0, 10, 0, 0);

        if (applet.GetParameter("help_url") is not null)
        {
            Add(applet.HelpButton, 17, 0, 0, 1, 1, 1, 1);
        }

        var separator = new YahooComponent(1, 1);
        separator.SetBackColor(new RgbColor(0x666666));
        Add(separator, 2, 1, 0, 2, false, 3, 10, 3, 10);
        var row = 2;

        if (applet.GetParameter("yourastar") is not null && applet.GetParameter("league_id") == "yahoo")
        {
            Add(applet.ShowAllStarMemberShipCheckBox, 17, 0, 0, 1, 1, 0, ++row);
        }

        Add(applet.DeclineAllInvitesCheckBox, 17, 0, 0, 1, 1, 0, ++row);

        var profanity = new YahooControl();
        profanity.Add(new YahooLabel(applet.LookupString(TextId.ProfanityFilter)), 3, 1, 0, 0, true);
        profanity.Add(applet.ProfanityNoneCheckBox, 1, 1, 0, 1);
        profanity.Add(applet.ProfanityWeakCheckBox, 1, 1, 1, 1);
        profanity.Add(applet.ProfanityStrongCheckBox, 1, 1, 2, 1);
        Add(profanity, 17, 0, 0, 1, 1, 0, ++row);

        Add(applet.ExtraOptions, 18, 0, 0, 1, 1, 0, ++row);
        Add(applet.UnusedPanel, 17, 1, 1, 2, 1, 0, ++row);

        var avatars = new YahooControl();
        Add(avatars, 1, row - 3, 1, 3);
        avatars.Add(new YahooLabel(applet.LookupString(TextId.Avatars)), 17, 0, 0, 1, 1, 0, 0);
        avatars.Add(applet.AvatarList, 17, 2, 0, 1, 1, 0, 1);

        Add(DoneButton, 2, 1, 0, ++row);
    }

    public YahooButton DoneButton { get; }

    public override bool OnActionEvent(ActionEvent e)
    {
        if (e.Target == DoneButton)
        {
            Recentre();
            Close();
            _applet.ChangeAvatar(_applet.AvatarList.CurrentAvatar);

            return true;
        }

        return false;
    }
}
