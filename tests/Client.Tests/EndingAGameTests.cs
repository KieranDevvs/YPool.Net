using System.Collections.Generic;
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
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>
/// A game that ends before its time, as the windows of everyone at the table show it: a cancel that is asked for, an opponent who keeps
/// us waiting or has gone, and leaving a rated game.
/// </summary>
[Collection("windows")]
public class EndingAGameTests
{
    private static readonly TableOptions Rated = new() { Rated = true };
    private static readonly TableOptions Unrated = new() { Rated = false };

    /// <summary>How long a player has to be kept waiting before they may end the game alone, and a bit.</summary>
    private const int Patience = 182;

    private static SimulatedTable Play(SimulatedRoom room, TableOptions options, int? breaker = null)
    {
        var table = new SimulatedTable(room, options, "alice", "bob");
        table.Start(breaker);

        return table;
    }

    private static T? Dialog<T>(PoolTableWindow window)
        where T : YahooDialog => window.Container!.Children.OfType<T>().LastOrDefault();

    private static void Answer(PoolTableWindow window, YahooComponent dialog, TextId answer) => Pointer.Click(Pointer.Button(dialog, window.LookupString(answer)));

    private static void Say(RoomApplet applet, string line)
    {
        applet.ChatTextBox.SetText(line);
        applet.ChatTextBox.DoEvent(new ActionEvent(applet.ChatTextBox, line));
    }

    private static string Status(PoolTableWindow window) => window.Container!.StatusLabel.FirstLine;

    // ---- asking to cancel ----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACancelIsAskedForAgreedToAndBothStay(bool isRated)
    {
        using var room = new SimulatedRoom();
        var table = Play(room, isRated ? Rated : Unrated);
        table.Come("carol");
        var alice = table.WindowOf("alice");
        var bob = table.WindowOf("bob");

        Pointer.Click(alice.ResignButton);
        Pointer.Click(((ResignDialog)alice.ResignDialog!).CancelButton!);
        room.RunUntil(() => bob.Questions.CancelQuestion is not null, "bob is asked");
        Assert.Null(alice.Questions.CancelQuestion);
        Assert.Null(table.WindowOf("carol").Questions.CancelQuestion);
        Assert.All(table.Windows, window => Assert.Equal("Cancel requested.", Status(window)));

        Answer(bob, bob.Questions.CancelQuestion!, TextId.Yes);
        room.RunUntil(() => table.Windows.All(window => !window.Client.IsRunning), "the game is cancelled");
        room.RunFor(300);

        // Everyone is told, over the game too, and nobody was thrown out.
        Assert.All(table.Windows, window => Assert.Contains("canceled", Pointer.Text(Dialog<GameOverDialog>(window)!)));
        Assert.Equal(["alice", "bob", "carol"], table.Windows.Select(window => window.MyId));
        Assert.Equal((0, 1), (alice.MySitIndex, bob.MySitIndex));
        Assert.Equal((0, 0), (room.Database.Accounts["alice"].Wins, room.Database.Accounts["bob"].Wins));
    }

    [Fact]
    public void ARefusedCancelIsToldToWhoeverAskedAndIsNotAskedAgain()
    {
        using var room = new SimulatedRoom();
        var table = Play(room, Rated);
        var alice = table.WindowOf("alice");
        var bob = table.WindowOf("bob");
        alice.RequestCancel(toLeave: false);
        room.RunUntil(() => bob.Questions.CancelQuestion is not null, "bob is asked");

        // A second one while the first is open changes nothing.
        var question = bob.Questions.CancelQuestion;
        alice.RequestCancel(toLeave: false);
        room.RunFor(300);
        Assert.Same(question, bob.Questions.CancelQuestion);
        Assert.Single(bob.Container!.Children.OfType<YesNoDialog>());

        Answer(bob, question!, TextId.No);
        room.RunFor(300);

        Assert.Contains("bob won't cancel the game.", Pointer.Text(Dialog<OkDialog>(alice)!));
        Assert.Null(bob.Questions.CancelQuestion);
        Assert.True(alice.Client.IsRunning && bob.Client.IsRunning);
        Assert.False(alice.MayAsk(TableCommandKind.AskToCancel));
    }

