using System.Collections.Generic;
using System.Linq;
using Xunit;
using YPool.Client.Drawing;
using YPool.Client.Table;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Tests;

/// <summary>The table window controls' behaviour: clicks reach the right table methods, seats, chat commands, the save / cancel request flow and the table dialogs.</summary>
[Collection("windows")]
public class TableBehaviourTests
{
    private static FakeGamesTable NewTable(RoomTestHost host, Dictionary<string, string>? props = null)
    {
        PoolTopMessageOverlay.NextMessageIndex = 0;
        var background = new RgbColor(0x679566);
        FakeGamesTable.SeatPlace[] seats = [new(169, 69, background), new(449, 69, background)];
        var table = new FakeGamesTable(host.Applet, 1, props ?? GalleryTableTests.Props("table"), (603, 359, new RgbColor(0x143113)), (90, 68), seats);
        host.Paint(table.Listener<TableTitle>()!.Frame!);
        Assert.Equal(["ApplyTableColorSelection 0"], table.Calls);
        table.Sent.Clear();
        table.Calls.Clear();

        return table;
    }

    private static void Action(YahooComponent component, object? argument = null) => component.DoEvent(new ActionEvent(component, argument));

    private static IEnumerable<YahooComponent> Descendants(YahooComponent component)
    {
        yield return component;

        if (component is YahooControl control)
        {
            foreach (var child in control.Children.ToList())
            {
                foreach (var descendant in Descendants(child))
                {
                    yield return descendant;
                }
            }
        }
    }

    private static YahooButton Button(YahooComponent root, string caption) =>
        Descendants(root).OfType<YahooButton>().First(button => Descendants(button).OfType<YahooLabel>().Any(label => label.Caption == caption));

    private static T? Dialog<T>(FakeGamesTable table) where T : YahooComponent => table.Container.Children.OfType<T>().LastOrDefault();

    private static void Click(FakeGamesTable table, YahooComponent component, ModifierKeys modifiers = ModifierKeys.None)
    {
        var container = table.Listener<TableTitle>()!.Frame!.Container!;
        var x = component.GetWorldLeft(container) + component.Width / 2;
        var y = component.GetWorldTop(container) + component.Height / 2;
        container.DispatchEvent(new MouseEvent(container, 100000, MouseEventKind.Down, x, y, modifiers));
        container.DispatchEvent(new MouseEvent(container, 100100, MouseEventKind.Up, x, y, modifiers));
    }

    [Fact]
    public void SitButtonsAskToSitInTheirSeat()
    {
        using var host = GalleryTableTests.NewHost(false);
        var table = NewTable(host);
        Click(table, table.Sits[1]!.SitButton);
        Click(table, table.Sits[0]!.SitButton);
        Assert.Equal(["T 1", "T 0"], table.Sent);
    }

    [Fact]
    public void SeatNameAndAvatarClicks()
    {
        using var host = GalleryTableTests.NewHost(false);
        var table = NewTable(host);
        table.DoSit(0, 2, host.Applet.Ids["me"]);
        host.Paint(table.Listener<TableTitle>()!.Frame!);

        var seat = table.Sits[0]!;
        Assert.Equal(1, seat.SitCard.Card);
        Assert.Equal("me", seat.NameLabel.GetLine(0));

        Click(table, seat.NameLabel);
        Click(table, seat.Image);
        Click(table, seat.Image, ModifierKeys.Meta);
        Assert.Equal(["HandleInformation 0", "ChangeAvatar 0 False", "ChangeAvatar 0 True"], table.Calls);
        // Our own seat: the other seat's Sit button is disabled.
        Assert.False(table.Sits[1]!.SitButton.IsEnabled);
    }

    [Fact]
    public void ChatBoxSendsTextAndCommands()
    {
        using var host = GalleryTableTests.NewHost(false);
        var table = NewTable(host);
        var chat = table.Container.ChatTextBox!;

        chat.SetText("hello");
        Action(chat, "hello #1 ## #");
        Assert.Equal("", chat.GetText());

        Action(chat, "/auto");
        Action(chat, "/boot all");
        table.MySitIndex = 0;
        Action(chat, "/force forfeit now");

        Assert.Equal(["C hello ?1 # ?", "A", "{ 1"], table.Sent);
        Assert.Equal(["BootAll"], table.Calls);
    }

    [Fact]
    public void TranslateMessageEscapesHashCodes()
    {
        Assert.Equal("a?b#c?", TableControlContainer.TranslateMessage("a#b##c#"));
        Assert.Equal("plain", TableControlContainer.TranslateMessage("plain"));
    }

