using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using YPool.Common.Protocol.Messages;
using YPool.Data;
using YPool.Server.Rooms;

namespace YPool.Server.Tests;

/// <summary>Players whose line breaks, who come back by themselves or on another screen, and who are shown out.</summary>
public sealed class ComingBackTests
{
    private const string RoomName = "beginner_lounge";

    private readonly FakePersistence _database = new();
    private readonly ManualScheduler _scheduler = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero));
    private Lobby _lobby;

    public ComingBackTests()
    {
        _database.Add("alice");
        _database.Add("bob");
        _lobby = Open();
    }

    /// <summary>The server starts, on the same database.</summary>
    private Lobby Open()
    {
        var lobby = new Lobby(_scheduler, _database, _clock, new ServerOptions(), NullLogger<Lobby>.Instance);
        lobby.LoadRooms(_database.RoomRows);

        return lobby;
    }

    private TestClient Connect(string name, long carriesOn = 0)
    {
        var client = new TestClient(_lobby, _scheduler, RoomName);
        client.Login(name, carriesOn: carriesOn);

        return client;
    }

    /// <summary>The number the server gave the login.</summary>
    private static long NumberOf(TestClient client)
    {
        var answer = Assert.Single(client.Drain(), message => TestClient.Is(message, ServerMessageId.LoggedIn));
        var reader = TestClient.Reader(answer);
        reader.ReadString();

        return reader.ReadLong();
    }

    [Fact]
    public void AScreenWhoseLineBrokeComesBackByItself()
    {
        var alice = Connect("alice");
        var number = NumberOf(alice);
        alice.Session.Close();

        var again = Connect("alice", number);
        Assert.Equal(number, NumberOf(again));
        Assert.Same(again.Session, _lobby.FindRoom(RoomName)!.GetId("alice"));

        // Also while the server hasn't noticed yet that the old line is dead.
        var thirdTime = Connect("alice", number);
        Assert.Equal(number, NumberOf(thirdTime));
        Assert.True(again.Session.IsClosed);
        Assert.Same(thirdTime.Session, _lobby.FindRoom(RoomName)!.GetId("alice"));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void AScreenThatComesBackByItselfLeavesTheLaterOneAlone(bool stillThere, bool serverRestarts)
    {
        var phone = Connect("alice");
        var number = NumberOf(phone);
        phone.Session.Close();
        var desk = Connect("alice");

        if (!stillThere)
        {
            desk.Session.Close();
        }

        if (serverRestarts)
        {
            _lobby = Open();
        }

        var back = Connect("alice", number);
        Assert.Equal(RoomExit.OtherScreen, back.ShownOut()?.Why);
        Assert.True(back.Session.IsClosed);
        Assert.Equal(!stillThere, desk.Session.IsClosed);
        Assert.Equal(stillThere ? desk.Session : null, _lobby.FindRoom(RoomName)!.GetId("alice"));

        // By their own doing, the player may always come in.
        var phoneAgain = Connect("alice");
        Assert.Same(phoneAgain.Session, _lobby.FindRoom(RoomName)!.GetId("alice"));
    }

    /// <summary>The database answers two logins of one player in the wrong order: the later screen stays.</summary>
    [Fact]
    public void ALoginThatTakesLongerDoesNotThrowOutTheLaterOne()
    {
        var answer = new TaskCompletionSource();
        _database.HoldUp = answer.Task;
        var phone = Connect("alice");
        _database.HoldUp = null;
        var desk = Connect("alice");
        Assert.Same(desk.Session, _lobby.FindRoom(RoomName)!.GetId("alice"));

        // What follows may be on another thread.
        answer.SetResult();
        SpinWait.SpinUntil(
            () =>
            {
                _scheduler.RunPending();

                return phone.Session.IsClosed || desk.Session.IsClosed;
            },
            10_000);
        Assert.Equal(RoomExit.OtherScreen, phone.ShownOut()?.Why);
        Assert.Same(desk.Session, _lobby.FindRoom(RoomName)!.GetId("alice"));
        Assert.False(desk.Session.IsClosed);
    }

    [Fact]
    public void SomeoneElsesLoginHasNothingToDoWithIt()
    {
        var alice = Connect("alice");
        var number = NumberOf(alice);
        alice.Session.Close();
        Connect("bob").Session.Close();
        Connect("bob");

        Assert.False(Connect("alice", number).Session.IsClosed);
    }

    [Fact]
    public void WhoeverIsShownOutIsToldWhy()
    {
        var alice = Connect("alice");
        _lobby.Ban("alice", BanType.Ban, 5, "cheating", "admin", isOrder: true);
        Assert.Equal((RoomExit.Banned, "You are banned from the room  for 5 minutes (cheating)"), alice.ShownOut());

        var bob = Connect("bob");
        bob.SendBytes([255]);
        Assert.Equal(RoomExit.CutOff, bob.ShownOut()?.Why);

        var bobAgain = Connect("bob");
        _lobby.Close();
        Assert.Equal(RoomExit.Closing, bobAgain.ShownOut()?.Why);
    }

    [Fact]
    public void WhoeverLeavesIsNotToldThatTheyLeft()
    {
        var alice = Connect("alice");
        alice.Send(new ClientMessage.Exit());
        Assert.True(alice.Session.IsClosed);
        Assert.Null(alice.ShownOut());
    }

    [Fact]
    public void ASignInIsKeptForAsLongAsItsPlayerIsHere()
    {
        var alice = Connect("alice");
        Connect("bob");
        _lobby.Tick();
        Assert.Empty(_database.KeptSignedIn);

        _clock.Advance(TimeSpan.FromMinutes(61));
        _lobby.Tick();
        _lobby.Tick();
        Assert.Equal(1, _database.KeptSignedIn["alice"]);
        Assert.Equal(1, _database.KeptSignedIn["bob"]);

        alice.Session.Close();
        Assert.Equal(2, _database.KeptSignedIn["alice"]);

        _clock.Advance(TimeSpan.FromMinutes(61));
        _lobby.Tick();
        Assert.Equal(2, _database.KeptSignedIn["alice"]);
        Assert.Equal(2, _database.KeptSignedIn["bob"]);
    }
}