    /// <summary>A question that nobody has answered closes with the shot, or the game, that it was about.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACancelQuestionClosesWithWhatItWasAbout(bool isShot)
    {
        using var room = new SimulatedRoom();
        var table = Play(room, Rated);
        var asker = table.Shooter;
        var asked = table.Waiter;
        asker.RequestCancel(toLeave: false);
        room.RunUntil(() => asked.Questions.CancelQuestion is not null, "the question");

        if (isShot)
        {
            table.Shoot(60);
        }
        else
        {
            asker.Resign();
            room.RunUntil(() => !asked.Client.IsRunning, "the game is over");
        }

        room.RunFor(300);
        Assert.Null(asked.Questions.CancelQuestion);
        Assert.Empty(asked.Container!.Children.OfType<YesNoDialog>());
    }

    [Fact]
    public void TheQuestionWhetherToResignClosesWithTheGame()
    {
        using var room = new SimulatedRoom();
        var table = Play(room, Rated);
        var alice = table.WindowOf("alice");
        Pointer.Click(alice.ResignButton);
        table.WindowOf("bob").Resign();
        room.RunUntil(() => !alice.Client.IsRunning, "the game is over");
        room.RunFor(300);

        Assert.Null(alice.ResignDialog);
        Assert.Empty(alice.Container!.Children.OfType<YesNoDialog>());
        Assert.False(alice.ResignButton.IsEnabled);
    }

    // ---- an opponent who keeps us waiting ----

    /// <summary>
    /// Whoever has waited three minutes for the other's move may end the game alone, rated or not. They are asked, everyone sees it, and
    /// it stays on offer when they would rather wait.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ASlowOpponentCanBeForfeited(bool isRated)
    {
        using var room = new SimulatedRoom();
        var table = Play(room, isRated ? Rated : Unrated);
        table.Come("carol");
        var slow = table.Shooter;
        var waiting = table.Waiter;
        Assert.False(waiting.EndAloneButton.Attached);
        room.Wait(Patience);

        var offer = waiting.Questions.EndAloneQuestion!;
        Assert.Null(slow.Questions.EndAloneQuestion);
        Assert.All(table.Windows, window => Assert.Equal($"{waiting.MyId} may end the game now.", Status(window)));

        // They are sitting there, only slow.
        var text = Pointer.Text(offer);
        Assert.Contains(slow.MyId!, text);
        Assert.DoesNotContain("abandoned", text);

        Pointer.Click(offer.WaitButton);
        room.Wait(5);
        Assert.Null(Dialog<ForceForfeitDialog>(waiting));
        Assert.True(waiting.EndAloneButton.Attached);

        Pointer.Click(waiting.EndAloneButton);
        Pointer.Click(waiting.Questions.EndAloneQuestion!.ForceForfeitButton!);
        room.RunUntil(() => table.Windows.All(window => !window.Client.IsRunning), "the game is over");
        room.RunFor(300);

        Assert.All(table.Windows, window => Assert.Contains($"{waiting.MyId} wins the game", Pointer.Text(Dialog<GameOverDialog>(window)!)));
        Assert.Equal(isRated ? 1 : 0, room.Database.Accounts[slow.MyId!].Losses);
        Assert.False(waiting.EndAloneButton.Attached);
    }

