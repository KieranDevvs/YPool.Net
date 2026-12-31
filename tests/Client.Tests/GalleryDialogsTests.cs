using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SkiaSharp;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Room;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>
/// The room's dialogs and frames (options, information + admin panel + avatar picture, private chat, invitation,
/// All-Star) against the same scenes recorded from the original applet (tools/ui-reference/GalleryDialogs.java),
/// pixel for pixel, and their behaviour.
/// </summary>
[Collection("windows")] // YahooFrame.WindowSystem and ClientPlatform are global
public class GalleryDialogsTests(ITestOutputHelper output)
{
    private const string Profile = "Hi! I play pool most evenings.\nFavourite game: 9-ball.";
    private const int Idle = 125300;
    private const string Me = "pool_shark77";
    private const string Other = "minnesota_fats";

    /// <summary>The 180×180 avatar picture GalleryDialogs.java's applet context returns for any image URL.</summary>
    private static int[] AvatarPicture()
    {
        var pixels = new int[180 * 180];

        for (var y = 0; y < 180; y++)
        {
            for (var x = 0; x < 180; x++)
            {
                pixels[y * 180 + x] = unchecked((int)0xff000000) | ((x * 7 + y) & 255) << 16 | ((y * 5) & 255) << 8 | (((x + y) * 3) & 255);
            }
        }

        return pixels;
    }

    private static RoomTestHost StartHost(params string[] parameters)
    {
        var appletParameters = new Dictionary<string, string>();

        for (var i = 0; i + 1 < parameters.Length; i += 2)
        {
            appletParameters[parameters[i]] = parameters[i + 1];
        }

        var host = new RoomTestHost(appletParameters, (factoryParameters, http) => new RecordingRoomApplet(factoryParameters, http));
        host.Applet.Start();
        host.Applet.MyId = Me; // as after login (SetMyId would also mark us connected)

        return host;
    }

    private static RecordingRoomApplet Recorder(RoomTestHost host) => (RecordingRoomApplet)host.Applet;

    private static Id Player(string name, string text) => new(name, name) { RatingText = text };

    /// <summary>minnesota_fats is in the room, at a table that we may watch at.</summary>
    private static Id PlayerAtATable(RoomApplet applet)
    {
        applet.DoIdEnter(Other, Other);
        var id = applet.GetId(Other)!;
        id.RatingText = "2210";
        applet.DoNewTable(new TableInfo(7, 1, new TableOptions().ToSettings(), ""));
        id.Tables.Add(applet.Tables[7]!);
        ((RecordingRoomApplet)applet).Watchable.Add(7);

        return id;
    }

    /// <summary>
    /// The information frame for minnesota_fats after a ping answer (delays fixed, as in the recorded scene).
    /// </summary>
    private static InformationFrame Information(RoomApplet applet)
    {
        var id = PlayerAtATable(applet);
        applet.DoInformation(id, Profile, Idle);
        var frame = applet.InformationTable[id.Name];
        applet.SendPing(frame);
        applet.DoPingDispatched(id.Name);
        applet.DoResponsePing(id);
        frame.PingLabel.SetCaption($"{id.Caption}{applet.LookupString(TextId.NetDelay)}{Formater.FormatFloat(140, 1000)}"
            + $"{applet.LookupString(TextId.NetDelaySecondsAndMyDelay)}{Formater.FormatFloat(47, 1000)}{applet.LookupString(TextId.NetDelaySeconds)}");

        return frame;
    }

    private static PrivateChatFrame PrivateChat(RoomApplet applet)
    {
        applet.DoPrivateChat("cue_ball_kate", "hi! fancy a game of 8-ball?");
        var chatFrame = applet.PrivateChatTable["cue_ball_kate"];
        chatFrame.MessageTextBox.SetText("sure, table 7 is free");
        chatFrame.HandleEvent(new ActionEvent(chatFrame.MessageTextBox));
        applet.DoPrivateChat("cue_ball_kate", "great, see you there. I will sit on the left side of the table so you can break");
        chatFrame.AppendMessage("***cue_ball_kate has left of the room", RgbColor.Blue);

        return chatFrame;
    }

