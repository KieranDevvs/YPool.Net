using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Room;

/// <summary>
/// Java <c>y.ydialogs.InformationFrame</c>: a player's information window: avatar picture (when the room has an
/// avatar host), profile text, idle time, ping, an instant message box, ignore / profile / watch / close, and for
/// administrators the <see cref="YahooAdmPannel"/>.
/// </summary>
public class InformationFrame : YahooFrame
{
    public InformationFrame(RoomApplet applet, Id id, bool ignored, string profile)
        : base($"{applet.LookupString(0x665000ca)}{id.Caption}", true, applet.Processor)
    {
        MessageTextBox = new YahooTextBox(applet.GetTimerHandler(), 240);
        IdleLabel = new YahooLabel();
        PingButton = new YahooButton(applet.LookupString(0x665000c9));
        PingLabel = new YahooLabel("\n");
        ProfileButton = new YahooButton(applet.LookupString(0x6650016d));

        if (id.Name != applet.MyId)
        {
            WatchButton = new YahooButton(applet.LookupString(0x66500d44));
        }

        IgnoreCheckBox = new YahooCheckBox(applet.LookupString(0x6650016c));
        SendButton = new YahooButton(applet.LookupString(0x6650016e));
        IdName = id.Name;
        Applet = applet;

        var container = Container!;
        var profilePanel = new YahooControl();
        profilePanel.Add(new YahooLabel($"{applet.LookupString(0x665000ca)}{id.Caption}:"), 2, 1, 0, 0);
        ProfileLabel = new YahooLabel(profile);
        profilePanel.Add(ProfileLabel, 2, 1, 0, 1);

        var idlePanel = new YahooControl();
        container.Add(idlePanel, 2, 1, 0, 4, true);
        idlePanel.Add(new YahooLabel(applet.LookupString(0x665000cf)), 17, 0, 0, 1, 1, 0, 0);
        idlePanel.Add(IdleLabel, 17, 2, 2, 1, 1, 1, 0);

        var pingPanel = new YahooControl();
        container.Add(pingPanel, 2, 1, 0, 5, true);
        pingPanel.Add(PingButton, 1, 1, 0, 0);
        pingPanel.Add(PingLabel, 1, 1, 1, 0, true);

        container.Add(new YahooLabel(applet.LookupString(0x665000cb)), 2, 1, 0, 2, false);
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

        var closeButton = new YahooButton(applet.LookupString(0x6650016f));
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
            // Java: getImage(url) (loads asynchronously; the image observer repaints when it arrives).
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

    /// <summary>Java <c>idName</c>.</summary>
    public string IdName { get; }

    /// <summary>Java <c>lblProfile</c>.</summary>
    public YahooLabel ProfileLabel { get; }

    /// <summary>Java <c>lblPing</c>.</summary>
    public YahooLabel PingLabel { get; }

    /// <summary>Java <c>btnPing</c>.</summary>
    public YahooButton PingButton { get; }

    public YahooButton ProfileButton { get; }

    /// <summary>Null when the frame is about ourselves.</summary>
    public YahooButton? WatchButton { get; }

    public YahooCheckBox IgnoreCheckBox { get; }

    public YahooButton SendButton { get; }

    public YahooTextBox MessageTextBox { get; }

    public YahooLabel IdleLabel { get; }

    public AvatarImage? AvatarImage { get; }

    /// <summary>The admin panel (not a Java field; the Java code kept it in a local).</summary>
    public YahooAdmPannel? AdminPanel { get; }

    public long PingStartTime { get; set; }

    public long PingDispatchTime { get; set; }

    public bool WaitingPingResponse { get; set; }

    public override bool Action(ActionEvent e)
    {
        if (e.Target == ProfileButton)
        {
            Applet.OpenProfile(IdName);
            Applet.CloseInformationFrame(IdName);
        }
        else if (e.Target == IgnoreCheckBox)
        {
            if (IgnoreCheckBox.IsChecked())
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

    /// <summary>Java <c>setIdle</c>: the idle time in milliseconds, as "[m minute(s). ]s.sss seconds.".</summary>
    public virtual void SetIdle(int value)
    {
        var milliseconds = value % 60000;
        value /= 60000;
        IdleLabel.SetCaption($"{(value <= 0 ? "" : $"{value}{(value <= 1 ? Applet.LookupString(0x66500e0c) : Applet.LookupString(0x665000ce))}")}"
            + $"{Formater.FormatFloat(milliseconds, 1000)}"
            + $"{Applet.LookupString(0x665000cc)}");
    }
}