    [Fact]
    public void HubButtonsGoToTheTable()
    {
        using var host = GalleryTableTests.NewHost(false);
        var table = NewTable(host);
        Action(table.StartGameButton);
        Action(table.InviteButton);
        Action(table.BootButton);
        table.ChangePrivacyComboBox.Select(2);
        Action(table.ChangePrivacyComboBox);
        Assert.Equal(["B", "% 2"], table.Sent);
        Assert.Equal(["Hub Invite", "Hub Boot"], table.Calls);
        // Stand Up while seated before the first game finished: SaveCancel stops it with the quit confirmation.
        table.DoSit(0, 2, host.Applet.Ids["me"]);
        Action(table.StandButton);
        Assert.DoesNotContain("D", table.Sent);
        Assert.NotNull(Dialog<AbortGameDialog>(table));
        table.FinishedGameCount = 1;
        Action(table.StandButton);
        Assert.Contains("D", table.Sent);
    }

    [Fact]
    public void ResignAsksFirst()
    {
        using var host = GalleryTableTests.NewHost(false);
        var table = NewTable(host);
        table.DoSit(0, 2, host.Applet.Ids["me"]);

        Action(table.ResignButton);
        var dialog = table.ResignDialog!;
        Action(table.ResignButton); // only one question at a time
        Assert.Single(table.Container.Children.OfType<YesNoDialog>());

        Action(Button(dialog, host.Applet.LookupString(0x66500041)));
        Assert.Null(table.ResignDialog);
        Assert.Equal(["{ 0"], table.Sent);
        Assert.Empty(table.Container.Children.OfType<YesNoDialog>());
    }

    [Fact]
    public void SoundAndPlayerListAndPoolPanels()
    {
        using var host = GalleryTableTests.NewHost(false);
        var table = NewTable(host);

        table.SoundCheckBox.SetChecked(true);
        Action(table.SoundCheckBox);
        Assert.Equal("1", host.Applet.GetIdProperty("games_common_sound"));

        var item = table.Container.IdList.Add("cue_ball_kate", host.Applet.Ids["cue_ball_kate"]);
        table.Container.IdList.CanvasMouseDown(new MouseEvent(null, 0, MouseEventKind.Down, 0, 0), 5, 2);
        Action(table.Container.IdList);
        Assert.Contains("Information cue_ball_kate", table.Calls);
        _ = item;

        table.Calls.Clear();
        table.GhostStyleComboBox.Select(1);
        Action(table.GhostStyleComboBox);
        table.TableColorComboBox.Select(4);
        Action(table.TableColorComboBox);
        Assert.Equal(["ApplyGhostStyleSelection 1", "ApplyTableColorSelection 4"], table.Calls);
        // Adjust toggles the cue popup; a click elsewhere in the content hides it.
        Assert.Same(table.CueControlEditor, table.CueControlPanel);
        Action(table.CueControlsButton);
        Assert.True(table.IsCueControlPanelVisible);
        table.Container.DoEvent(new MouseEvent(table.Container.StatusLabel, 0, MouseEventKind.Down, 5, 5));
        Assert.False(table.IsCueControlPanelVisible);
        // "Custom" shows the colour popup, which a click elsewhere hides.
        table.TableColorComboBox.Select(FakeGamesTable.TableColorNames.Length - 1);
        Action(table.TableColorComboBox);
        Assert.True(table.IsCustomTableColorPanelVisible);
        table.Container.DoEvent(new MouseEvent(table.Container.StatusLabel, 0, MouseEventKind.Down, 5, 5));
        Assert.False(table.IsCustomTableColorPanelVisible);
    }

    [Fact]
    public void CancelRequestFlow()
    {
        using var host = GalleryTableTests.NewHost(false);
        var table = NewTable(host);
        var saveCancel = table.Listener<SaveCancel>()!;
        // Watching: logged, no question.
        Assert.True(saveCancel.HandleParseData((byte)'=', new WireReader(new byte[] { 1, 1 })));
        Assert.Null(saveCancel.AcceptAndSaveDialog);
        Assert.False(saveCancel.HandleParseData((byte)'c', new WireReader(new byte[] { 1 })));
        table.DoSit(0, 2, host.Applet.Ids["me"]);
        table.DoSit(1, 5, host.Applet.Ids["Sharpshooter"]);
        // Our own request: no question.
        saveCancel.HandleParseData((byte)'=', new WireReader(new byte[] { 0, 0 }));
        Assert.Null(saveCancel.AcceptOnlyDialog);

        saveCancel.HandleParseData((byte)'=', new WireReader(new byte[] { 1, 1 }));
        var save = saveCancel.AcceptAndSaveDialog!;
        saveCancel.HandleParseData((byte)'=', new WireReader(new byte[] { 1, 1 }));
        Assert.Same(save, saveCancel.AcceptAndSaveDialog);
        Action(Button(save, host.Applet.LookupString(0x66500041)));
        Assert.Null(saveCancel.AcceptAndSaveDialog);

        saveCancel.HandleParseData((byte)'=', new WireReader(new byte[] { 1, 0 }));
        Action(Button(saveCancel.AcceptOnlyDialog!, host.Applet.LookupString(0x66500042)));
        Assert.Null(saveCancel.AcceptOnlyDialog);

        Assert.Equal(["X 1 1", "X 0 0"], table.Sent);
        Assert.Empty(table.Container.Children.OfType<YesNoDialog>());
    }

