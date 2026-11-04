using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Room;

/// <summary>
/// Java <c>y.ydialogs.AllStarDialog</c>: "this is for All-Star members only" with Cancel and Learn More (which opens
/// the <c>allstar_order_url</c> page). Shown at once.
/// </summary>
public class AllStarDialog : YahooDialog
{
    /// <summary>Java <c>allstar_order_url</c>.</summary>
    private readonly string? _allStarOrderUrl;

    public AllStarDialog(RoomApplet applet, YahooControl owner, string message)
        : base(owner, "")
    {
        CancelButton = new YahooButton(applet.LookupString(0x66501676));
        LearnMoreButton = new YahooButton(applet.LookupString(0x66501677));
        MessageLabel = new YahooLabel(message);
        _allStarOrderUrl = applet.GetParameter("allstar_order_url");

        Add(MessageLabel, 10, 2, 2, 2, 1, 0, 0);
        var buttons = new YahooControl(1);
        Add(buttons, 10, 0, 0, 2, 1, 0, 1);
        buttons.Add(CancelButton, 0, 0, 2);
        buttons.Add(LearnMoreButton, 1, 0, 2);

        Show();
    }

    /// <summary>Java <c>asd_a</c>.</summary>
    public YahooLabel MessageLabel { get; }

    /// <summary>Java <c>asd_b</c>.</summary>
    public YahooButton CancelButton { get; }

    /// <summary>Java <c>asd_c</c>.</summary>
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
            // Java showDocument(url, "_blank") resolves against the page; a missing parameter opened nothing.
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
