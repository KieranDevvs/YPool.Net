using System.Linq;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Messages;
using YPool.Server.Tests;

namespace YPool.Client.Core.Tests;

/// <summary>
/// The server only takes strikes that a player's controls can make, whatever a changed client sends: pulled back by no more than the
/// cue goes, with a spin the mark can give, and naming the ball they lead to. (The original took anything: a ball could leave at
/// 583 px a tick, and naming a ball of the rack was enough for the break's extra power.)
/// </summary>
public class RefusedStrikeTests
{
    private readonly InProcessServer _server = new();

    [Theory]
    [InlineData(131, 0, 0, 1)] // further back than the cue goes
    [InlineData(2_000, 0, 0, 1)]
    [InlineData(10, 0, 0, 1)] // not pulled at all
    [InlineData(100, 7, 0, 1)] // more spin than the mark gives
    [InlineData(100, 5, 5, 1)]
    [InlineData(100, 0, 0, 2)] // another ball than the one ahead
    [InlineData(100, 0, 0, -1)] // none
    public void NobodySeesAStrikeTheControlsCantMakeAndTheShooterStrikesAgain(int length, int spinX, int spinY, int hint)
    {
        var played = new PlayedTable(_server, new TableOptions(), recording: false, "alice", "bob");
        played.Start();
        var shooter = played.Shooter.Table;
        var watcher = played.Others.Single();
        var before = played.Places();
        var turn = played.State.Turn;
        var takenBack = 0;
        var refused = 0;
        var seen = 0;
        shooter.StrikeRefused += () => takenBack++;
        shooter.Refused += (kind, why, _) => refused += (kind, why) == (TableCommandKind.Strike, Refusal.NotAllowed) ? 1 : 100;
        watcher.Table.ShotStarted += _ => seen++;

        shooter.SendStrike(0, TestStrike.At(shooter.Pool, length, target: 1), TestStrike.Spin(spinX, spinY), hint);
        Assert.Equal(RulesPhase.Moving, shooter.Pool.Phase);
        _server.RunFor(1_000);

        Assert.Equal((1, 1, 0), (takenBack, refused, seen));
        Assert.Equal(before, played.Places());
        Assert.Equal(RulesPhase.Aiming, played.State.Game.Phase);
        Assert.All(played.Screens, table =>
        {
            Assert.Equal(before, PlayedTable.Places(table));
            Assert.Equal(RulesPhase.Aiming, table.Pool.Phase);
            Assert.False(table.Pool.Engine.IsRolling);
        });

        Assert.True(shooter.IsMyTurn);
        Assert.True(played.Shoot(100, target: 1));
        Assert.Equal(turn + 1, played.State.Turn);
        Assert.Equal(1, seen);
        Assert.All(played.Screens, table => Assert.Equal(played.Places(), PlayedTable.Places(table)));
    }

    /// <summary>The client itself doesn't send one either.</summary>
    [Fact]
    public void TheClientOnlySendsAPulledCue()
    {
        var played = new PlayedTable(_server, new TableOptions(), recording: false, "alice", "bob");
        played.Start();
        var shooter = played.Shooter;
        var sent = shooter.Connection.Commands<ClientMessage.Ask>().Count();
        Assert.False(shooter.Table.Strike(0, TestStrike.At(shooter.Table.Pool, 10), default));
        Assert.False(shooter.Table.Strike(0, TestStrike.At(shooter.Table.Pool, 131), default));
        Assert.Equal(RulesPhase.Aiming, shooter.Table.Pool.Phase);
        Assert.Equal(sent, shooter.Connection.Commands<ClientMessage.Ask>().Count());
    }

    /// <summary>Two strikes in one shot: the second one comes too late, and changes nothing on any screen.</summary>
    [Fact]
    public void AStrikeSentTwiceIsPlayedOnce()
    {
        var played = new PlayedTable(_server, new TableOptions(), recording: false, "alice", "bob");
        played.Start();
        var shooter = played.Shooter.Table;
        var turn = played.State.Turn;
        var tip = TestStrike.At(shooter.Pool, 100);
        Assert.True(shooter.Strike(0, tip, default));
        Assert.False(shooter.Strike(0, tip, default));
        _server.RunFor(500);
        Assert.False(shooter.Strike(0, tip, default));
        played.Settle(turn);
        Assert.Equal(turn + 1, played.State.Turn);
        Assert.All(played.Screens, table => Assert.Equal(played.Places(), PlayedTable.Places(table)));
    }
}