    [Fact]
    public void AbortDialogButtons()
    {
        using var host = GalleryTableTests.NewHost(false);
        var table = NewTable(host);
        table.DoSit(0, 2, host.Applet.Ids["me"]);
        // Quit (the frame's default action) while seated: the quit confirmation instead of leaving.
        Action(table.QuitButton);
        var dialog = Dialog<AbortGameDialog>(table)!;
        Assert.False(table.Left);
        Assert.Null(dialog.QuitAndSaveButton);
        Action(dialog.QuitAndCancelButton);
        Assert.Equal(["! 0"], table.Sent);
        Assert.Null(Dialog<AbortGameDialog>(table));

        table.Saveable = true;
        dialog = new AbortGameDialog(table);
        Action(dialog.QuitAndSaveButton!);
        dialog = new AbortGameDialog(table);
        Action(dialog.NeverMindButton);
        dialog = new AbortGameDialog(table);
        Action(dialog.QuitAndForfeitButton);

        Assert.Equal(["! 0", "! 1", "{ 0"], table.Sent);
        Assert.True(table.Left);
        Assert.Null(Dialog<AbortGameDialog>(table));
    }

    [Fact]
    public void ForceForfeitWhenTheOpponentLeavesOnTheirTurn()
    {
        using var host = GalleryTableTests.NewHost(false);
        var table = NewTable(host);
        var saveCancel = table.Listener<SaveCancel>()!;
        table.DoSit(0, 2, host.Applet.Ids["me"]);
        table.DoSit(1, 5, host.Applet.Ids["Sharpshooter"]);

        table.Game.Running = true;
        table.Game.CurrentTurn = 1;
        saveCancel.HandleStand(1);

        var dialog = Dialog<ForceForfeitDialog>(table)!;
        Assert.Equal(1, dialog.CurrentTurn);
        Assert.Contains(host.Applet.LookupString(0x66500098), dialog.WaitForLabel.Caption);

        Action(dialog.ForceForfeitButton);
        Assert.Equal(["{ 1"], table.Sent);
        Assert.Null(Dialog<ForceForfeitDialog>(table));
        // While the clock runs: just a message.
        table.Ticking = true;
        saveCancel.HandleStand(1);
        Assert.NotNull(Dialog<OkDialog>(table));
        Assert.Null(Dialog<ForceForfeitDialog>(table));
        // The clock of the player whose turn it is ran out.
        saveCancel.HandleTick(0);
        dialog = Dialog<ForceForfeitDialog>(table)!;
        Action(dialog.CancelButton);
        saveCancel.HandleTick(0);
        Action(Dialog<ForceForfeitDialog>(table)!.WaitButton);
        Assert.Equal(["{ 1", "X 1 0"], table.Sent);
        // "ff": forfeits can't be forced.
        using var host2 = GalleryTableTests.NewHost(false);
        var secondTable = NewTable(host2, new() { ["eightBallGame"] = "", ["rd"] = "", ["ff"] = "" });
        secondTable.DoSit(0, 2, host2.Applet.Ids["me"]);
        secondTable.Game.Running = true;
        secondTable.Game.CurrentTurn = 1;
        secondTable.Listener<SaveCancel>()!.HandleTick(0);
        Assert.Null(Dialog<ForceForfeitDialog>(secondTable));
    }

    [Fact]
    public void FrameTitleFocusAndSize()
    {
        using var host = GalleryTableTests.NewHost(false);
        var table = NewTable(host);
        var frame = table.Listener<TableTitle>()!.Frame!;

        Assert.Equal((693, 533), frame.Size);
        Assert.Contains(frame, host.Windows.VisibleFrames);

        table.DoChangeHost("cue_ball_kate");
        Assert.Equal("Game: Yahoo Pool - Room: Beginner Lounge - Table: 1 - Host: cue_ball_kate", frame.Title);

        frame.HandleEvent(new FocusEvent(frame, gained: false));
        frame.HandleEvent(new FocusEvent(frame, gained: true));
        Assert.Equal(["1", "0"], table.Sent);
        // Watching: Quit leaves; closing the table closes the window.
        Action(table.QuitButton);
        Assert.True(table.Left);
        Assert.DoesNotContain(frame, host.Windows.VisibleFrames);
        table.Listener<TableTitle>()!.HandleClose();
        Assert.True(frame.IsDisposed);
    }

    [Fact]
    public void OverlayPicksAMessageAndFillsTheTop()
    {
        var content = new YahooComponent(693, 400);
        PoolTopMessageOverlay.NextMessageIndex = 5;
        var overlay = new PoolTopMessageOverlay(content, 64);
        Assert.Equal(PoolTopMessageOverlay.Messages[5], overlay.Message);
        Assert.Null(PoolTopMessageOverlay.NextMessageIndex);
        Assert.Contains(new PoolTopMessageOverlay(content, 64).Message, PoolTopMessageOverlay.Messages);
        Assert.Equal(200, PoolTopMessageOverlay.Messages.Length);
        Assert.Equal((693, 64), (overlay.GetPreferredWidth(), overlay.GetPreferredHeight()));
    }
}
