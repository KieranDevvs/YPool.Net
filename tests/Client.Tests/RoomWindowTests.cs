using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Client.Core.Text;
using YPool.Client.Pool;
using YPool.Client.Room;
using YPool.Client.Table;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Tests;

/// <summary>The room's window, and those about its tables: who is where, what is on offer, invitations and boots.</summary>
[Collection("windows")]
public class RoomWindowTests
{
    private static readonly TableOptions Rated = new() { Rated = true };
    private static readonly TableOptions Unrated = new() { Rated = false };

    private static YahooButton RoomButton(RoomApplet applet, TextId caption) => Pointer.Button(applet.Frame.Container!, applet.LookupString(caption));

    /// <summary>What the message windows of everyone say, the last one last.</summary>
    private static List<string> Messages(SimulatedRoom room) => [.. room.Windows.VisibleFrames.OfType<OkFrame>().Select(frame => Pointer.Text(frame.Container!))];

    private static string LastLine(PoolTableWindow window) => window.Container!.ChatList.Items[^1].Cells[0];

    private static string[] Names(YahooListBox list) => [.. list.Items.Select(item => ((Id)item.Data!).Name).Order(StringComparer.Ordinal)];

    /// <summary>What the room's list of players says about the table somebody is at.</summary>
    private static bool IsShownAt(RoomApplet applet, string name, int table) =>
        applet.GetId(name)!.IdListItem!.Cells.Contains(table.ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>A player's line breaks, and they come back into the room.</summary>
    private static void LoseLine(SimulatedRoom room, RoomApplet applet, int connection)
    {
        room.Connections[connection].End();
        room.RunUntil(() => !applet.IsConnected, "out of the room");
        room.RunUntil(() => applet.IsConnected && applet.MyId is not null, "back in it");
        room.RunFor(300);
    }

    [Theory]
    [InlineData(TablePrivacy.Protected)]
    [InlineData(TablePrivacy.Private)]
    public void AnInvitedPlayerIsOfferedToWatchAndToSit(TablePrivacy privacy)
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice");
        var bob = room.Enter("bob");
        var carol = room.Enter("carol");
        table.WindowOf("alice").Client.SetPrivacy(privacy);
        room.RunFor(300);
        Assert.Equal(privacy == TablePrivacy.Protected, bob.MayWatch(bob.Tables[1]!));
        Assert.False(bob.MayPlay(bob.Tables[1]!, 1));

        table.AppletOf("alice").Invite(1, "bob");
        room.RunFor(300);
        Assert.True(bob.MayWatch(bob.Tables[1]!));
        Assert.True(bob.MayPlay(bob.Tables[1]!, 1));
        Assert.False(carol.MayPlay(carol.Tables[1]!, 1));

        // Also when they have been out of the room since, and without a second invitation.
        var windows = room.Windows.VisibleFrames.OfType<InvitedFrame>().Count();
        LoseLine(room, bob, 1);
        Assert.True(bob.MayWatch(bob.Tables[1]!));
        Assert.True(bob.MayPlay(bob.Tables[1]!, 1));
        Assert.True(room.Windows.VisibleFrames.OfType<InvitedFrame>().Count() < windows || windows == 1);
        table.Sit(1, "bob");
    }

    [Fact]
    public void WhoeverDropsOutIsOffEveryonesListAndOnItOnceWhenTheyAreBack()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice", "bob");
        var carol = room.Enter("carol");
        var bob = table.AppletOf("bob");
        room.Connections[1].End();
        room.RunUntil(() => carol.GetId("bob") is null, "Bob is gone");
        Assert.DoesNotContain(carol.Tables[1]!.Ids, id => id.Name == "bob");
        Assert.DoesNotContain("bob", Names(carol.IdList));

