using System;
using System.Linq;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Client.Core.Text;
using YPool.Client.Room;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;
using YPool.Data;
using YPool.Server.Rooms;

namespace YPool.Client.Tests;

/// <summary>A screen that is out of the room, or can't get in: that it notices, that it says so, and that there is a way back.</summary>
[Collection("windows")]
public class ComingBackTests
{
    private const string RoomName = "beginner_lounge";

    private static string Status(RoomApplet applet) => applet.ConnectionStatusLabel.FirstLine;

    private static ClientSession? OnTheServer(SimulatedRoom room, string name) => room.Lobby.FindRoom(RoomName)!.GetId(name);

    /// <summary>The messages on the screen, in their own windows or over the room.</summary>
    private static string Messages(SimulatedRoom room, RoomApplet applet) => string.Join("\n",
        room.Windows.VisibleFrames.OfType<OkFrame>().Where(frame => frame.Container!.Processor == applet.Processor).Select(frame => Pointer.Text(frame.Container!))
            .Concat(applet.Container.Children.OfType<OkDialog>().Select(Pointer.Text)));

    private static void AssertOut(RoomApplet applet)
    {
        Assert.Equal(3, applet.ConnectionState);
        Assert.Equal(applet.LookupString(TextId.Disconnected), Status(applet));
        Assert.NotNull(applet.ReconnectButton);
        Assert.Null(SimulatedRoom.WindowOf(applet));
    }

    private static void AssertIn(SimulatedRoom room, RoomApplet applet)
    {
        Assert.True(applet.IsConnected);
        Assert.Contains(applet.MyId!, Status(applet));
        Assert.Null(applet.ReconnectButton);
        Assert.False(OnTheServer(room, applet.MyId!)!.IsClosed);
    }

    // ---- noticing ----

    [Fact]
    public void ADeadLineIsNoticedByBothSidesAndTheScreenComesBack()
    {
        using var room = new SimulatedRoom();
        var alice = room.Enter("alice");
        room.Connections[0].IsDead = true;
        room.IsUnreachable = true;

        room.RunUntil(() => !alice.IsConnected, "alice's screen notices", 35_000);
        AssertOut(alice);
        room.RunUntil(() => OnTheServer(room, "alice") is null, "the server notices", 15_000);

        room.IsUnreachable = false;
        room.RunUntil(() => alice.IsConnected, "alice is back", 31_000);
        room.RunFor(300);
        AssertIn(room, alice);
        Assert.Equal(2, room.Connections.Count);
    }

