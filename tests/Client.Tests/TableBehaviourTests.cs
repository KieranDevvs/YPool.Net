using System.Linq;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Client.Core.Text;
using YPool.Client.Room;
using YPool.Client.Table;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Tests;

/// <summary>The table window's buttons, seats, chat and settings, on the real server.</summary>
[Collection("windows")]
public class TableBehaviourTests
{
    private static readonly TableOptions Rated = new() { Rated = true };

    private static void Do(YahooComponent component, object? argument = null) => component.DoEvent(new ActionEvent(component, argument));

    /// <summary>Whose information has opened.</summary>
    private static string Information(SimulatedRoom room)
    {
        InformationFrame? shown = null;
        room.RunUntil(() => (shown = room.Windows.VisibleFrames.OfType<InformationFrame>().FirstOrDefault()) is not null, "the information");

        return shown!.IdName;
    }

    private static string LastLine(PoolTableWindow window) => window.Container!.ChatList.Items[^1].Cells[0];

    [Fact]
    public void ASitButtonSeatsWhoeverPressesIt()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, room.Enter("alice"));
        var alice = table.WindowOf("alice");
        var bob = table.Come("bob");
        Assert.True(alice.Sits[0]!.SitButton.IsEnabled && alice.Sits[1]!.SitButton.IsEnabled);

        Pointer.Click(alice.Sits[1]!.SitButton);
        room.RunUntil(() => bob.Client.Seats[1] is not null, "alice sits");

        Assert.Equal(1, alice.MySitIndex);
        Assert.Equal(1, bob.Sits[1]!.SitCard.Card);
        Assert.Equal("alice", bob.Sits[1]!.NameLabel.GetLine(0));

        // One seat each.
        Assert.False(alice.Sits[0]!.SitButton.IsEnabled);
        Assert.True(bob.Sits[0]!.SitButton.IsEnabled);
    }

    [Fact]
    public void ANameOpensItsInformationAndMyOwnPictureChangesWithAClick()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice", "bob");
        var alice = table.WindowOf("alice");
        var bob = table.WindowOf("bob");

        Pointer.Click(alice.Sits[1]!.NameLabel);
        Assert.Equal("bob", Information(room));

        int[] before = [.. alice.Client.SeatAvatars];
        Pointer.Click(alice.Sits[1]!.Image);
        Pointer.Click(alice.Sits[0]!.Image);
        Pointer.Click(alice.Sits[0]!.Image);
        room.RunUntil(() => bob.Client.SeatAvatars[0] != before[0], "bob sees alice's picture", 20_000);
        Assert.Equal([before[0] + 2, before[1]], bob.Client.SeatAvatars.Select(avatar => (int)avatar));

        Pointer.Click(alice.Sits[0]!.Image, ModifierKeys.Meta);
        room.RunUntil(() => bob.Client.SeatAvatars[0] == before[0] + 1, "the one before it", 20_000);
    }

    [Fact]
    public void TheChatBoxSendsWhatIsTypedAndIsEmptiedAgain()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice", "bob");
        var chat = table.WindowOf("alice").Container!.ChatTextBox!;

        chat.SetText("hello");
        Do(chat, "hello #1 ## #");
        Assert.Equal("", chat.GetText());
        room.RunFor(150);

        Assert.Equal("alice: hello ?1 # ?", LastLine(table.WindowOf("alice")));
        Assert.Equal("alice: hello ?1 # ?", LastLine(table.WindowOf("bob")));
    }

    [Fact]
    public void TheHostBootsWhoeverSitsHereFromTheChatBox()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice", "bob");
        table.Come("carol");

        // Only the host may.
        Do(table.WindowOf("bob").Container!.ChatTextBox!, "/boot all");
        room.RunFor(300);
        Assert.Equal(3, table.State.There.Length);

        Do(table.WindowOf("alice").Container!.ChatTextBox!, "/boot all");
        room.RunUntil(() => table.Find("bob") is null, "bob is gone");
        room.RunFor(300);
        Assert.Equal(["alice", "carol"], table.Windows.Select(window => window.MyId));
    }

    [Fact]
    public void TranslateMessageEscapesHashCodes()
    {
        Assert.Equal("a?b#c?", TableControlContainer.TranslateMessage("a#b##c#"));
        Assert.Equal("plain", TableControlContainer.TranslateMessage("plain"));
    }

    [Fact]
    public void TheHostsButtonsInviteBootAndSetWhoMayCome()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice", "bob");
        var alice = table.WindowOf("alice");
        var bob = table.WindowOf("bob");
        Assert.False(bob.InviteButton.IsEnabled || bob.BootButton.IsEnabled || !bob.ChangePrivacyComboBox.Disabled);

        Pointer.Click(alice.InviteButton);
        Assert.True(alice.Applet.InviteFrame.IsVisible);
        alice.Applet.InviteFrame.SetVisible(false);
        Pointer.Click(alice.BootButton);
        Assert.Single(room.Windows.VisibleFrames.OfType<IdFrame>());

        alice.ChangePrivacyComboBox.Select((int)TablePrivacy.Private);
        Do(alice.ChangePrivacyComboBox);
        room.RunUntil(() => bob.State.Privacy == TablePrivacy.Private, "bob sees it");
        Assert.Equal((int)TablePrivacy.Private, bob.ChangePrivacyComboBox.ItemIndex);
    }

    /// <summary>Whoever is at the table already may stay when it is made private, and the host is told that.</summary>
    [Fact]
    public void TheHostIsToldWhatAPrivateTableDoes()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice", "bob");
        var alice = table.WindowOf("alice");
        table.Come("carol");

        alice.ChangePrivacyComboBox.Select((int)TablePrivacy.Private);
        Do(alice.ChangePrivacyComboBox);
        room.RunFor(300);

        Assert.Contains("Whoever is here already may stay.", LastLine(alice));
        Assert.NotNull(table.Find("carol"));
    }

    [Fact]
    public void ResigningIsAskedOnce()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice", "bob");
        var alice = table.WindowOf("alice");
        Assert.False(alice.ResignButton.IsEnabled);
        table.Start();
        Assert.True(alice.ResignButton.IsEnabled);

        Pointer.Click(alice.ResignButton);
        var question = Assert.IsType<ResignDialog>(alice.ResignDialog);
        Do(alice.ResignButton);
        Assert.Same(question, Assert.Single(alice.Container!.Children.OfType<YesNoDialog>()));

        Pointer.Click(Pointer.Button(question, alice.LookupString(TextId.No)));
        Assert.Null(alice.ResignDialog);
        Assert.Empty(alice.Container.Children.OfType<YesNoDialog>());
        room.RunFor(300);
        Assert.True(alice.Client.IsRunning);

        Pointer.Click(alice.ResignButton);
        Pointer.Click(Pointer.Button(alice.ResignDialog!, alice.LookupString(TextId.Yes)));
        room.RunUntil(() => table.Windows.All(window => !window.Client.IsRunning), "the game is over");
        Assert.Equal((0, 1), (room.Database.Accounts["alice"].Wins, room.Database.Accounts["alice"].Losses));
        Assert.Equal((1, 0), (room.Database.Accounts["bob"].Wins, room.Database.Accounts["bob"].Losses));
        Assert.False(alice.ResignButton.IsEnabled);
    }

    [Fact]
    public void SoundAndPlayerListAndPoolPanels()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice", "bob");
        var window = table.WindowOf("alice");
        var container = window.Container!;

        window.SoundCheckBox.SetChecked(false);
        Do(window.SoundCheckBox);
        Assert.Equal("0", window.Applet.GetIdProperty("games_common_sound"));
        window.SoundCheckBox.SetChecked(true);
        Do(window.SoundCheckBox);
        Assert.Equal("1", window.Applet.GetIdProperty("games_common_sound"));

        Pointer.Lay(container);
        container.IdList.CanvasMouseDown(new MouseEvent(null, 0, MouseEventKind.Down, 0, 0), 5, 2);
        Do(container.IdList);
        Assert.Equal(container.IdList.Items[0].Cells[0], Information(room));

        // Adjust toggles the cue popup; a click elsewhere in the content hides it.
        Do(window.CueControlsButton);
        Assert.True(window.IsCueControlPanelVisible);
        container.DoEvent(new MouseEvent(container.StatusLabel, 0, MouseEventKind.Down, 5, 5));
        Assert.False(window.IsCueControlPanelVisible);

        // "Custom" shows the colour popup, which a click elsewhere hides.
        window.TableColorComboBox.Select(window.TableColorComboBox.ItemCount - 1);
        Do(window.TableColorComboBox);
        Assert.True(window.IsCustomTableColorPanelVisible);
        container.DoEvent(new MouseEvent(container.StatusLabel, 0, MouseEventKind.Down, 5, 5));
        Assert.False(window.IsCustomTableColorPanelVisible);
    }

    [Fact]
    public void FrameTitleFocusAndSize()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice", "bob");
        var window = table.WindowOf("alice");
        var bob = table.WindowOf("bob");
        var frame = ((TableTitle)window.Shell).Frame!;

        Assert.Equal((693, 533), frame.Size);
        Assert.Contains(frame, room.Windows.VisibleFrames);
        Assert.Equal("Game: Yahoo Pool - Room: Beginner Lounge - Table: 1 - Host: alice", frame.Title);

        // Whose window is in front is seen in the colour of their name.
        frame.HandleEvent(new FocusEvent(frame, gained: false));
        room.RunFor(300);
        Assert.False(bob.Client.Focused[0]);
        var away = bob.Sits[0]!.NameLabel.GetForeColor();
        frame.HandleEvent(new FocusEvent(frame, gained: true));
        room.RunFor(300);
        Assert.True(bob.Client.Focused[0]);
        Assert.NotEqual(away, bob.Sits[0]!.NameLabel.GetForeColor());

        // Between two games Quit leaves, which closes the window.
        Pointer.Click(window.QuitButton);
        Assert.DoesNotContain(frame, room.Windows.VisibleFrames);
        room.RunUntil(() => frame.IsDisposed, "the window is gone");
        Assert.True(window.IsClosed);
        Assert.Null(bob.Client.Seats[0]);
    }

    [Fact]
    public void BannerFillsTheTop()
    {
        var content = new YahooComponent(693, 400);
        var banner = new TableBanner(content, TableBanner.Image.Height);
        Assert.Equal((693, 64), (banner.GetPreferredWidth(), banner.GetPreferredHeight()));
    }
}