    /// <summary>The offer goes as soon as the opponent plays on, and its button with it.</summary>
    [Fact]
    public void TheOfferToForfeitClosesAsTheOpponentStrikes()
    {
        using var room = new SimulatedRoom();
        var table = Play(room, Rated);
        var waiting = table.Waiter;
        room.Wait(Patience);
        Assert.NotNull(waiting.Questions.EndAloneQuestion);

        table.Shoot(60);
        room.RunFor(300);
        Assert.Null(waiting.Questions.EndAloneQuestion);
        Assert.Null(Dialog<ForceForfeitDialog>(waiting));
        Assert.False(waiting.EndAloneButton.Attached);
    }

    /// <summary>A strike just before the three minutes are up: nothing is offered while the balls roll.</summary>
    [Fact]
    public void NothingIsOfferedWhileTheBallsRoll()
    {
        using var room = new SimulatedRoom();
        var table = Play(room, Rated);
        var waiting = table.Waiter;
        var shooter = table.Shooter;
        room.Wait(179);
        Assert.True(shooter.Client.Strike(0, TestStrike.At(shooter.Client.Pool, 120), default));
        var hasBeenOffered = false;
        room.Stepped = () => hasBeenOffered |= waiting.Questions.EndAloneQuestion is not null;
        room.RunFor(4_000);

        Assert.False(hasBeenOffered);
    }

    [Fact]
    public void WhereForfeitsAreOffTheGameCanOnlyBeCancelled()
    {
        using var room = new SimulatedRoom();
        var table = Play(room, new TableOptions { Rated = true, AllowForceForfeit = false });
        var waiting = table.Waiter;
        Assert.Contains("nobody can be made to forfeit.", waiting.Applet.Tables.OfType<RoomTable>().Single().OptionsText);
        room.Wait(Patience);

        var offer = waiting.Questions.EndAloneQuestion!;
        Assert.Null(offer.ForceForfeitButton);
        Pointer.Click(offer.CancelButton);
        room.RunUntil(() => table.Windows.All(window => !window.Client.IsRunning), "the game is cancelled");
        room.RunFor(300);

        // Whoever cancels alone stays at the table.
        Assert.False(waiting.IsClosed);
        Assert.Equal((0, 0), (room.Database.Accounts["alice"].Losses, room.Database.Accounts["bob"].Losses));
    }

    // ---- an opponent who has gone ----

    [Fact]
    public void AnOpponentWhoIsGoneCanBeForfeitedAfterThreeMinutes()
    {
        using var room = new SimulatedRoom();
        var table = Play(room, Rated, breaker: 1);
        var alice = table.WindowOf("alice");
        room.Connections[1].End();
        room.RunUntil(() => alice.Client.Seats[1] is null, "bob is gone");
        room.RunFor(300);

        // The seat is kept for them, with their name.
        Assert.Contains("has left an unfinished rated game", Pointer.Text(alice.Questions.LeftMessage!));
        Assert.Equal("bob", alice.Sits[1]!.NameLabel.GetLine(0));

        room.Wait(Patience);
        Assert.Null(alice.Questions.LeftMessage);
        Assert.Contains("abandoned", Pointer.Text(alice.Questions.EndAloneQuestion!));
        Pointer.Click(alice.Questions.EndAloneQuestion!.ForceForfeitButton!);
        room.RunUntil(() => !alice.Client.IsRunning, "the game is over");
        Assert.Equal((1, 1), (room.Database.Accounts["alice"].Wins, room.Database.Accounts["bob"].Losses));
    }

    /// <summary>What the message promises is what will be on offer.</summary>
    [Fact]
    public void WhereForfeitsAreOffNoneIsPromised()
    {
        using var room = new SimulatedRoom();
        var table = Play(room, new TableOptions { Rated = true, AllowForceForfeit = false });
        var alice = table.WindowOf("alice");
        room.Connections[1].End();
        room.RunUntil(() => alice.Questions.LeftMessage is not null, "the message");

        Assert.Equal("bob has left an unfinished rated game.\nIf they don't return, you will be able to cancel it.",
            string.Join("\n", Pointer.Find<YahooLabel>(alice.Questions.LeftMessage!).Skip(1).First().Caption.Split('\n')));
    }