    [Fact]
    public void AQuietPlayerIsLeftAlone()
    {
        using var room = new SimulatedRoom();
        var alice = room.Enter("alice");
        room.Wait(600);
        AssertIn(room, alice);
        Assert.Single(room.Connections);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void APageThatWakesUpWaitsForOneMoreSignOfLifeFirst(bool isAlive)
    {
        using var room = new SimulatedRoom();
        var alice = room.Enter("alice");
        room.Asleep.Add(alice);
        room.Connections[0].IsDead = !isAlive;
        room.Wait(600);
        room.Asleep.Clear();
        room.RunFor(300);
        Assert.Single(room.Connections);

        room.RunFor(20_000);
        AssertIn(room, alice);
        Assert.Equal(isAlive ? 1 : 2, room.Connections.Count);
    }

    // ---- trying again ----

    [Fact]
    public void AScreenKeepsTryingMoreAndMoreSlowly()
    {
        using var room = new SimulatedRoom();
        var alice = room.Enter("alice");
        room.Wait(61);
        room.IsUnreachable = true;
        room.Attempts.Clear();
        var start = room.Now;
        room.Connections[0].End();
        room.RunFor(130_000);

        var waits = room.Attempts.Zip(room.Attempts.Prepend(start).ToList(), (now, before) => (now - before + 500) / 1000).ToList();
        Assert.Equal([0, 1, 2, 5, 10, 20, 30, 30, 30], waits);
        AssertOut(alice);

        // An hour later too.
        room.Wait(3600);
        room.IsUnreachable = false;
        room.RunFor(31_000);
        AssertIn(room, alice);

        // Once we are settled, the next time is a new matter.
        room.Wait(61);
        room.Attempts.Clear();
        room.Connections[^1].End();
        room.RunFor(300);
        Assert.Single(room.Attempts);
        AssertIn(room, alice);
    }

    [Fact]
    public void TheButtonTriesAtOnce()
    {
        using var room = new SimulatedRoom();
        var alice = room.Enter("alice");
        room.IsUnreachable = true;
        room.Connections[0].End();
        room.RunFor(70_000);
        room.IsUnreachable = false;
        Pointer.Click(alice.ReconnectButton!);
        room.RunFor(500);
        AssertIn(room, alice);
    }

    [Fact]
    public void AScreenThatNeverGotInSaysSoOnceAndKeepsTrying()
    {
        using var room = new SimulatedRoom();
        room.IsUnreachable = true;
        var alice = room.Start("alice");
        room.RunFor(100_000);
        Assert.Single(alice.Container.Children.OfType<OkDialog>());
        Assert.NotNull(alice.ReconnectButton);

        room.IsUnreachable = false;
        room.RunFor(31_000);
        AssertIn(room, alice);
        Assert.Empty(alice.Container.Children.OfType<OkDialog>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AScreenThatComesBackByItselfDoesNotThrowOutTheOneTheirPlayerWentOnWith(bool hasBeenIn)
    {
        using var room = new SimulatedRoom();
        RoomApplet phone;

        if (hasBeenIn)
        {
            phone = room.Enter("alice");
            room.Connections[0].IsDead = true;
        }
        else
        {
            room.IsUnreachable = true;
            phone = room.Start("alice");
            room.RunFor(300);
            room.IsUnreachable = false;
        }

        room.Asleep.Add(phone);
        var desk = room.Enter("alice");
        room.Wait(120);
        room.Asleep.Clear();
        room.RunFor(40_000);

        AssertIn(room, desk);
        AssertOut(phone);
        Assert.Contains("on another screen", Messages(room, phone));
        var attempts = room.Attempts.Count;
        room.RunFor(100_000);
        Assert.Equal(attempts, room.Attempts.Count);

        // The player themself may, and then the other one keeps away.
        Pointer.Click(phone.ReconnectButton!);
        room.RunFor(100_000);
        AssertIn(room, phone);
        AssertOut(desk);
        Assert.Equal(attempts + 1, room.Attempts.Count);
    }

    [Fact]
    public void ALineThatBreaksWhileSigningInAgainIsOnlyAnotherLostLine()
    {
        using var room = new SimulatedRoom();
        var alice = room.Enter("alice");
        room.Connections[0].End();

        // Each of the next three breaks as well, a little further on.
        for (var connection = 1; connection <= 3; connection++)
        {
            room.RunUntil(() => room.Connections.Count > connection, "another try");
            room.RunFor(connection * 80);
            Assert.False(alice.IsConnected);
            room.Connections[connection].End();
        }

        room.RunFor(11_000);
        AssertIn(room, alice);
        Assert.Empty(room.Logins[alice].Calls);
    }

    /// <summary>What was changed in it is saved as its window closes, and by then there is no line to send it over.</summary>
    [Fact]
    public void AnOpenSettingsPanelKeepsNobodyOut()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, new TableOptions { Rated = false }, "alice", "bob");
        var window = table.WindowOf("alice");
        window.SetCueControlPanelVisible(true);
        window.HandleCueControlChange(5, 50, 600, 700);
        room.Connections[0].End();
        room.RunFor(2_000);
        AssertIn(room, window.Applet);
    }

    /// <summary>The server takes longer than the screen to notice a dead line: their own screen is still there when they are back.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AScreenIsNotKeptOutByItself(bool isClicked)
    {
        using var room = new SimulatedRoom();
        var alice = room.Enter("alice");
        room.Connections[0].IsDead = true;
        room.IsUnreachable = true;
        room.RunUntil(() => !alice.IsConnected, "alice's screen notices", 35_000);

        if (isClicked)
        {
            Pointer.Click(alice.ReconnectButton!);
        }

        room.RunFor(200);
        Assert.NotNull(OnTheServer(room, "alice"));
        room.IsUnreachable = false;
        room.RunFor(6_000);
        AssertIn(room, alice);
    }

    /// <summary>The server lets them in, but its answer is lost with the line. Then the next try is by the same screen.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAnswerThatIsLostKeepsNobodyOut(bool hasBeenIn)
    {
        using var room = new SimulatedRoom();
        RoomApplet alice;

        if (hasBeenIn)
        {
            alice = room.Enter("alice");
            room.IsUnreachable = true;
            room.Connections[0].End();
            room.RunFor(100);
            room.IsUnreachable = false;
            Pointer.Click(alice.ReconnectButton!);
        }
        else
        {
            alice = room.Start("alice");
        }

        room.RunUntil(() => OnTheServer(room, "alice") is not null, "alice on the server");
        room.Connections[^1].Cut();
        Assert.False(alice.IsConnected);
        room.RunFor(35_000);
        AssertIn(room, alice);

        // Also once the server has given the lost one up.
        room.Connections[^1].IsDead = true;
        room.IsUnreachable = true;
        room.RunFor(60_000);
        room.IsUnreachable = false;
        room.RunFor(31_000);
        AssertIn(room, alice);
    }

    [Fact]
    public void TheButtonDuringASignInStartsAfresh()
    {
        using var room = new SimulatedRoom();
        room.Enter("bob");
        var alice = room.Enter("alice");
        room.Connections[1].End();
        room.RunUntil(() => room.Connections.Count == 3, "another try");

        // It has sent its login, and the answer is on its way.
        room.RunUntil(() => OnTheServer(room, "alice") is not null, "alice on the server");
        Assert.False(alice.IsConnected);
        Pointer.Click(alice.ReconnectButton!);
        room.RunFor(1_000);
        AssertIn(room, alice);
        Assert.Equal(2, alice.IdList.Items.Count);
        Assert.Equal(4, room.Connections.Count);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(150)]
    [InlineData(240)]
    public void WhoeverLeavesWhileSigningInIsNotLeftBehind(int after)
    {
        using var room = new SimulatedRoom();
        var alice = room.Start("alice");
        room.RunFor(after);
        Assert.False(alice.IsConnected);
        alice.CloseRoom();
        room.RunFor(1_000);
        Assert.Null(OnTheServer(room, "alice"));
    }

    [Fact]
    public void LeavingTheRoomSavesWhatWasChangedInAnOpenPanel()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, new TableOptions { Rated = false }, "alice", "bob");
        var window = table.WindowOf("alice");
        window.SetCueControlPanelVisible(true);
        window.HandleCueControlChange(5, 50, 600, 700);
        window.Applet.CloseRoom();
        room.RunFor(500);

