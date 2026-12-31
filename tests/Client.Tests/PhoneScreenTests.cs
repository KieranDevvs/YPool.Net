using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using YPool.Client.Phone;
using YPool.Client.Room;

namespace YPool.Client.Tests;

/// <summary>Playing on a phone: only through what its page is told, and what it says back (the real server and rooms).</summary>
[Collection("windows")] // YahooFrame.WindowSystem is global
public sealed class PhoneScreenTests
{
    private static SimulatedRoom PhoneRoom()
    {
        var room = new SimulatedRoom();
        room.Windows.HasPhoneScreen = true;
        room.Windows.ShowsGamesAlone = true;

        return room;
    }

    private static FakePhonePage Enter(SimulatedRoom room, string name)
    {
        var page = new FakePhonePage(room, room.Enter(name));
        page.Screen.Show();
        room.Stepped += () => page.Screen.Tick(room.Now);

        return page;
    }

    private static (FakePhonePage Host, FakePhonePage Guest) StartGame(SimulatedRoom room, int seconds = 0)
    {
        var host = Enter(room, "alice");
        var guest = Enter(room, "bob");
        host.Use(host.State.Room!.CreateTable);
        var rated = host.Find("Rated game.");

        if (rated.IsOn)
        {
            host.Use(rated);
        }

        if (seconds > 0)
        {
            host.Use(host.Find("Shot timer"));
            host.Use(host.State.Sheets[^1].Items.First(item => item.Kind == PhoneItemKind.TextBox), $"{seconds}");
        }

        host.Use(host.Find("Start"));
        room.RunUntil(() => host.State.Table is not null, "the table");
        host.Use(host.Table.Seats.First(seat => seat.Sit is not null).Sit!);
        room.RunUntil(() => host.Table.Seats.Any(seat => seat.Player is { IsMe: true }), "in the seat");
        room.RunUntil(() => guest.State.Room!.Tables is [{ Join: not null }], "a seat to take");
        guest.Screen.Do("join", $"{guest.State.Room!.Tables[0].Number}", $"{guest.State.Room.Tables[0].Join}");
        room.RunUntil(() => guest.State.Table?.Start is not null && host.Table.Start is not null, "both sitting");
        host.Use(host.Table.Start!); // unrated: one of them is enough
        room.RunUntil(() => host.Table.MayAim || guest.Table.MayAim, "the first shot");

        return (host, guest);
    }

    [Fact]
    public void TheRoomIsOnThePage()
    {
        using var room = PhoneRoom();
        var page = Enter(room, "alice");
        Enter(room, "bob");
        room.RunFor(300);

        Assert.Equal(PhoneScreenKind.Room, page.State.Screen);
        Assert.Equal(["alice", "bob"], page.State.Room!.Players.Select(player => player.Name).Order(StringComparer.Ordinal));
        Assert.Equal(("Play Now", "Create Table"), (page.State.Room.PlayNow.Text, page.State.Room.CreateTable.Text));
        Assert.All(page.Words, word => Assert.NotEqual("", word.Value));
        Assert.All(page.Pictures, picture => Assert.StartsWith("data:image/png;base64,", picture.Value, StringComparison.Ordinal));

        page.Screen.Do("say", "", "hello");
        room.RunFor(300);
        Assert.Contains(page.State.Room!.Chat.Lines, line => line is { Text: "alice: hello", Picture: not null });
    }

    [Fact]
    public void NothingNewIsNotTold()
    {
        using var room = PhoneRoom();
        var page = Enter(room, "alice");
        room.RunFor(500);
        var before = page.Tellings;
        room.RunFor(2000);

        Assert.Equal(before, page.Tellings);
    }

    [Fact]
    public void AGameIsPlayedWithTheLargeControls()
    {
        using var room = PhoneRoom();
        var (host, guest) = StartGame(room);
        var (shooter, other) = host.Table.MayAim ? (host, guest) : (guest, host);

        Assert.True(shooter.Table is { IsMyTurn: true, IsPlaying: true });
        Assert.True(other.Table is { IsMyTurn: false, MayAim: false, IsPlaying: true });
        Assert.Equal(shooter.Table.Seats.Select(seat => seat.HasTurn), other.Table.Seats.Select(seat => seat.HasTurn));
        Assert.StartsWith("Slide a finger", shooter.Table.Status, StringComparison.Ordinal);

        // The mark goes where the finger is, and no further than it can.
        shooter.Screen.Do("spin", "9", "Press 10 -4");
        Assert.Equal((0, 10, -4), shooter.Cue);
        shooter.Screen.Do("spin", "9", "Drag 3 5");
        Assert.Equal((0, 3, 5), shooter.Cue);
        shooter.Screen.Do("spin", "9", "Drag 0 300");
        Assert.Equal((0, 0, 26), shooter.Cue);
        shooter.Screen.Do("spin", "9", "Release 0 0");

        // A pull that is taken away is no shot.
        shooter.Screen.Do("power", "9", "Press 0 0");
        shooter.Screen.Do("power", "9", "Drag 0 55");
        Assert.InRange(shooter.Cue.Pull, 59, 60);
        shooter.Screen.Do("power", "9", "TakeAway 0 0");
        Assert.True(shooter.Table.MayAim);

        shooter.Screen.Do("power", "9", "Press 0 0");
        shooter.Screen.Do("power", "9", "Drag 0 110");
        Assert.InRange(shooter.Cue.Pull, 119, 120);
        shooter.Screen.Do("power", "9", "Release 0 0");
        room.RunFor(300);
        Assert.False(shooter.Table.MayAim);
        room.RunUntil(() => shooter.Table.MayAim || other.Table.MayAim || shooter.State.Sheets.Count > 0 || other.State.Sheets.Count > 0, "the next shot", 60_000);
    }