    private static InvitedFrame Invited(RoomTestHost host)
    {
        var applet = host.Applet;
        applet.DoNewTable(new TableInfo(7, 1, new TableOptions().ToSettings(), ""));
        applet.ActionInvite(7, Player(Other, "2210"));

        return host.Windows.VisibleFrames.OfType<InvitedFrame>().Single();
    }

    private static SKBitmap Snapshot(string scene)
    {
        if (scene is "dialogs_options" or "dialogs_allstar")
        {
            using var host = StartHost();
            using var headless = new Headless();
            headless.Container.SetBackColor(new RgbColor(0x999966));
            headless.Container.Add(scene == "dialogs_options" ? new YahooComponent(560, 400) : new YahooComponent(420, 160), 1, 1, 0, 0);
            headless.Show();
            var applet = host.Applet;

            if (scene == "dialogs_options")
            {
                applet.NotifyFlagsAvatar();
                applet.AvatarList.CurrentAvatar = 2;
                new OptionsDialog(headless.Container, applet).Show();
            }
            else
            {
                _ = new AllStarDialog(applet, headless.Container, applet.LookupString(TextId.NineBallAllStarOnly));
            }

            headless.Container.RequestRepaint(); // dialogs are overlays: they appear with the next repaint

            return headless.Snapshot();
        }

        string[] parameters = scene == "dialogs_info_avatar" ? ["avatar_host", "avatars.example.com"] : [];
        ClientPlatform.LoadImage = (_, loaded) => loaded(PixelImage.FromPixels(180, 180, AvatarPicture()));

        try
        {
            using var frameHost = StartHost(parameters);
            var frameApplet = frameHost.Applet;
            YahooFrame frame;

            switch (scene)
            {
                case "dialogs_info":
                case "dialogs_info_avatar":
                    frame = Information(frameApplet);
                    break;

                case "dialogs_info_admin":
                    frameApplet.DoIdEnter(Me, Me);
                    frameApplet.CurrentId!.AdminFlags = 1;
                    frame = Information(frameApplet);
                    break;

                case "dialogs_privatechat":
                    frame = PrivateChat(frameApplet);
                    break;

                case "dialogs_invited":
                    frame = Invited(frameHost);
                    break;

                default:
                    throw new ArgumentException(scene);
            }

            frame.Container!.RequestRepaint();

            return frameHost.Paint(frame);
        }
        finally
        {
            ClientPlatform.LoadImage = null;
        }
    }

    [Theory]
    [InlineData("dialogs_options")]
    [InlineData("dialogs_allstar")]
    [InlineData("dialogs_info")]
    [InlineData("dialogs_info_admin")]
    [InlineData("dialogs_info_avatar")]
    [InlineData("dialogs_privatechat")]
    [InlineData("dialogs_invited")]
    public void SceneMatchesBaseline(string scene)
    {
        using var expected = Rendering.Load(TestData.PathOf("ui", "gallery", $"{scene}.png"));
        using var actual = Snapshot(scene);
        output.WriteLine($"baseline {expected.Width}x{expected.Height}, C# {actual.Width}x{actual.Height}");
        var differences = Rendering.Differences(expected, actual);
        output.WriteLine($"{differences.Count} pixels differ: {Rendering.SaveComparison(expected, actual, $"gallery_{scene}")}");
        Assert.Equal((expected.Width, expected.Height), (actual.Width, actual.Height));
        Assert.True(Rendering.ColourCount(expected) > 3, "the baseline scene is blank: nothing to compare");
        Assert.Empty(differences);
    }

