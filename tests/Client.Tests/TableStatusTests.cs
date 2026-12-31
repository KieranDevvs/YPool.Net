using System.Linq;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Client.Core.Text;
using YPool.Client.Pool;
using YPool.Client.Table;
using YPool.Client.Toolkit.Dialogs;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Tests;

/// <summary>What a table window says: who is ready, what the game waits for, how it ended, and which table it is.</summary>
[Collection("windows")]
public class TableStatusTests
{
    private static readonly TableOptions Rated = new() { Rated = true };
    private static readonly TableOptions Unrated = new() { Rated = false };

    private static string Status(PoolTableWindow window) => window.Container!.StatusLabel.FirstLine;

    private static T? Dialog<T>(PoolTableWindow window)
        where T : YahooDialog => window.Container!.Children.OfType<T>().LastOrDefault();

    /// <summary>From the second press until the server has set the game up, both are told it is starting.</summary>
    [Fact]
    public void StartingGameIsShownUntilTheGameIsSetUp()
    {
        const string starting = "Starting game...";
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice", "bob");
        var alice = table.WindowOf("alice");
        var bob = table.WindowOf("bob");
        var waiting = alice.LookupString(TextId.WaitingForOpponentToStart);
        var click = alice.LookupString(TextId.ClickStartGameToBegin);
        Assert.Equal(click, Status(alice));

        // The first press waits for the other player, and shows so at once. The other sees who is ready.
        Pointer.Click(alice.StartGameButton);
        Assert.Equal(waiting, Status(alice));
        room.RunUntil(() => bob.Client.SitBegin[0], "bob sees alice's press");
        Assert.Equal(waiting, Status(alice));
        Assert.Equal($"alice is ready to start. {click}", Status(bob));

        // The second is all it takes: the server is setting the game up.
        Pointer.Click(bob.StartGameButton);
        Assert.Equal(starting, Status(bob));
        room.RunUntil(() => TableRules.IsRunning(alice.State) || alice.Client.IsRunning, "alice hears of it");
        room.RunUntil(() => alice.Client.IsRunning && bob.Client.IsRunning, "the game");
        Assert.NotEqual(starting, Status(alice));
        Assert.NotEqual(starting, Status(bob));

        // The next game asks again.
        alice.Resign();
        room.RunUntil(() => !alice.Client.IsRunning && !bob.Client.IsRunning, "the game is over");
        room.RunFor(300);
        Assert.Equal((click, click), (Status(alice), Status(bob)));
    }

    [Fact]
    public void AWatcherSeesWhoIsReady()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice", "bob");
        var carol = table.Come("carol");
        Assert.Equal("", Status(carol));

        Pointer.Click(table.WindowOf("bob").StartGameButton);
        room.RunUntil(() => Status(carol) == "bob is ready to start.", "carol sees that bob is ready");

