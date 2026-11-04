using System;
using System.Globalization;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Room;

/// <summary>
/// Java <c>y.ydialogs.PrivateChatFrame</c>: an instant message conversation with one player: the messages, a box
/// to type in, "IMs from friends only", Ignore / Profile / Send / Close.
/// </summary>
public class PrivateChatFrame : YahooFrame
{
    private readonly RoomApplet _applet;

    /// <summary>Java <c>fromIdName</c>.</summary>
    private readonly string _fromIdName;

    public PrivateChatFrame(RoomApplet applet, string fromIdName, bool instantMessagesFromFriendsOnly)
        : base($"{applet.LookupString(0x66500085)}{fromIdName}{applet.LookupString(0x66500086)}{FormatTimestamp(DateTimeOffset.Now)}", applet.Processor)
    {
        MessageTextBox = new YahooTextBox(applet.GetTimerHandler(), 320);
        IgnoreButton = new YahooButton(applet.LookupString(0x66500084));
        ProfileButton = new YahooButton(applet.LookupString(0x66500087));
        SendButton = new YahooButton(applet.LookupString(0x66500088));
        CloseButton = new YahooButton(applet.LookupString(0x66500089));

        var container = new YahooControl();
        Container!.Add(container, 1, 1, 0, 0, true, 4, 4, 4, 4);

        _applet = applet;
        _fromIdName = fromIdName;

        ChatList = new YahooListBox(6, 380, 1, -1, null, false, false, true, applet.Avatars.Image);
        ChatList.SetWrapLines(true);
        container.Add(ChatList, 4, 1, 0, 0, true);
        container.Add(MessageTextBox, 4, 1, 0, 1, false);

        InstantMessagesFromFriendsOnlyCheckBox = new YahooCheckBox(applet.LookupString(0x66500083), null, instantMessagesFromFriendsOnly);
        container.Add(InstantMessagesFromFriendsOnlyCheckBox, 17, 0, 2, 4, 1, 0, 2);
        container.Add(IgnoreButton, 17, 0, 0, 1, 1, 0, 3);
        container.Add(ProfileButton, 17, 0, 2, 1, 1, 1, 3, 0, 4, 0, 0);
        container.Add(SendButton, 17, 0, 0, 1, 1, 2, 3, 0, 0, 0, 4);
        container.Add(CloseButton, 1, 1, 3, 3);

        Pack();
    }

    public YahooListBox ChatList { get; }

    public YahooTextBox MessageTextBox { get; }

    public YahooCheckBox InstantMessagesFromFriendsOnlyCheckBox { get; }

    public YahooButton IgnoreButton { get; }

    public YahooButton ProfileButton { get; }

    public YahooButton SendButton { get; }

    public YahooButton CloseButton { get; }

    /// <summary>
    /// Java <c>Date.toString()</c>: "EEE MMM dd HH:mm:ss zzz yyyy". The zone is "UTC" when the local zone is UTC and
    /// "GMT±hh:mm" otherwise (Java prints the zone's abbreviation, which .NET does not know).
    /// </summary>
    internal static string FormatTimestamp(DateTimeOffset time)
    {
        var offset = time.Offset;
        var zone = offset == TimeSpan.Zero && (TimeZoneInfo.Local.Id is "UTC" or "Etc/UTC" or "Etc/Universal" or "Universal" or "Coordinated Universal Time")
            ? "UTC"
            : $"GMT{(offset < TimeSpan.Zero ? "-" : "+")}{offset.ToString(@"hh\:mm", CultureInfo.InvariantCulture)}";

        return $"{time.ToString("ddd MMM dd HH:mm:ss", CultureInfo.InvariantCulture)} {zone} {time.ToString("yyyy", CultureInfo.InvariantCulture)}";
    }

    public override bool Action(ActionEvent e)
    {
        if (e.Target == CloseButton)
        {
            _applet.HandlePrivateChatClose(_fromIdName);
        }
        else if (e.Target == SendButton || e.Target == MessageTextBox)
        {
            var message = MessageTextBox.GetText();
            _applet.PrivateChat(_fromIdName, message);
            AppendMessage(_applet.MyId ?? "null", message);
            MessageTextBox.SetText("");
        }
        else if (e.Target == IgnoreButton)
        {
            _applet.IgnoreName(_fromIdName);
            _applet.HandlePrivateChatClose(_fromIdName);
        }
        else if (e.Target == InstantMessagesFromFriendsOnlyCheckBox)
        {
            _applet.SetInstantMessagesFromFriendsOnly(InstantMessagesFromFriendsOnlyCheckBox.IsChecked());
        }
        else if (e.Target == ProfileButton)
        {
            _applet.OpenProfile(_fromIdName);
        }
        else
        {
            return false;
        }

        return true;
    }

    /// <summary>Java <c>apendMessage(message)</c>.</summary>
    public virtual void AppendMessage(string message) => ChatList.Append(message);

    /// <summary>Java <c>apendMessage(message, color)</c>: a notice line.</summary>
    public virtual void AppendMessage(string message, RgbColor color) => ChatList.Append(message, color);

    /// <summary>Java <c>apendMessage(name, message)</c>.</summary>
    public virtual void AppendMessage(string name, string message) => ChatList.Append($"{name}: {message}");

    /// <summary>Java <c>apendMessage(name, message, color)</c>.</summary>
    public virtual void AppendMessage(string name, string message, RgbColor color) => ChatList.Append($"{name}: {message}", color);

    protected override void Close() => _applet.HandlePrivateChatClose(_fromIdName);
}
