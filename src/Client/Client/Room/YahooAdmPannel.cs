using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Room;

/// <summary>
/// Java <c>y.ycontrols.YahooAdmPannel</c>: the room administration panel of an <see cref="InformationFrame"/>
/// (shown to administrators): kick, mute or ban the player for a chosen time, with a reason.
/// </summary>
public class YahooAdmPannel : YahooControl
{
    /// <summary>Java <c>yap_g</c>: the string ids of the durations.</summary>
    private static readonly int[] TimeCaptions = [0x6650162b, 0x66501630, 0x6650162c, 0x6650162d, 0x6650162f, 0x6650162a, 0x6650162e, 0x66501629];

    /// <summary>
    /// Java <c>time</c>: the durations in seconds. (Java quirk kept: "1 hour" is 6000 seconds, not 3600.)
    /// </summary>
    private static readonly int[] Time = [60, 300, 600, 900, 1800, 6000, 10800, 0x15180];

    private readonly RoomApplet _applet;

    /// <summary>Java <c>informationFrame</c>.</summary>
    private readonly InformationFrame _informationFrame;

    public YahooAdmPannel(RoomApplet applet, InformationFrame informationFrame)
    {
        TimeComboBox = new YahooComboBox(applet.GetTimerHandler());
        _applet = applet;
        _informationFrame = informationFrame;
        KickButton = new YahooButton(applet.LookupString(0x66501632));
        MuteButton = new YahooButton(applet.LookupString(0x66501633));
        BanButton = new YahooButton(applet.LookupString(0x66501631));
        ReasonTextBox = new YahooTextBox(applet.GetTimerHandler(), "", 100);

        foreach (var element in TimeCaptions)
        {
            TimeComboBox.AddItem(applet.LookupString(element));
        }

        var label = new YahooLabel(applet.LookupString(0x66501634));
        Add(label, 11, 0, 1, 1, 1, 0, 0);
        Add(KickButton, 17, 0, 0, 1, 1, 0, 1);
        Add(TimeComboBox, 17, 15, 3, 1, 1, 0, 2, 32, 0, 0, 0);
        var buttons = new YahooControl(1);
        buttons.Add(MuteButton, 0, 0, 0);
        buttons.Add(BanButton, 1, 0, 0);
        Add(buttons, 17, 0, 0, 1, 1, 0, 3);
        Add(ReasonTextBox, 17, 0, 0, 1, 1, 0, 4);
    }

    public YahooButton KickButton { get; }

    public YahooButton MuteButton { get; }

    public YahooButton BanButton { get; }

    public YahooComboBox TimeComboBox { get; }

    public YahooTextBox ReasonTextBox { get; }

    public override bool OnActionEvent(ActionEvent e)
    {
        string reason;

        if (e.Target == BanButton)
        {
            reason = TextTrimming.Trim(ReasonTextBox.GetText());
            _applet.Ban(_informationFrame.IdName, Time[TimeComboBox.GetItemIndex()], reason != "" ? reason : "none");
        }
        else if (e.Target == MuteButton)
        {
            reason = TextTrimming.Trim(ReasonTextBox.GetText());
            _applet.Mute(_informationFrame.IdName, Time[TimeComboBox.GetItemIndex()], reason != "" ? reason : "none");
        }
        else if (e.Target == KickButton)
        {
            reason = TextTrimming.Trim(ReasonTextBox.GetText());
            _applet.Ban(_informationFrame.IdName, 10, reason != "" ? reason : "kick!");
        }
        else
        {
            return false;
        }

        return true;
    }
}