        var again = room.Enter("alice");
        Assert.Equal("50", again.IdProperties["pool_cue_max"]);
    }

    /// <summary>Where the table takes the room's place, the room is back once the table is gone, with the button to come back.</summary>
    [Fact]
    public void ATableInPlaceOfTheRoomGoesWithItsLine()
    {
        using var room = new SimulatedRoom();
        var alice = room.Enter("alice", null, ("yahoo.games.nopopuptables", "true"));
        var table = new SimulatedTable(room, new TableOptions { Rated = false }, alice);
        room.RunFor(300);
        var shown = table.WindowOf("alice").GetTableControlContainer();
        Assert.Contains(shown, alice.Container.Children);
        room.IsUnreachable = true;
        room.Connections[0].End();
        room.RunFor(300);
        AssertOut(alice);
        Assert.DoesNotContain(shown, alice.Container.Children);
    }

    /// <summary>What is written while there is no line stays where it is, to be sent once there is one.</summary>
    [Fact]
    public void WhatIsSaidWithoutALineIsNotLost()
    {
        using var room = new SimulatedRoom();
        var bob = room.Enter("bob");
        var alice = room.Enter("alice");
        bob.PrivateChat("alice", "hello");
        room.RunFor(200);
        var window = alice.PrivateChatTable["bob"];
        room.IsUnreachable = true;
        room.Connections[1].End();
        room.RunFor(100);

        window.MessageTextBox.SetText("are you there?");
        Pointer.Click(window.SendButton);
        alice.ChatTextBox.SetText("anybody?");
        alice.ChatTextBox.DoEvent(new ActionEvent(alice.ChatTextBox, "anybody?"));
        room.RunFor(100);
        Assert.Equal("are you there?", window.MessageTextBox.GetText());
        Assert.Equal("anybody?", alice.ChatTextBox.GetText());

        room.IsUnreachable = false;
        room.RunFor(5_000);
        Pointer.Click(window.SendButton);
        room.RunFor(200);
        Assert.Equal("", window.MessageTextBox.GetText());
        Assert.Contains(bob.PrivateChatTable["alice"].ChatList.Items, item => item.Cells[0].Contains("are you there?", StringComparison.Ordinal));
    }

    // ---- a sign-in that is refused ----

    [Fact]
    public void AfterARefusedSignInTheScreenComesBackAsBefore()
    {
        using var room = new SimulatedRoom();
        var alice = room.Enter("alice");
        room.Database.Accounts["alice"].Token = "a newer one";
        room.Connections[0].End();
        room.RunFor(2_000);
        Assert.True(room.Logins[alice].Open);

        // They think better of it, and then again.
        room.Logins[alice].HideDialog();
        room.Logins[alice].Cancel();
        Pointer.Click(alice.ReconnectButton!);
        Assert.True(room.Logins[alice].Open);
        SignIn(alice, "a newer one");
        room.RunFor(500);
        AssertIn(room, alice);

        room.Connections[^1].End();
        room.RunFor(2_000);
        AssertIn(room, alice);
    }

    [Fact]
    public void WhoeverCancelsTheFirstSignInHasAWayBackToo()
    {
        using var room = new SimulatedRoom();
        var alice = room.Start("alice", null, ("ycookie", "undefined"));
        room.RunFor(300);
        Assert.True(room.Logins[alice].Open);
        Assert.Null(alice.ReconnectButton);

        room.Logins[alice].HideDialog();
        room.Logins[alice].Cancel();
        room.RunFor(100);
        Pointer.Click(alice.ReconnectButton!);
        Assert.True(room.Logins[alice].Open);
    }

    private static void SignIn(RoomApplet applet, string token)
    {
        ((IAppletLoginHost)applet).UseCredentials(GameCredentials.For("alice", token));
        ((IAppletLoginHost)applet).ConnectToServer();
    }

    // ---- being shown out ----

    [Fact]
    public void WhoeverComesInOnAnotherScreenIsToldSoOnThisOne()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, new TableOptions { Rated = false }, "alice", "bob");
        table.Start();
        var first = table.WindowOf("alice").Applet;
        var second = room.Enter("alice");
        room.RunFor(100_000);

        AssertOut(first);
        Assert.Contains("A new connection has established with your login", Messages(room, first));
        AssertIn(room, second);
    }

    [Fact]
    public void AClosedSessionIsNoticedEvenIfNobodySaysWhy()
    {
        using var room = new SimulatedRoom();
        var alice = room.Enter("alice");
        OnTheServer(room, "alice")!.Close();
        room.RunUntil(() => !alice.IsConnected, "alice's screen notices", 1_000);
        AssertOut(alice);
        room.RunFor(2_000);
        AssertIn(room, alice);
    }

    [Fact]
    public void WhoeverIsBannedIsToldSoAndLeftToIt()
    {
        using var room = new SimulatedRoom();
        var alice = room.Enter("alice");
        room.Lobby.Ban("alice", BanType.Ban, 5, "cheating", "admin", isOrder: true);
        room.RunFor(60_000);
        AssertOut(alice);
        Assert.Contains("You are banned from the room", Messages(room, alice));
        Assert.Single(room.Connections);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnOldClientIsToldSoAndDoesNotKeepTrying(bool isPage)
    {
        var loads = 0;
        ClientPlatform.Reload = isPage ? () => loads++ : null;

        try
        {
            using var room = new SimulatedRoom();
            var alice = room.Enter("alice");
            room.ServerVersion++;
            room.Connections[0].End();
            room.RunFor(100_000);

            AssertOut(alice);
            Assert.Equal(2, room.Connections.Count);
            Assert.Contains(isPage ? "The game has been updated." : "The server needs another version", Messages(room, alice));
            Assert.Equal(isPage ? "Load the page again" : "Reconnect", alice.ReconnectButton!.Caption);
            Pointer.Click(alice.ReconnectButton!);
            room.RunFor(1_000);
            Assert.Equal((isPage ? 1 : 0, isPage ? 2 : 3), (loads, room.Connections.Count));
        }
        finally
        {
            ClientPlatform.Reload = null;
        }
    }

    [Fact]
    public void ARoomThatIsNotThereIsNamed()
    {
        using var room = new SimulatedRoom();
        var alice = room.Start("alice", null, ("room", "corner_pocket"), ("yport", "corner_pocket"));
        room.RunFor(100_000);
        Assert.Contains("The server has no room called corner_pocket.", Messages(room, alice));
        Assert.Single(room.Connections);
        Assert.NotNull(alice.ReconnectButton);
    }
}