    [Fact]
    public void NobodyElseMayTouchTheCue()
    {
        using var room = PhoneRoom();
        var (host, guest) = StartGame(room);
        var other = host.Table.MayAim ? guest : host;

        other.Screen.Do("power", "9", "Press 0 0");
        other.Screen.Do("power", "9", "Drag 0 110");
        other.Screen.Do("power", "9", "Release 0 0");
        other.Screen.Do("spin", "9", "Press 10 10");
        other.Screen.Do("key", "left", "down");
        other.Screen.Do("key", "left", "up");
        room.RunFor(500);

        Assert.Equal((0, 0, 0), other.Cue);
        Assert.True((host.Table.MayAim ? host : guest).Table.MayAim);
    }

    [Fact]
    public void TheClockIsShownWhileThereIsOne()
    {
        using var room = PhoneRoom();
        var (host, _) = StartGame(room, seconds: 30);

        Assert.Equal(30, host.Table.SecondsPerShot);
        var before = host.Table.Seconds!.Value;
        room.RunFor(3000);
        Assert.InRange(before - host.Table.Seconds!.Value, 2, 4);
    }

    [Fact]
    public void ResigningAsksFirst()
    {
        using var room = PhoneRoom();
        var (host, guest) = StartGame(room);

        host.Use(host.Table.Ways.First(item => item.Text == "Resign"));
        var sheet = Assert.Single(host.State.Sheets);
        Assert.Contains(sheet.Items, item => item.Kind == PhoneItemKind.Text);
        host.Use(host.Find("No"));
        Assert.Empty(host.State.Sheets);
        Assert.True(host.Table.IsRunning);

        host.Use(host.Table.Ways.First(item => item.Text == "Resign"));
        host.Use(host.Find("Yes"));
        room.RunUntil(() => guest.State.Sheets.Count > 0, "the end of the game");
        Assert.Contains(guest.State.Sheets[^1].Items, item => item.Text == "bob wins the game.");
        guest.Use(guest.Find("OK"));
        Assert.Empty(guest.State.Sheets);
        Assert.False(guest.Table.IsRunning);
    }

    /// <summary>What isn't on the page any more can't be pressed, whatever the page says.</summary>
    [Fact]
    public void OnlyWhatIsShownCanBeUsed()
    {
        using var room = PhoneRoom();
        var page = Enter(room, "alice");
        page.Use(page.State.Room!.CreateTable);
        var start = page.Find("Start");
        page.Use(page.Find("Cancel"));
        Assert.Empty(page.State.Sheets);

        page.Use(start);
        page.Screen.Do("use", "123456", "");
        page.Screen.Do("nonsense", "x", "y");
        room.RunFor(500);

        Assert.Empty(page.State.Room!.Tables);
        Assert.Equal(PhoneScreenKind.Room, page.State.Screen);
    }

    [Fact]
    public void TheOptionsArePanelsOfTheSameBoxes()
    {
        using var room = PhoneRoom();
        var page = Enter(room, "alice");
        page.Use(page.State.Room!.Menu.First(item => item.Text == "Options"));

        var pictures = page.State.Sheets[^1].Items.First(item => item.Kind == PhoneItemKind.Pictures);
        page.Use(pictures, "3");
        Assert.Equal(3, page.State.Sheets[^1].Items.First(item => item.Kind == PhoneItemKind.Pictures).Chosen);

        page.Use(page.Find("Strong"));
        Assert.True(page.Find("Strong").IsOn);
        Assert.False(page.Find("None").IsOn);
        page.Use(page.Find("Done"));
        Assert.Empty(page.State.Sheets);
    }

    [Fact]
    public void PasswordsAreNeverInWhatThePageIsTold()
    {
        var submitted = new List<(LoginMode Mode, string[] Fields)>();
        var login = new PhoneLogin("us");
        login.Submitted += (mode, fields) => submitted.Add((mode, fields));
        login.Open();
        login.Choose(LoginMode.Register);
        login.Submit(["alice", "secret-1", "secret-1", ""]);

        Assert.Equal(LoginMode.Register, Assert.Single(submitted).Mode);
        Assert.Equal("alice", login.State.Name);
        Assert.DoesNotContain("secret", login.State.ToString(), StringComparison.Ordinal);

        // While the server thinks about it, nothing more is sent.
        login.SetBusy(true);
        login.Submit(["alice", "secret-2", "secret-2", ""]);
        login.Choose(LoginMode.SignIn);
        Assert.Single(submitted);
        Assert.Equal(LoginMode.Register, login.State.Mode);

        login.SetBusy(false);
        login.ShowRecoveryCode("7K2QF-0XW9D-M4T8R-PB6HE");
        Assert.Equal((LoginMode.RecoveryCode, "7K2QF-0XW9D-M4T8R-PB6HE"), (login.State.Mode, login.State.Code));
        login.HideDialog();
        Assert.Null(login.State.Code);
    }
}