        room.RunUntil(() => bob.MyId == "bob" && bob.IsConnected && carol.GetId("bob") is not null, "Bob is back");
        table.Come(bob);
        room.RunFor(300);
        Assert.Single(carol.Tables[1]!.Ids, id => id.Name == "bob");
        Assert.Single(Names(carol.IdList), "bob");
    }

    [Fact]
    public void AnInvitationGoesWithItsTable()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice");
        var alice = table.AppletOf("alice");
        var bob = room.Enter("bob");
        var carol = room.Enter("carol");
        alice.Invite(1, "bob");
        room.RunFor(300);
        var window = bob.Invitations[1];
        alice.LeaveTable(1);
        room.RunUntil(() => bob.Tables[1] is null, "the table is closed");
        Assert.DoesNotContain(window, room.Windows.VisibleFrames);
        Assert.Empty(bob.Invitations);

        // The next table 1 is another one.
        carol.MakeTable(Unrated);
        room.RunFor(300);
        Assert.Empty(bob.Invitations);
        window.Action(new Toolkit.Input.ActionEvent(window.AcceptButton));
        room.RunFor(300);
        Assert.Equal(["carol"], carol.Tables[1]!.Ids.Select(id => id.Name));
    }

    [Fact]
    public void WhatAPlayerChoseHoldsWhenTheyComeBack()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice");
        var alice = table.AppletOf("alice");
        var bob = room.Enter("bob");
        bob.DeclineAllInvitesCheckBox.SetChecked(true);
        bob.DeclineAllInvites(true);
        bob.IgnoreName("carol");
        room.RunFor(300);
        LoseLine(room, bob, 1);

        alice.Invite(1, "bob");
        room.RunFor(300);
        Assert.Empty(bob.Invitations);
        var session = room.Lobby.FindRoom("beginner_lounge")!.GetId("bob")!;
        Assert.True(session.DeclineAllInvitations);
        Assert.Equal(["carol"], session.IgnoredNames);
    }

    [Theory]
    [InlineData(true, "9-Ball")]
    [InlineData(false, "8-Ball")]
    public void APracticeTableSaysWhichGameItIs(bool isNineBall, string expected)
    {
        using var room = new SimulatedRoom();
        _ = new SimulatedTable(room, new TableOptions { Training = true, NineBall = isNineBall }, "alice");
        var bob = room.Enter("bob");
        Assert.Contains(expected, bob.Tables[1]!.OptionsText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ATableWithoutForfeitsSaysSo()
    {
        using var room = new SimulatedRoom();
        _ = new SimulatedTable(room, new TableOptions { Rated = true, AllowForceForfeit = false }, "alice");
        _ = new SimulatedTable(room, Rated, "carol");
        var bob = room.Enter("bob");
        Assert.Contains("nobody can be made to forfeit", bob.Tables[1]!.OptionsText);
        Assert.DoesNotContain("forfeit", bob.Tables[2]!.OptionsText);
    }

    /// <summary>"bob" and "Bob" are two players.</summary>
    [Fact]
    public void ANameIsTakenAsItIsWritten()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice");
        var lower = room.Enter("bob");
        var upper = room.Enter("Bob");
        table.AppletOf("alice").InviteOrBoot("Bob", 1);
        room.RunFor(300);
        Assert.Empty(lower.Invitations);
        Assert.Single(upper.Invitations);

        table.Come(lower);
        table.Come(upper);
        table.AppletOf("alice").InviteOrBoot("bob", 1 + 256);
        room.RunFor(300);
        Assert.Null(table.Find("bob"));
        Assert.NotNull(table.Find("Bob"));
    }

    [Fact]
    public void ATypedNameThatIsNotHereIsSaidToBe()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice");
        var alice = table.AppletOf("alice");
        alice.InviteOrBoot("nobody", 1);
        Assert.Contains("There is nobody called nobody here.", Assert.Single(Messages(room)));

        // But they can be kept away.
        alice.InviteOrBoot("dave", 1 + 256);
        room.RunFor(300);
        Assert.Single(Messages(room));
        var dave = room.Enter("dave");
        dave.JoinTable(1);
        room.RunFor(300);
        Assert.Null(SimulatedRoom.WindowOf(dave));
    }

    [Fact]
    public void PlayNowPassesOverTablesItMayNotUse()
    {
        using var room = new SimulatedRoom();

        foreach (var name in new[] { "alice", "carol" })
        {
            var table = new SimulatedTable(room, Rated, name);
            table.WindowOf(name).Client.SetPrivacy(TablePrivacy.Private);
        }

        var bob = room.Enter("bob");
        Pointer.Click(RoomButton(bob, TextId.PlayNow));
        room.RunUntil(() => SimulatedRoom.WindowOf(bob) is not null, "a table");
        Assert.Equal(3, SimulatedRoom.WindowOf(bob)!.Number);
        Assert.Empty(Messages(room));
    }

    [Fact]
    public void WhatWouldBeRefusedIsNotOffered()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice", "bob");
        var alice = table.AppletOf("alice");
        var bob = table.AppletOf("bob");
        var carol = room.Enter("carol");
        Assert.True(carol.MayWatch(carol.Tables[1]!));
        Assert.False(alice.MayWatch(alice.Tables[1]!));

        alice.Boot(1, "bob");
        room.RunUntil(() => table.Find("bob") is null, "Bob is off the table");
        room.RunFor(300);
        Assert.False(bob.MayWatch(bob.Tables[1]!));
        Assert.False(bob.MayPlay(bob.Tables[1]!, 1));
        Assert.True(carol.MayPlay(carol.Tables[1]!, 1));

        // The window about a player offers to watch them, where one may.
        foreach (var (applet, mayWatch) in new[] { (bob, false), (carol, true) })
        {
            applet.Information("alice");
            applet.Information("bob");
            room.RunFor(300);
            Assert.Equal(mayWatch, applet.InformationTable["alice"].WatchButton!.IsEnabled);
            Assert.False(applet.InformationTable["bob"].WatchButton is { IsEnabled: true });
        }

        alice.LeaveTable(1);
        room.RunFor(300);
        Assert.False(carol.InformationTable["alice"].WatchButton!.IsEnabled);
    }

    [Fact]
    public void CreateTableIsNotOfferedInAFullRoom()
    {
        using var room = new SimulatedRoom();
        var alice = room.Enter("alice");
        var create = RoomButton(alice, TextId.CreateTable);
        Assert.True(create.IsEnabled);

        // Nobody can open that many at once, so there are many who do.
        var hosts = Enumerable.Range(0, 17).Select(number => room.Enter($"host{number}")).ToArray();

        for (var table = 0; table < RoomRules.TableCount; table++)
        {
            var host = room.Lobby.FindRoom("beginner_lounge")!.GetId(hosts[table % hosts.Length].MyId!)!;
            Assert.Equal(table + 1, room.Tables.Open(host, new TableSettings(GameKind.EightBall, false, false, 0, true), ""));
        }

        room.RunFor(300);
        Assert.True(alice.IsConnected);
        Assert.False(create.IsEnabled);
        hosts[6].LeaveTable(7);
        room.RunFor(300);
        Assert.True(create.IsEnabled);
    }

    [Fact]
    public void WhoeverLeavesOneOfTwoTablesIsShownAtTheOther()
    {
        using var room = new SimulatedRoom();
        var first = new SimulatedTable(room, Rated, "alice");
        var second = new SimulatedTable(room, Rated, "carol");
        var bob = room.Enter("bob");
        first.Come(bob);
        second.Come(bob);
        var alice = first.AppletOf("alice");
        Assert.True(IsShownAt(alice, "bob", 2));
        bob.LeaveTable(2);
        room.RunFor(300);
        Assert.True(IsShownAt(alice, "bob", 1));
    }

    [Fact]
    public void TheHostHearsOfEveryRefusedInvitationAndOfWhichTable()
    {
        using var room = new SimulatedRoom();
        _ = new SimulatedTable(room, Rated, "dave");
        var table = new SimulatedTable(room, Rated, "alice");
        var alice = table.AppletOf("alice");
        var bob = room.Enter("bob");
        table.Come("carol");

        for (var time = 1; time <= 2; time++)
        {
            alice.Invite(2, "bob");
            room.RunFor(300);
            bob.Invitations[2].ReasonTextBox.SetText("busy");
            Pointer.Click(bob.Invitations[2].DeclineButton);
            room.RunFor(300);
            Assert.Equal(time, Messages(room).Count(text => text.Contains("Table 2: bob has declined your invitation", StringComparison.Ordinal) && text.Contains("busy", StringComparison.Ordinal)));
        }

        // Also if she has been out of the room since.
        alice.Invite(2, "bob");
        room.RunFor(300);
        LoseLine(room, alice, 1);
        Pointer.Click(bob.Invitations[2].DeclineButton);
        room.RunFor(300);
        Assert.Equal(3, Messages(room).Count(text => text.Contains("Table 2: bob has declined", StringComparison.Ordinal)));
    }

    [Fact]
    public void ARefusedSeatIsSaidToBe()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice");
        var bob = table.Come("bob");
        var carol = table.Come("carol");

        // Both take it at the same moment.
        bob.Sit(1);
        carol.Sit(1);
        room.RunFor(300);
        Assert.Equal(1, bob.MySitIndex);
        Assert.Equal(-1, carol.MySitIndex);
        Assert.Contains("seat", LastLine(carol), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void NobodyIsAskedToInviteOrBootThemselves()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice", "bob");
        var alice = table.AppletOf("alice");
        alice.OpenInviteFrame(alice.Tables[1]!);
        Assert.Equal(["bob"], Names(alice.InviteList));
        alice.OpenBootFrame(alice.Tables[1]!);
        Assert.Equal(["bob"], Names(BootWindow(room).List));

        // Typing it doesn't help.
        alice.InviteOrBoot("alice", 1 + 256);
        alice.InviteOrBoot("alice", 1);
        room.RunFor(300);
        Assert.Equal("alice", table.WindowOf("alice").Client.Host);
        Assert.Empty(alice.Invitations);
    }

    private static IdFrame BootWindow(SimulatedRoom room) => Assert.Single(room.Windows.VisibleFrames.OfType<IdFrame>(), frame => frame.Table > 256);

    [Fact]
    public void WhoeverIsAtTheTableCanDeclineToSitToo()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice");
        table.Come("bob");
        var bob = table.AppletOf("bob");
        table.AppletOf("alice").Invite(1, "bob");
        room.RunFor(300);
        var window = bob.Invitations[1];
        Assert.StartsWith("Table 1: alice", Pointer.Find<YahooLabel>(window.Container!).First().Caption, StringComparison.Ordinal);
        Pointer.Click(window.DeclineButton);
        room.RunFor(300);
        Assert.Contains("Table 1: bob has declined your invitation", Assert.Single(Messages(room)));
        Assert.NotNull(table.Find("bob"));
    }

    [Fact]
    public void TheBootWindowFollowsItsTable()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice", "bob");
        var alice = table.AppletOf("alice");
        alice.OpenBootFrame(alice.Tables[1]!);
        table.Come("carol");
        room.RunFor(300);
        Assert.Equal(["bob", "carol"], Names(BootWindow(room).List));
        table.AppletOf("carol").LeaveTable(1);
        room.RunFor(300);
        Assert.Equal(["bob"], Names(BootWindow(room).List));

        // Nobody can be booted from a rated game, but they can afterwards.
        table.Start();
        room.RunFor(300);
        Assert.DoesNotContain(room.Windows.VisibleFrames, frame => frame is IdFrame);
        table.WindowOf("bob").Resign();
        room.RunUntil(() => !table.WindowOf("alice").Client.IsRunning, "the game is over");
        alice.OpenBootFrame(alice.Tables[1]!);
        alice.OpenInviteFrame(alice.Tables[1]!);
        room.RunFor(300);
        Assert.Equal(2, room.Windows.VisibleFrames.OfType<IdFrame>().Count());

        // Bob is the host now.
        alice.LeaveTable(1);
        room.RunFor(300);
        Assert.DoesNotContain(room.Windows.VisibleFrames, frame => frame is IdFrame);
    }

    /// <summary>The table's news goes on, with the invitation still in it, until the answer has reached the server.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnAnsweredInvitationIsNotShownAgain(bool accepts)
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice");
        var alice = table.AppletOf("alice");
        var carol = table.Come("carol");
        var bob = room.Enter("bob");
        alice.Invite(1, "bob");
        room.RunFor(300);
        var window = Assert.Single(room.Windows.VisibleFrames.OfType<InvitedFrame>());
        carol.Sit(1);
        room.RunFor(30);
        Pointer.Click(accepts ? window.AcceptButton : window.DeclineButton);
        room.Stepped = () => Assert.Empty(room.Windows.VisibleFrames.OfType<InvitedFrame>());
        room.RunFor(500);
        room.Stepped = null;

        // Another invitation is a new matter.
        if (accepts)
        {
            SimulatedRoom.WindowOf(bob)!.Hide();
            room.RunFor(300);
        }

        alice.Invite(1, "bob");
        room.RunFor(300);
        Assert.Single(room.Windows.VisibleFrames.OfType<InvitedFrame>());
    }

    /// <summary>Whoever is asked for a sign of life may leave before they give it, and so may whoever asked.</summary>
    [Theory]
    [InlineData("alice")]
    [InlineData("bob")]
    public void APingThatIsNeverAnsweredCanBeSentAgain(string leaver)
    {
        using var room = new SimulatedRoom();
        var alice = room.Enter("alice");
        room.Enter("bob");
        alice.Information("bob");
        room.RunFor(300);
        var window = alice.InformationTable["bob"];
        Pointer.Click(window.PingButton);
        Assert.False(window.PingButton.IsEnabled);
        room.IsUnreachable = true;
        room.Connections[leaver == "alice" ? 0 : 1].End();
        room.RunFor(300);
        Assert.True(window.PingButton.IsEnabled);

        // While nobody can be asked, nobody is.
        Pointer.Click(window.PingButton);
        Assert.True(window.PingButton.IsEnabled);
        room.IsUnreachable = false;
        room.RunFor(5_000);
        Pointer.Click(window.PingButton);
        room.RunFor(300);
        Assert.True(window.PingButton.IsEnabled);
        Assert.Contains("net delay", window.PingLabel.Caption);
    }

    [Fact]
    public void AcceptingOneInvitationDeclinesNoOther()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice");
        var alice = table.AppletOf("alice");
        var bob = room.Enter("bob");
        alice.Invite(1, "bob");
        room.RunFor(300);
        alice.Invite(1, "bob");
        room.RunFor(300);
        Pointer.Click(Assert.Single(room.Windows.VisibleFrames.OfType<InvitedFrame>()).AcceptButton);
        room.RunUntil(() => SimulatedRoom.WindowOf(bob) is not null, "Bob at the table");
        room.RunFor(300);
        Assert.Empty(room.Windows.VisibleFrames.OfType<InvitedFrame>());
        Assert.Empty(Messages(room));

        // An invitation to sit closes with the player's place at the table.
        alice.Invite(1, "bob");
        room.RunFor(300);
        Assert.Single(bob.Invitations);
        alice.Boot(1, "bob");
        room.RunFor(300);
        Assert.Empty(bob.Invitations);
    }

    /// <summary>The address says whom to follow, once.</summary>
    [Fact]
    public void AFollowedPlayerIsFollowedOnce()
    {
        using var room = new SimulatedRoom();
        _ = new SimulatedTable(room, Rated, "alice");
        var second = new SimulatedTable(room, Rated, "carol");
        var bob = room.Enter("bob", null, ("follow", "alice"));
        room.RunUntil(() => SimulatedRoom.WindowOf(bob) is { Number: 1 }, "Bob at Alice's table");
        bob.LeaveTable(1);
        room.RunFor(300);
        second.Come(bob);
        second.Sit(1, "bob");
        LoseLine(room, bob, 2);
        room.RunFor(1_000);
        Assert.Null(SimulatedRoom.WindowOf(bob));
    }

    /// <summary>The dictionaries of 19 languages have a translation where the original looked for a "y".</summary>
    [Fact]
    public void NineBallIsOfferedInEveryLanguage()
    {
        foreach (var language in ClientStrings.AvailableLanguages)
        {
            using var host = new RoomTestHost(new Dictionary<string, string> { ["intl_code"] = language });
            host.Applet.Start();
            var dialog = new PoolTableCreatorDialog(host.Applet, host.Applet.Frame.Container!);
            Assert.Equal(language, host.Applet.InternationalCode);
            Assert.True(dialog.NineBallGameCheckBox.IsEnabled && dialog.NineBallTrainingCheckBox.IsEnabled, language);
        }
    }

    /// <summary>A timer that can't be is said to be so, and the dialog stays open until it is one that can.</summary>
    [Theory]
    [InlineData("0")]
    [InlineData("4")]
    [InlineData("")]
    public void ATimerThatCannotBeIsSaidSo(string seconds)
    {
        using var room = new SimulatedRoom();
        var alice = room.Enter("alice");
        var dialog = new PoolTableCreatorDialog(alice, alice.Container);
        dialog.TimerCheckBox.SetChecked(true);
        dialog.TimerTextBox.SetText(seconds);
        Pointer.Click(dialog.StartButton);
        room.RunFor(500);
        Assert.Null(dialog.Options);
        Assert.Empty(SimulatedRoom.WindowsOf(alice));
        var said = Pointer.Find<OkDialog>(alice.Container).Single();
        Assert.Contains("5 to 99", Pointer.Text(said));
        Pointer.Click(Pointer.Button(said, "OK"));

        dialog.TimerTextBox.SetText("30");
        Pointer.Click(dialog.StartButton);
        room.RunFor(500);
        Assert.Equal(30, Assert.Single(SimulatedRoom.WindowsOf(alice)).State.Settings.Timer);
    }

    [Fact]
    public void WithoutAHelpPageThereAreNoButtonsForOne()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice");
        Assert.Null(table.WindowOf("alice").HelpButton);
        var applet = table.AppletOf("alice");
        Assert.DoesNotContain(applet.HelpButton, Pointer.Find<YahooButton>(applet.OptionsDialogBox));
    }

    /// <summary>With small windows the spin ball is beside the game, where a screen that shows the game alone doesn't have it.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheSpinBallIsThereWhereTheGameIsShownAlone(bool isAlone)
    {
        using var room = new SimulatedRoom();
        room.Windows.ShowsGamesAlone = isAlone;
        var alice = room.Enter("alice");
        room.Database.Accounts["bob"] = new() { Name = "bob", Token = "tok-bob" };
        alice.ChangeIdProperty("games_common_smallwindows", "1");
        room.RunFor(300);
        Assert.True(alice.IsSmallWindows());
        var window = new SimulatedTable(room, Unrated, alice).WindowOf("alice");
        Assert.Equal(isAlone, Pointer.Find<English>(window.GameArea!).Any());
    }

    /// <summary>The chat, where it was only said, is out of sight on a phone.</summary>
    [Fact]
    public void ACancelledGameIsSaidOverTheGame()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Unrated, "alice", "bob");
        table.Start(breaker: 0);
        table.WindowOf("alice").Client.RequestCancel(false);
        room.RunFor(300);
        table.WindowOf("bob").Client.AnswerCancel(true);
        room.RunUntil(() => table.Windows.All(window => !window.Client.IsRunning), "the game is over");
        room.RunFor(45);
        var text = table.WindowOf("alice").LookupString(TextId.GameCanceled);
        Assert.All(table.Windows, window => Assert.Contains(text, Pointer.Text(Assert.Single(Pointer.Find<GameOverDialog>(window.Container!)))));
    }

    /// <summary>The host's description, which the list of tables may cut off, is at the table too.</summary>
    [Fact]
    public void WhatTheHostWroteIsAtTheTable()
    {
        using var room = new SimulatedRoom();
        var description = string.Join(' ', Enumerable.Repeat("friendly game", 14));
        var table = new SimulatedTable(room, new TableOptions { Rated = true, Description = description }, "alice");
        var bob = table.Come("bob");
        Assert.Contains(bob.Container!.ChatList.Items, item => item.Cells[0].Contains("friendly game", StringComparison.Ordinal));
    }
}