    /// <summary>Whoever comes back to their game has all its buttons, and is asked before they leave it.</summary>
    [Fact]
    public void ComingBackToARatedGameKeepsItsButtons()
    {
        using var room = new SimulatedRoom();
        var table = Play(room, Rated);
        var alice = table.WindowOf("alice");
        room.Connections[1].End();
        room.RunUntil(() => alice.Client.Seats[1] is null, "bob is gone");
        room.RunUntil(() => table.AppletOf("bob").MyId == "bob" && room.Connections.Count == 3, "bob is back in the room", 30_000);
        room.RunFor(300);
        var bob = table.Sit(1, "bob");
        room.RunFor(300);

        Assert.Null(alice.Questions.LeftMessage);
        Assert.True(bob.ResignButton.IsEnabled);
        Pointer.Click(bob.QuitButton);
        Assert.NotNull(bob.Questions.LeaveQuestion);
        Assert.False(bob.IsClosed);
    }

    // ---- leaving a rated game ----

    [Theory]
    [InlineData("quit")]
    [InlineData("stand")]
    [InlineData("close")]
    [InlineData("exit games")]
    [InlineData("close the room")]
    [InlineData("/reconnect")]
    [InlineData("/open")]
    public void LeavingARatedGameIsAskedFirst(string way)
    {
        using var room = new SimulatedRoom();
        var table = Play(room, Rated);
        var alice = table.WindowOf("alice");
        var frame = ((TableTitle)alice.Shell).Frame!;

        void Leave()
        {
            switch (way)
            {
                case "quit":
                    Pointer.Click(alice.QuitButton);
                    break;
                case "stand":
                    Pointer.Click(alice.StandButton);
                    break;
                case "close":
                    frame.OnCloseRequested();
                    break;
                case "exit games":
                    alice.Applet.ExitGames();
                    break;
                case "close the room":
                    alice.Applet.Frame.OnCloseRequested();
                    break;
                default:
                    Say(alice.Applet, way);
                    break;
            }

            room.RunFor(300);
        }

        Leave();
        Assert.False(alice.IsClosed);
        Assert.Equal(0, table.State.Seat0.Sitter == TableRules.Nobody ? -1 : alice.MySitIndex);
        Pointer.Click(alice.Questions.LeaveQuestion!.NeverMindButton);
        room.RunFor(300);
        Assert.Null(Dialog<AbortGameDialog>(alice));
        Assert.True(table.WindowOf("bob").Client.IsRunning);

        // Never Mind once doesn't mean never again.
        Leave();
        Pointer.Click(alice.Questions.LeaveQuestion!.QuitAndForfeitButton);
        room.RunUntil(() => !table.WindowOf("bob").Client.IsRunning, "the game is over");
        room.RunUntil(() => alice.IsClosed, "alice has left");
        Assert.Equal((1, 1), (room.Database.Accounts["alice"].Losses, room.Database.Accounts["bob"].Wins));
    }