    [Fact]
    public void EveryAvatarImageDecodesToTheBaselinePixels()
    {
        // GalleryDialogs.java --avatars: one line per image: width height pixels (ARGB hex), from PixelGrabber.
        var lines = TestData.ReadLines(TestData.PathOf("ui", "avatar_images.txt.gz")).Where(line => line.Length > 0).ToArray();
        var list = new AvatarImageList();
        Assert.Equal(45, lines.Length);
        Assert.Equal(45, list.Image.Length);

        for (var i = 0; i < lines.Length; i++)
        {
            var parts = lines[i].Split(' ');
            var width = int.Parse(parts[0], CultureInfo.InvariantCulture);
            var height = int.Parse(parts[1], CultureInfo.InvariantCulture);
            var expected = parts.Skip(2).Select(hex => unchecked((int)uint.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture))).ToArray();
            var image = list.Image[i];
            Assert.Equal((width, height), (image.Width, image.Height));
            Assert.True(expected.SequenceEqual(image.Pixels), $"avatar {i} differs");
        }
    }

    private static void Click(YahooFrame frame, YahooComponent component)
    {
        var container = frame.Container!;
        var x = component.GetWorldLeft(container) + component.Width / 2;
        var y = component.GetWorldTop(container) + component.Height / 2;
        container.DispatchEvent(new MouseEvent(container, Environment.TickCount64, MouseEventKind.Down, x, y));
        container.DispatchEvent(new MouseEvent(container, Environment.TickCount64, MouseEventKind.Up, x, y));
    }

    private static void ClickIn(YahooControl container, YahooComponent component)
    {
        var x = component.GetWorldLeft(container) + component.Width / 2;
        var y = component.GetWorldTop(container) + component.Height / 2;
        ((YahooContainer)container).DispatchEvent(new MouseEvent(container, Environment.TickCount64, MouseEventKind.Down, x, y));
        ((YahooContainer)container).DispatchEvent(new MouseEvent(container, Environment.TickCount64, MouseEventKind.Up, x, y));
    }

    [Fact]
    public void PingGoesThroughTheAppletAndUpdatesTheLabel()
    {
        using var host = StartHost();
        var applet = Recorder(host);
        var id = Player(Other, "2210");
        applet.Ids[Other] = id;
        applet.DoInformation(id, Profile, Idle);
        var frame = applet.InformationTable[Other];
        Assert.Contains(frame, host.Windows.VisibleFrames);
        Assert.Equal("Player information for minnesota_fats", frame.Title);

        using (host.Paint(frame))
        {
        }

        Click(frame, frame.PingButton);
        Assert.Equal(["Ping minnesota_fats"], applet.Calls);
        Assert.True(frame.WaitingPingResponse);
        Assert.False(frame.PingButton.IsEnabled);
        Assert.Equal("Contacting games server ...", frame.PingLabel.Caption);

        applet.SendPing(frame); // still waiting: nothing sent
        Assert.Single(applet.Calls);

        applet.DoPingDispatched(Other);
        Assert.Equal("Ping dispatched ... waiting for response.", frame.PingLabel.Caption);

        applet.DoResponsePing(id);
        Assert.False(frame.WaitingPingResponse);
        Assert.True(frame.PingButton.IsEnabled);
        Assert.Matches(@"^minnesota_fats's net delay: \d+\.\d\d seconds\.\nMy net delay: \d+\.\d\d seconds\.$", frame.PingLabel.Caption);
    }

    [Fact]
    public void IdleTimeIsFormattedAsTheOriginal()
    {
        using var host = StartHost();
        var applet = host.Applet;
        applet.DoInformation(Player(Other, ""), Profile, Idle);
        var frame = applet.InformationTable[Other];
        Assert.Equal("2 minutes. 5.30 seconds.", frame.IdleLabel.Caption);
        frame.SetIdle(61000);
        Assert.Equal("1 minute. 1.00 seconds.", frame.IdleLabel.Caption);
        frame.SetIdle(5070);
        Assert.Equal("5.07 seconds.", frame.IdleLabel.Caption);
        // A second information answer reuses the frame with the new profile.
        applet.DoInformation(Player(Other, ""), "new profile", 0);
        Assert.Same(frame, applet.InformationTable[Other]);
        Assert.Equal("new profile", frame.ProfileLabel.Caption);
    }

    [Fact]
    public void IgnoreCheckBoxIgnoresAndUnignores()
    {
        using var host = StartHost();
        var applet = Recorder(host);
        applet.DoInformation(Player(Other, ""), Profile, Idle);
        var frame = applet.InformationTable[Other];
        Assert.False(frame.IgnoreCheckBox.IsChecked);

        using (host.Paint(frame))
        {
        }

        Click(frame, frame.IgnoreCheckBox);
        Assert.True(frame.IgnoreCheckBox.IsChecked);
        Assert.True(applet.IsIgnored(Other));
        Click(frame, frame.IgnoreCheckBox);
        Assert.False(frame.IgnoreCheckBox.IsChecked);
        Assert.False(applet.IsIgnored(Other));
        Assert.Equal(["Ignore minnesota_fats", "NoIgnore minnesota_fats"], applet.Calls);
        // An ignored player's frame opens with the box checked.
        applet.CloseInformationFrame(Other);
        applet.IgnoreName(Other);
        applet.DoInformation(Player(Other, ""), Profile, Idle);
        Assert.True(applet.InformationTable[Other].IgnoreCheckBox.IsChecked);
    }

    [Fact]
    public void InformationFrameSendsAMessageAndCloses()
    {
        using var host = StartHost();
        var applet = Recorder(host);
        applet.DoInformation(Player(Other, ""), Profile, Idle);
        var frame = applet.InformationTable[Other];

        using (host.Paint(frame))
        {
        }

        frame.MessageTextBox.SetText("hello there");
        Click(frame, frame.SendButton);
        Assert.Equal(["PrivateChat minnesota_fats hello there"], applet.Calls);
        Assert.False(applet.InformationTable.ContainsKey(Other));
        Assert.True(frame.IsDisposed);
    }

    [Fact]
    public void InformationFrameWatchProfileAndClose()
    {
        // The room has no default profile site: the page gives it.
        using var host = StartHost("profile_prefix", "http://profiles.example/games");
        var applet = Recorder(host);
        var opened = new List<string>();
        ClientPlatform.OpenUrl = opened.Add;

        try
        {
            applet.DoInformation(PlayerAtATable(applet), Profile, Idle);
            var frame = applet.InformationTable[Other];

            using (host.Paint(frame))
            {
            }

            Click(frame, frame.WatchButton!);
            Assert.Equal(["Watch minnesota_fats"], applet.Calls);
            Assert.True(frame.IsDisposed);

            applet.DoInformation(Player(Other, ""), Profile, Idle);
            frame = applet.InformationTable[Other];

            using (host.Paint(frame))
            {
            }

            Click(frame, frame.ProfileButton);
            Assert.Equal(["http://profiles.example/games/profile2?name=minnesota_fats&intl=us"], opened);
            Assert.True(frame.IsDisposed);

            // Our own frame has no Watch button; the window's close button closes it through the applet.
            applet.DoInformation(Player(Me, ""), Profile, Idle);
            frame = applet.InformationTable[Me];
            Assert.Null(frame.WatchButton);
            frame.OnCloseRequested();
            Assert.False(applet.InformationTable.ContainsKey(Me));
            Assert.True(frame.IsDisposed);
        }
        finally
        {
            ClientPlatform.OpenUrl = null;
        }
    }

    [Fact]
    public void APlayerWhoIsAtNoTableWeMayComeToCannotBeWatched()
    {
        using var host = StartHost();
        var applet = Recorder(host);
        applet.DoInformation(Player(Other, ""), Profile, Idle);
        Assert.False(applet.InformationTable[Other].WatchButton!.IsEnabled);
        applet.CloseInformationFrame(Other);

        applet.DoInformation(PlayerAtATable(applet), Profile, Idle);
        Assert.True(applet.InformationTable[Other].WatchButton!.IsEnabled);
        applet.CloseInformationFrame(Other);

        // The table has become private.
        applet.Watchable.Clear();
        applet.DoInformation(applet.GetId(Other)!, Profile, Idle);
        Assert.False(applet.InformationTable[Other].WatchButton!.IsEnabled);
    }

    [Fact]
    public void AdminPanelOnlyForAdministratorsAndBansMutesKicks()
    {
        using var host = StartHost();
        var applet = Recorder(host);
        applet.DoInformation(Player(Other, ""), Profile, Idle);
        Assert.Null(applet.InformationTable[Other].AdminPanel);
        applet.CloseInformationFrame(Other);

        applet.DoIdEnter(Me, Me);
        applet.CurrentId!.AdminFlags = 1;
        applet.DoInformation(Player(Other, ""), Profile, Idle);
        var frame = applet.InformationTable[Other];
        var adminPanel = frame.AdminPanel!;

        using (host.Paint(frame))
        {
        }

        Assert.Equal(8, adminPanel.TimeComboBox.ItemCount);
        Click(frame, adminPanel.BanButton);
        adminPanel.TimeComboBox.Select(5);
        adminPanel.ReasonTextBox.SetText("  spamming ");
        Click(frame, adminPanel.MuteButton);
        Click(frame, adminPanel.KickButton);
        adminPanel.ReasonTextBox.SetText("");
        Click(frame, adminPanel.KickButton);
        Assert.Equal(["Ban minnesota_fats 60 none", "Mute minnesota_fats 6000 spamming", "Ban minnesota_fats 10 spamming", "Ban minnesota_fats 10 kick!"], applet.Calls);
    }

    [Fact]
    public void AvatarPictureLoadsFromTheHostAndLinksToTheAvatarSite()
    {
        var urls = new List<string>();
        Action<PixelImage>? later = null;
        ClientPlatform.LoadImage = (url, loaded) => { urls.Add(url); later = loaded; };
        var opened = new List<string>();
        ClientPlatform.OpenUrl = opened.Add;

        try
        {
            using var host = StartHost("avatar_host", "avatars.example.com");
            var applet = host.Applet;
            applet.DoInformation(Player(Other, ""), Profile, Idle);
            var frame = applet.InformationTable[Other];
            Assert.Equal(["http://127.0.0.1/yaiminnesota_fats_180x180.gif"], urls);
            var avatarImage = frame.AvatarImage!;

            using (var before = host.Paint(frame))
            {
                later!(PixelImage.FromPixels(180, 180, AvatarPicture()));
                using var after = host.Paint(frame);
                var x = avatarImage.GetWorldLeft(frame.Container!) + 50;
                var y = avatarImage.GetWorldTop(frame.Container!) + 50;
                Assert.NotEqual(before.GetPixel(x, y), after.GetPixel(x, y));
            }

            Click(frame, avatarImage);
            Assert.Equal(["http://avatars.example.com/"], opened);
        }
        finally
        {
            ClientPlatform.LoadImage = null;
            ClientPlatform.OpenUrl = null;
        }
    }

    [Fact]
    public void PrivateChatSendsShowsAndCloses()
    {
        using var host = StartHost();
        var applet = Recorder(host);
        var chatFrame = PrivateChat(applet);
        Assert.Contains(chatFrame, host.Windows.VisibleFrames);
        Assert.StartsWith("From: cue_ball_kate started ", chatFrame.Title);
        Assert.Equal(["PrivateChat cue_ball_kate sure, table 7 is free"], applet.Calls);
        Assert.Equal("", chatFrame.MessageTextBox.GetText());
        Assert.Equal("cue_ball_kate: hi! fancy a game of 8-ball?", chatFrame.ChatList.Items[0].Cells[0]);
        Assert.Equal("pool_shark77: sure, table 7 is free", chatFrame.ChatList.Items[1].Cells[0]);

        using (host.Paint(chatFrame))
        {
        }

        Click(chatFrame, chatFrame.InstantMessagesFromFriendsOnlyCheckBox);
        Assert.True(applet.InstantMessagesFromFriendsOnlyCheckBox.IsChecked);
        Assert.Equal("ImFromFriendsOnly True", applet.Calls[^1]);
        Click(chatFrame, chatFrame.IgnoreButton);
        Assert.Equal("Ignore cue_ball_kate", applet.Calls[^1]);
        Assert.True(applet.IsIgnored("cue_ball_kate"));
        Assert.False(applet.PrivateChatTable.ContainsKey("cue_ball_kate"));
        Assert.True(chatFrame.IsDisposed);
        // Ignored now: further messages are dropped.
        applet.DoPrivateChat("cue_ball_kate", "hello?");
        Assert.False(applet.PrivateChatTable.ContainsKey("cue_ball_kate"));
    }

    [Fact]
    public void PrivateChatCloseButtonClosesThroughTheApplet()
    {
        using var host = StartHost();
        var applet = host.Applet;
        applet.DoPrivateChat("cue_ball_kate", "hi");
        var chatFrame = applet.PrivateChatTable["cue_ball_kate"];

        using (host.Paint(chatFrame))
        {
        }

        Click(chatFrame, chatFrame.CloseButton);
        Assert.False(applet.PrivateChatTable.ContainsKey("cue_ball_kate"));
        Assert.True(chatFrame.IsDisposed);
    }

    [Fact]
    public void TimestampFormat()
    {
        var time = new DateTimeOffset(2026, 3, 7, 9, 5, 2, TimeSpan.FromHours(-5));
        Assert.Equal("Sat Mar 07 09:05:02 GMT-05:00 2026", PrivateChatFrame.FormatTimestamp(time));
    }

    [Fact]
    public void InvitationAcceptJoinsTheTable()
    {
        using var host = StartHost();
        var applet = Recorder(host);
        var frame = Invited(host);
        Assert.Equal("Invited", frame.Title);

        using (host.Paint(frame))
        {
        }

        Click(frame, frame.AcceptButton);
        Assert.Equal(["AcceptInvite 7"], applet.Calls);
        Assert.True(frame.IsDisposed);
    }

    [Fact]
    public void InvitationDeclineSendsTheReason()
    {
        using var host = StartHost();
        var applet = Recorder(host);
        var frame = Invited(host);

        using (host.Paint(frame))
        {
        }

        Click(frame, frame.DeclineAllCheckBox);
        Assert.Equal(["DeclineAllInvites True"], applet.Calls);
        Assert.True(applet.DeclineAllInvitesCheckBox.IsChecked);
        frame.ReasonTextBox.SetText(" busy ");
        frame.OnCloseRequested();
        Assert.Equal("DeclineInvite 7 busy", applet.Calls[^1]);
        Assert.True(frame.IsDisposed);

        // The Decline button (the default action), without a reason.
        frame = Invited(host);

        using (host.Paint(frame))
        {
        }

        Click(frame, frame.DeclineButton);
        Assert.Equal("DeclineInvite 7 None", applet.Calls[^1]);
        Assert.True(frame.IsDisposed);
    }

    [Fact]
    public void OptionsDoneSendsTheChosenAvatar()
    {
        using var host = StartHost();
        var applet = Recorder(host);
        using var headless = new Headless();
        headless.Container.Add(new YahooComponent(560, 400), 1, 1, 0, 0);
        headless.Show();
        applet.NotifyFlagsAvatar();
        applet.AvatarList.CurrentAvatar = 4;
        var dialog = new OptionsDialog(headless.Container, applet);
        dialog.Show();

        using (headless.Snapshot())
        {
        }

        Assert.Contains(dialog, headless.Container.Children);
        ClickIn(headless.Container, dialog.DoneButton);
        Assert.Equal(["ChangeAvatar 4"], applet.Calls);
        Assert.DoesNotContain(dialog, headless.Container.Children);
    }

    [Fact]
    public void AllStarLearnMoreOpensTheOrderPage()
    {
        using var host = StartHost("allstar_order_url", "http://example.com/allstar");
        var opened = new List<string>();
        ClientPlatform.OpenUrl = opened.Add;

        try
        {
            using var headless = new Headless();
            headless.Container.Add(new YahooComponent(420, 160), 1, 1, 0, 0);
            headless.Show();
            var dialog = new AllStarDialog(host.Applet, headless.Container, "members only");

            using (headless.Snapshot())
            {
            }

            ClickIn(headless.Container, dialog.LearnMoreButton);
            Assert.Equal(["http://example.com/allstar"], opened);
            Assert.DoesNotContain(dialog, headless.Container.Children);
            dialog = new AllStarDialog(host.Applet, headless.Container, "members only");

            using (headless.Snapshot())
            {
            }

            ClickIn(headless.Container, dialog.CancelButton);
            Assert.Single(opened);
            Assert.DoesNotContain(dialog, headless.Container.Children);
        }
        finally
        {
            ClientPlatform.OpenUrl = null;
        }
    }
}
