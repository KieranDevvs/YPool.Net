using YPool.Client.Drawing;
using YPool.Client.Room;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Table;

/// <summary>
/// Java <c>y.ycontrols.Advertisement</c>: two cards: card 0 the game area (with its status line), card 1 an ad
/// panel shown after a game (a caption, the ad picture, what the game-over dialog would have shown, and a
/// countdown). The C# client fetches no ads, so only card 0 is ever shown, but the panel is built as in Java.
/// </summary>
public class Advertisement : YahooControl
{
    /// <summary>Java <c>ad_b</c>: milliseconds the ad panel stays (counted down by the table's tick).</summary>
    public int Countdown;

    /// <summary>Java <c>ad_c</c>: the ad picture (300x200).</summary>
    public YahooImage AdvertisementImage;

    /// <summary>Java <c>ad_d</c>: card 1.</summary>
    public YahooControl AdvertisementPanel;

    /// <summary>Java <c>e</c>: the content shown beside the ad (the game result).</summary>
    public YahooComponent? AdvertisementContent;

    /// <summary>Java <c>ad_f</c>: where a click on the picture goes.</summary>
    public string? AdvertisementUrl;

    /// <summary>Java <c>ad_g</c>.</summary>
    public RoomApplet Applet;

    /// <summary>Java <c>h</c>: the countdown line.</summary>
    public YahooLabel CountdownLabel;

    /// <summary>Java <c>i</c>: the countdown line's text before the time.</summary>
    public string CountdownPrefix;

    public Advertisement(YahooComponent gameArea, RoomApplet applet, string countdownPrefix)
        : base(2)
    {
        Countdown = 0;
        AdvertisementImage = new YahooImage(null, 300, 200, true);
        AdvertisementPanel = new YahooControl();
        AdvertisementUrl = null;
        CountdownLabel = new YahooLabel("", YahooLabel.AlignCenter);

        Add(gameArea, 0);
        Add(AdvertisementPanel, 1);

        AdvertisementPanel.Add(new YahooLabel(applet.LookupString(0x66501131)), 15, 0, 3, 1, 1, 0, 0);
        AdvertisementPanel.Add(AdvertisementImage, 1, 1, 0, 1, 0, 4, 0, 4);
        AdvertisementPanel.SetBackColor(RgbColor.White);
        AdvertisementPanel.Add(CountdownLabel, 15, 2, 3, 2, 1, 0, 2);

        Applet = applet;
        CountdownPrefix = countdownPrefix;
    }

    /// <summary>Java <c>Ap</c>: shows an ad picture linking to <paramref name="url"/>, for 20 seconds.</summary>
    public void ShowAdvertisement(string? url, PixelImage? image)
    {
        AdvertisementImage.SetImage(image);
        AdvertisementUrl = url;
        Countdown = 20000;
    }

    /// <summary>Java <c>Bp</c>: updates the countdown line.</summary>
    public void UpdateCountdown(int milliseconds)
    {
        if (milliseconds < 0)
        {
            milliseconds = 0;
        }

        CountdownLabel.SetCaption($"{CountdownPrefix}{Formater.FormatTimer(milliseconds + 999)}");
    }

    /// <summary>Java <c>Cp</c>: back to the game area.</summary>
    public void HideAdvertisement()
    {
        AdvertisementUrl = null;
        ShowCard(0);
    }

    /// <summary>Java <c>Dp</c>: shows the ad panel with <paramref name="content"/> beside the picture.</summary>
    public void SetAdvertisementContent(YahooComponent content)
    {
        if (AdvertisementContent is not null)
        {
            AdvertisementPanel.Remove(AdvertisementContent);
        }

        AdvertisementContent = content;
        AdvertisementPanel.Add(content, 1, 1, 1, 1, 0, 4, 0, 4);
        ShowCard(1);
    }

    public override bool OnMouseDown(MouseEvent e)
    {
        if (e.Target == AdvertisementImage && AdvertisementUrl is not null)
        {
            ClientPlatform.OpenUrl?.Invoke(AdvertisementUrl);
            return true;
        }

        return false;
    }
}
