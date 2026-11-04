using YPool.Client.Core.Text;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Room;

/// <summary>
/// The room administration panel of an <see cref="InformationFrame"/>
/// (shown to administrators): kick, mute or ban the player for a chosen time, with a reason.
/// </summary>
public class YahooAdmPannel : YahooControl
{
    /// <summary>The durations' captions.</summary>
    private static readonly TextId[] TimeCaptions = [TextId.OneMinute, TextId.FiveMinutes, TextId.TenMinutes, TextId.FifteenMinutes, TextId.ThirtyMinutes, TextId.OneHour, TextId.ThreeHours, TextId.OneDay];

    /// <summary>
    /// The durations in seconds. (Quirk kept from the original: "1 hour" is 6000 seconds, not 3600.)
    /// </summary>
    private static readonly int[] Time = [60, 300, 600, 900, 1800, 6000, 10800, 0x15180];

    private readonly RoomApplet _applet;

    private readonly InformationFrame _informationFrame;

    public YahooAdmPannel(RoomApplet applet, InformationFrame informationFrame)
    {
        TimeComboBox = new YahooComboBox(applet.TimerHandler);
        _applet = applet;
        _informationFrame = informationFrame;
        KickButton = new YahooButton(applet.LookupString(TextId.Kick));
        MuteButton = new YahooButton(applet.LookupString(TextId.Mute));
        BanButton = new YahooButton(applet.LookupString(TextId.Ban));
        ReasonTextBox = new YahooTextBox(applet.TimerHandler, "", 100);

        foreach (var element in TimeCaptions)
        {
            TimeComboBox.AddItem(applet.LookupString(element));
        }

        var label = new YahooLabel(applet.LookupString(TextId.RoomAdministration));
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
            _applet.Ban(_informationFrame.IdName, Time[TimeComboBox.ItemIndex], reason != "" ? reason : "none");
        }
        else if (e.Target == MuteButton)
        {
            reason = TextTrimming.Trim(ReasonTextBox.GetText());
            _applet.Mute(_informationFrame.IdName, Time[TimeComboBox.ItemIndex], reason != "" ? reason : "none");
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