    /// <summary>Closing the browser's tab, or loading the page again, is asked about while it would leave a rated game.</summary>
    [Theory]
    [InlineData(true, "game over")]
    [InlineData(true, "exit games")]
    [InlineData(true, "line lost")]
    [InlineData(false, "game over")]
    public void ThePageAsksBeforeItGoes(bool isRated, string end)
    {
        using var room = new SimulatedRoom();
        var asks = new List<bool>();
        var alice = room.Enter("alice");
        var table = new SimulatedTable(room, isRated ? Rated : Unrated, alice);
        table.Sit(0, "alice");
        table.Sit(1, "bob");
        room.RunFor(300);
        ClientPlatform.AskBeforeLeaving = asks.Add;

        try
        {
            table.Start();
            room.RunFor(300);

            // Bob's page is told as well.
            Assert.Equal(isRated ? new[] { true, true } : [], asks);
            asks.Clear();

            switch (end)
            {
                case "game over":
                    table.WindowOf("bob").Resign();
                    room.RunUntil(() => !alice.Tables[1]!.Info.Client!.IsRunning, "the game is over");
                    room.RunFor(300);
                    Assert.Equal(isRated ? new[] { false, false } : [], asks);
                    break;
                case "exit games":
                    alice.ExitGames();
                    Assert.Empty(asks);
                    Pointer.Click(SimulatedRoom.WindowOf(alice)!.Questions.LeaveQuestion!.QuitAndForfeitButton);
                    Assert.Equal([false], asks);
                    break;
                default:
                    room.Connections[0].End();
                    room.RunUntil(() => !alice.IsConnected, "out of the room");
                    room.RunFor(45);
                    Assert.Equal([false], asks);
                    break;
            }
        }
        finally
        {
            ClientPlatform.AskBeforeLeaving = null;
        }
    }

    /// <summary>Whoever asked to quit and cancel leaves once the other agrees. The other stays.</summary>
    [Fact]
    public void QuitAndCancelTakesOnlyWhoeverAsked()
    {
        using var room = new SimulatedRoom();
        var table = Play(room, Rated);
        var alice = table.WindowOf("alice");
        var bob = table.WindowOf("bob");
        Pointer.Click(alice.QuitButton);
        Pointer.Click(alice.Questions.LeaveQuestion!.QuitAndCancelButton);
        room.RunUntil(() => bob.Questions.CancelQuestion is not null, "bob is asked");
        Assert.False(alice.IsClosed);

        Answer(bob, bob.Questions.CancelQuestion!, TextId.Yes);
        room.RunUntil(() => alice.IsClosed, "alice has left");
        room.RunFor(300);
        Assert.False(bob.IsClosed);
        Assert.Equal(1, bob.MySitIndex);
        Assert.Equal((0, 0), (room.Database.Accounts["alice"].Losses, room.Database.Accounts["bob"].Wins));
    }

    /// <summary>Whoever asked to quit and cancel leaves too if the game ends another way while they wait.</summary>
    [Fact]
    public void QuitAndCancelLeavesHoweverTheGameEnds()
    {
        using var room = new SimulatedRoom();
        var table = Play(room, Rated);
        var alice = table.WindowOf("alice");
        alice.RequestCancel(toLeave: true);
        room.RunFor(300);
        table.WindowOf("bob").Resign();
        room.RunUntil(() => alice.IsClosed, "alice has left");
        Assert.Equal(1, room.Database.Accounts["bob"].Losses);
    }

    [Theory]
    [InlineData("quit")]
    [InlineData("close")]
    public void BetweenGamesAndInUnratedOnesNothingIsAsked(string way)
    {
        using var room = new SimulatedRoom();
        var table = Play(room, Unrated);
        var alice = table.WindowOf("alice");

        if (way == "quit")
        {
            Pointer.Click(alice.QuitButton);
        }
        else
        {
            ((TableTitle)alice.Shell).Frame!.OnCloseRequested();
        }

        room.RunUntil(() => alice.IsClosed, "alice has left");
        Assert.Null(table.WindowOf("bob").Client.Seats[0]);
    }

    /// <summary>The question about leaving closes when the game does, and then Quit just leaves.</summary>
    [Fact]
    public void TheQuestionAboutLeavingClosesWithTheGame()
    {
        using var room = new SimulatedRoom();
        var table = Play(room, Rated);
        var alice = table.WindowOf("alice");
        Pointer.Click(alice.QuitButton);
        table.WindowOf("bob").Resign();
        room.RunUntil(() => !alice.Client.IsRunning, "the game is over");
        room.RunFor(300);
        Assert.Null(Dialog<AbortGameDialog>(alice));

        Pointer.Click(alice.QuitButton);
        room.RunUntil(() => alice.IsClosed, "alice has left");
    }
}
