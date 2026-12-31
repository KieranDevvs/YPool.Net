using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Room;

/// <summary>
/// A player's information window: avatar picture (when the room has an
/// avatar host), profile text, idle time, ping, an instant message box, ignore / profile / watch / close, and for
/// administrators the <see cref="YahooAdmPannel"/>.
/// </summary>
public class InformationFrame : YahooFrame
{
    public InformationFrame(RoomApplet applet, Id id, bool ignored, string profile)
        : base(TitleOf(applet, id), true, applet.Processor)
    {
        MessageTextBox = new YahooTextBox(applet.TimerHandler, 240);
        IdleLabel = new YahooLabel();
        PingButton = new YahooButton(applet.LookupString(TextId.Ping));
        PingLabel = new YahooLabel("\n");
        ProfileButton = new YahooButton(applet.LookupString(TextId.InformationProfile));

        if (id.Name != applet.MyId)
        {
            WatchButton = new YahooButton(applet.LookupString(TextId.InformationWatch));
        }

        IgnoreCheckBox = new YahooCheckBox(applet.LookupString(TextId.InformationIgnore));
        SendButton = new YahooButton(applet.LookupString(TextId.InformationSend));
        IdName = id.Name;
        Applet = applet;

        var container = Container!;
        var profilePanel = new YahooControl();
        profilePanel.Add(new YahooLabel($"{TitleOf(applet, id)}:"), 2, 1, 0, 0);
        ProfileLabel = new YahooLabel(profile);
        profilePanel.Add(ProfileLabel, 2, 1, 0, 1);

        var idlePanel = new YahooControl();
        container.Add(idlePanel, 2, 1, 0, 4, true);
        idlePanel.Add(new YahooLabel(applet.LookupString(TextId.IdleTime)), 17, 0, 0, 1, 1, 0, 0);
        idlePanel.Add(IdleLabel, 17, 2, 2, 1, 1, 1, 0);

        var pingPanel = new YahooControl();
        container.Add(pingPanel, 2, 1, 0, 5, true);
        pingPanel.Add(PingButton, 1, 1, 0, 0);
        pingPanel.Add(PingLabel, 1, 1, 1, 0, true);

        container.Add(new YahooLabel(applet.LookupString(TextId.SendInstantMessage)), 2, 1, 0, 2, false);
        container.Add(MessageTextBox, 10, 2, 2, 1, 1, 0, 3);
        container.Add(SendButton, 1, 1, 1, 3);

        var buttons = new YahooControl(1);
        container.Add(buttons, 1, 1, 0, 6);
        IgnoreCheckBox.SetChecked(ignored);
        buttons.Add(IgnoreCheckBox, 0, 0, 2);
        buttons.Add(ProfileButton, 1, 0, 2);

        if (WatchButton is not null)
        {
            buttons.Add(WatchButton, 2, 0, 2);
        }

        var closeButton = new YahooButton(applet.LookupString(TextId.InformationClose));
        SetDefaultAction(closeButton);
        buttons.Add(closeButton, WatchButton is not null ? 3 : 2, 0, 2);

        if (applet.CurrentId is not null && applet.CurrentId.AdminFlags == 1)
        {
            var line = new YahooComponent(1, 1);
            line.SetBackColor(RgbColor.DarkGray);
            container.Add(line, 1, 7, 2, 0, true, 8, 8, 8, 8);
            AdminPanel = new YahooAdmPannel(applet, this);
            container.Add(AdminPanel, 1, 7, 3, 0, false, 0, 8, 0, 8);
        }

        if (applet.AvatarHost is not null)
        {
            var url = $"http://{applet.GetParameter("host")}/yai{id.Caption}_180x180.gif";
            var frame = new YahooControl(101, 181);
            // Loads asynchronously; the image is shown when it arrives (the original's image observer repainted).
            PixelImage? image = null;
            AvatarImage? avatar = null;
            ClientPlatform.LoadImage?.Invoke(url, loaded =>
            {
                if (avatar is null)
                {
                    image = loaded;
                }
                else
                {
                    avatar.ImageLoaded(loaded);
                }
            });
            AvatarImage = avatar = new AvatarImage(image, applet);
            frame.Add(AvatarImage, 1, 1, 0, 0, true);
            var top = new YahooControl();
            top.Add(frame, 17, 3, 3, 1, 1, 0, 0, 0, 0, 0, 20);
            top.Add(profilePanel, 13, 3, 3, 1, 1, 1, 0, 0, 0, 0, 30);
            container.Add(top, 2, 1, 0, 1);
        }
        else
        {
            container.Add(profilePanel, 2, 1, 0, 1);
        }

        Pack();
        SetVisible(true);
    }

    public RoomApplet Applet { get; }

    public string IdName { get; }

    public YahooLabel ProfileLabel { get; }

    public YahooLabel PingLabel { get; }

    public YahooButton PingButton { get; }

    public YahooButton ProfileButton { get; }

    /// <summary>Null when the frame is about ourselves.</summary>
    public YahooButton? WatchButton { get; }

    public YahooCheckBox IgnoreCheckBox { get; }

    public YahooButton SendButton { get; }

    public YahooTextBox MessageTextBox { get; }

    public YahooLabel IdleLabel { get; }

    public AvatarImage? AvatarImage { get; }

    /// <summary>The admin panel (the original kept it in a local variable).</summary>
    public YahooAdmPannel? AdminPanel { get; }

    public long PingStartTime { get; set; }

    public long PingDispatchTime { get; set; }

    public bool WaitingPingResponse { get; set; }

    /// <summary>The ping has been answered, or never will be: another may be sent.</summary>
    internal void StopWaiting()
    {
        if (!WaitingPingResponse)
        {
            return;
        }

        WaitingPingResponse = false;
        PingButton.SetEnabled(true);
        PingLabel.SetCaption("");
    }

    public override bool Action(ActionEvent e)
    {
        if (e.Target == ProfileButton)
        {
            Applet.OpenProfile(IdName);
            Applet.CloseInformationFrame(IdName);
        }
        else if (e.Target == IgnoreCheckBox)
        {
            if (IgnoreCheckBox.IsChecked)
            {
                Applet.IgnoreName(IdName);
            }
            else
            {
                Applet.NoIgnoreName(IdName);
            }
        }
        else if (e.Target == SendButton || e.Target == MessageTextBox)
        {
            Applet.PrivateChat(IdName, MessageTextBox.GetText());
            MessageTextBox.SetText("");
            Applet.CloseInformationFrame(IdName);
        }
        else if (e.Target == PingButton)
        {
            Applet.SendPing(this);
        }
        else if (e.Target == WatchButton)
        {
            Applet.Watch(IdName);
            Applet.CloseInformationFrame(IdName);
        }
        else
        {
            return false;
        }

        return true;
    }

    protected override void Close() => Applet.CloseInformationFrame(IdName);

    /// <summary>The idle time in milliseconds, as "[m minute(s). ]s.sss seconds.".</summary>
    public virtual void SetIdle(int value)
    {
        var milliseconds = value % 60000;
        value /= 60000;
        IdleLabel.SetCaption($"{(value <= 0 ? "" : $"{value}{(value <= 1 ? Applet.LookupString(TextId.IdleMinute) : Applet.LookupString(TextId.IdleMinutes))}")}"
            + $"{Formater.FormatFloat(milliseconds, 1000)}"
            + $"{Applet.LookupString(TextId.IdleSeconds)}");
    }

    private static string TitleOf(RoomApplet applet, Id id) => applet.UiText("player_information", "Player information for {0}", id.Caption);
}
