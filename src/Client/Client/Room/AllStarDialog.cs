using YPool.Client.Core.Text;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Room;

/// <summary>
/// "this is for All-Star members only" with Cancel and Learn More (which opens
/// the <c>allstar_order_url</c> page). Shown at once.
/// </summary>
public class AllStarDialog : YahooDialog
{
    private readonly string? _allStarOrderUrl;

    public AllStarDialog(RoomApplet applet, YahooControl owner, string message)
        : base(owner, "")
    {
        CancelButton = new YahooButton(applet.LookupString(TextId.AllStarCancel));
        LearnMoreButton = new YahooButton(applet.LookupString(TextId.AllStarLearnMore));
        MessageLabel = new YahooLabel(message);
        _allStarOrderUrl = applet.GetParameter("allstar_order_url");

        Add(MessageLabel, 10, 2, 2, 2, 1, 0, 0);
        var buttons = new YahooControl(1);
        Add(buttons, 10, 0, 0, 2, 1, 0, 1);
        buttons.Add(CancelButton, 0, 0, 2);
        buttons.Add(LearnMoreButton, 1, 0, 2);

        Show();
    }

    public YahooLabel MessageLabel { get; }

    public YahooButton CancelButton { get; }

    public YahooButton LearnMoreButton { get; }

    public override bool OnActionEvent(ActionEvent e)
    {
        if (e.Target == CancelButton)
        {
            Close();
            return true;
        }

        if (e.Target == LearnMoreButton)
        {
            // The original opened the URL in a new browser window, resolved against the page; a missing parameter
            // opened nothing.
            if (_allStarOrderUrl is not null)
            {
                ClientPlatform.OpenUrl?.Invoke(_allStarOrderUrl);
            }

            Close();

            return true;
        }

        return false;
    }
}
