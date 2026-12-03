using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Room;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Table;

/// <summary>
/// Two cards: card 0 the game area (with its status line), card 1 an ad
/// panel shown after a game (a caption, the ad picture, what the game-over dialog would have shown, and a
/// countdown). The C# client fetches no ads, so only card 0 is ever shown, but the panel is built as in the original.
/// </summary>
public class Advertisement : YahooControl
{
    /// <summary>Milliseconds the ad panel stays (counted down by the table's tick).</summary>
    public int Countdown;

    /// <summary>The ad picture (300x200).</summary>
    public YahooImage AdvertisementImage;

    /// <summary>The ad panel (card 1).</summary>
    public YahooControl AdvertisementPanel;

    /// <summary>The content shown beside the ad (the game result).</summary>
    public YahooComponent? AdvertisementContent;

    /// <summary>Where a click on the picture goes.</summary>
    public string? AdvertisementUrl;

    public RoomApplet Applet;

    /// <summary>The countdown line.</summary>
    public YahooLabel CountdownLabel;

    /// <summary>The countdown line's text before the time.</summary>
    public string CountdownPrefix;

    public Advertisement(YahooComponent gameArea, RoomApplet applet, string countdownPrefix)
        : base(2)
    {
        Countdown = 0;
        AdvertisementImage = new YahooImage(null, 300, 200, true);
        AdvertisementPanel = new YahooControl();
        AdvertisementUrl = null;
        CountdownLabel = new YahooLabel("", TextAlignment.Center);

        Add(gameArea, 0);
        Add(AdvertisementPanel, 1);

        AdvertisementPanel.Add(new YahooLabel(applet.LookupString(TextId.Advertisement)), 15, 0, 3, 1, 1, 0, 0);
        AdvertisementPanel.Add(AdvertisementImage, 1, 1, 0, 1, 0, 4, 0, 4);
        AdvertisementPanel.SetBackColor(RgbColor.White);
        AdvertisementPanel.Add(CountdownLabel, 15, 2, 3, 2, 1, 0, 2);

        Applet = applet;
        CountdownPrefix = countdownPrefix;
    }

    /// <summary>Shows an ad picture linking to <paramref name="url"/>, for 20 seconds.</summary>
    public void ShowAdvertisement(string? url, PixelImage? image)
    {
        AdvertisementImage.SetImage(image);
        AdvertisementUrl = url;
        Countdown = 20000;
    }

    /// <summary>Updates the countdown line.</summary>
    public void UpdateCountdown(int milliseconds)
    {
        if (milliseconds < 0)
        {
            milliseconds = 0;
        }

        CountdownLabel.SetCaption($"{CountdownPrefix}{Formater.FormatTimer(milliseconds + 999)}");
    }

    /// <summary>Back to the game area.</summary>
    public void HideAdvertisement()
    {
        AdvertisementUrl = null;
        ShowCard(0);
    }

    /// <summary>Shows the ad panel with <paramref name="content"/> beside the picture.</summary>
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