        // Whoever comes later sees it too.
        Assert.Equal("bob is ready to start.", Status(table.Come("dave")));
    }

    /// <summary>The line says how the game stands, whenever one came, and goes when it ends.</summary>
    [Fact]
    public void WhoeverComesInTheMiddleSeesWhatTheGameWaitsFor()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice", "bob");
        table.Start();
        var shooter = table.Shooter;
        var expected = $"{shooter.MyId} has ball in hand.";
        Assert.Equal(expected, Status(table.Waiter));
        var carol = table.Come("carol");
        room.RunFor(300);
        Assert.Equal(expected, Status(carol));

        shooter.Resign();
        room.RunUntil(() => !carol.Client.IsRunning, "the game is over");
        room.RunFor(300);
        Assert.Equal("", Status(carol));
    }

    /// <summary>
    /// The player who has potted a solid and a stripe chooses. The question is open for as long as the game waits for it, also after
    /// they have been away, and the others see what it waits for.
    /// </summary>
    [Fact]
    public void WhoeverChoosesTheGroupIsAskedAgainWhenTheyComeBack()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice", "bob");
        table.Start();
        table.Shoot(40);
        var turn = table.State.Game.Turn;
        var name = turn == 0 ? "alice" : "bob";
        var other = table.WindowOf(turn == 0 ? "bob" : "alice");
        var chooser = table.WindowOf(name);
        room.Tables.Arrange(table.Number, table.State.Game with { Phase = RulesPhase.ChoosingGroup, BallInHand = false });
        room.RunFor(300);

        Assert.Equal($"{name} is choosing solids or stripes.", Status(other));
        Assert.Equal(chooser.LookupString(TextId.WhichBallType), Status(chooser));
        Assert.Single(Pointer.Find<SelectTypeDialog>(((TableTitle)chooser.Shell).Frame!.Container!));

        // Away and back again.
        room.Connections[turn].End();
        room.RunUntil(() => other.Client.Seats[turn] is null, "the seat is empty");
        room.RunUntil(() => room.Connections.Count == 3 && table.AppletOf(name).MyId == name, "back in the room", 30_000);
        room.RunFor(300);
        chooser = table.Sit(turn, name);
        room.RunFor(300);
        var question = Assert.Single(Pointer.Find<SelectTypeDialog>(((TableTitle)chooser.Shell).Frame!.Container!));

        Pointer.Click(question.StripesButton);
        room.RunUntil(() => table.Windows.All(window => window.Client.Pool.IsAiming), "the choice is made");
        Assert.Equal(turn == 0 ? BallGroup.Stripes : BallGroup.Solids, table.State.Game.Group0);
        Assert.Empty(Pointer.Find<SelectTypeDialog>(((TableTitle)chooser.Shell).Frame!.Container!));
    }

    [Fact]
    public void TheQuestionAboutTheGroupClosesWithTheGame()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice", "bob");
        table.Start();
        table.Shoot(40);
        var chooser = table.Shooter;
        room.Tables.Arrange(table.Number, table.State.Game with { Phase = RulesPhase.ChoosingGroup, BallInHand = false });
        room.RunFor(300);
        table.Windows.Single(window => window != chooser).Resign();
        room.RunUntil(() => !chooser.Client.IsRunning, "the game is over");
        room.RunFor(300);

        Assert.Empty(Pointer.Find<SelectTypeDialog>(((TableTitle)chooser.Shell).Frame!.Container!));
    }

    /// <summary>"Shoot Again!" is for a second shot in a row, and not for the first after the other player's.</summary>
    [Fact]
    public void ShootAgainIsSaidOnlyAfterAShot()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice", "bob");
        table.Start();

        // Each has a shot, and is told how to take it. Neither pots anything.
        for (var shot = 0; shot < 2; shot++)
        {
            var shooter = table.Shooter;
            Put((130, 150), (170, 150));
            table.Shoot(20, 1);
            Assert.NotSame(shooter, table.Shooter);
        }

        var again = table.Shooter;
        room.RunFor(300);
        Assert.Equal(again.LookupString(TextId.Shoot), Status(again));

        // One that is potted earns another.
        Put((130, 130), (65, 65));
        table.Shoot(60, 1);
        room.RunFor(300);
        Assert.Same(again, table.Shooter);
        Assert.Equal(again.LookupString(TextId.ShootAgain), Status(again));

        void Put((int X, int Y) white, (int X, int Y) ball)
        {
            room.Tables.Arrange(table.Number, table.State.Game,
                (PoolRules.CueBall, new Vec(white.X << 16, white.Y << 16)), (1, new Vec(ball.X << 16, ball.Y << 16)));
            room.RunFor(300);
        }
    }

    /// <summary>The winner has gone by the time the game ends: they are named all the same.</summary>
    [Fact]
    public void AWinnerWhoIsAwayIsNamed()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice", "bob");
        table.Start();
        var alice = table.WindowOf("alice");
        room.Connections[1].End();
        room.RunUntil(() => alice.Client.Seats[1] is null, "bob is gone");
        alice.Resign();
        room.RunUntil(() => Dialog<GameOverDialog>(alice) is not null, "the game is over");

        Assert.Contains("bob wins the game", Pointer.Text(Dialog<GameOverDialog>(alice)!));
    }

    [Fact]
    public void APracticeGameEndsWithoutAWinner()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, new TableOptions { Training = true }, "alice");
        table.Start();
        var alice = table.WindowOf("alice");
        alice.Resign();
        room.RunUntil(() => Dialog<GameOverDialog>(alice) is not null, "the game is over");

        var text = Pointer.Text(Dialog<GameOverDialog>(alice)!);
        Assert.DoesNotContain("wins", text);
        Assert.Contains(alice.LookupString(TextId.GameOverTitle), text);
    }

    /// <summary>
    /// A phone shows the game alone, without the window's title: a question there says which table it is about, as one can be at several.
    /// </summary>
    [Fact]
    public void OnAPhoneTheQuestionsNameTheirTable()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Unrated, "alice", "bob");
        table.Start();
        var alice = table.WindowOf("alice");
        ((TableTitle)alice.Shell).Frame!.IsFocusAlone = true;
        table.WindowOf("bob").RequestCancel(toLeave: false);
        room.RunUntil(() => alice.Questions.CancelQuestion is not null, "the question");
        Assert.Contains("Table 1", Pointer.Text(alice.Questions.CancelQuestion!));

        alice.AnswerCancel(accept: true);
        room.RunUntil(() => Dialog<GameOverDialog>(alice) is not null, "the game is over");
        Assert.Contains("Table 1", Pointer.Text(Dialog<GameOverDialog>(alice)!));

        // Where the window has its title, the question needs none.
        Assert.DoesNotContain("Table 1", Pointer.Text(Dialog<GameOverDialog>(table.WindowOf("bob"))!));
    }
}
