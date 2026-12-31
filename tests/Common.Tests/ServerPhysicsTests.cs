using System;
using System.IO;
using System.Linq;
using Xunit;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;
using static YPool.Common.Tests.TestData;

namespace YPool.Common.Tests;

/// <summary>
/// The physics as the server runs it, bit for bit: <see cref="ServerShotWorkload"/>'s shots, with every ball after
/// every tick and the rules after every shot, pinned by digest in
/// baselines/physics/server-physics.txt. The golden traces check the physics against the original; this checks
/// that the C# physics doesn't change, over many more shots (YPOOL_RECORD_BASELINES=1 rewrites it, only when a
/// change is meant).
/// </summary>
public class ServerPhysicsTests
{
    public const int ShotsPerRun = 400;

    private static readonly string BaselinePath = PathOf("physics", "server-physics.txt");

    [Theory]
    [InlineData("8ball", 1)]
    [InlineData("8ball", 2)]
    [InlineData("8ball", 3)]
    [InlineData("9ball", 4)]
    [InlineData("9ball", 5)]
    [InlineData("training", 6)]
    [InlineData("9training", 7)]
    public void PhysicsMatchesTheRecording(string game, int seed)
    {
        var workload = new ServerShotWorkload(game, seed, digest: true);
        workload.Play(ShotsPerRun);
        var key = $"{game} {seed} ";
        var line = $"{key}{workload.Shots} {workload.Ticks} {workload.IdleTicks} {workload.Racks} {workload.Digest}";

        if (Environment.GetEnvironmentVariable("YPOOL_RECORD_BASELINES") == "1")
        {
            lock (typeof(ServerPhysicsTests))
            {
                var lines = File.Exists(BaselinePath) ? File.ReadAllLines(BaselinePath).Where(existing => !existing.StartsWith(key, StringComparison.Ordinal)).ToList() : [];
                lines.Add(line);
                File.WriteAllLines(BaselinePath, lines.OrderBy(existing => existing, StringComparer.Ordinal));
            }

            return;
        }

        Assert.Equal(File.ReadAllLines(BaselinePath).Single(existing => existing.StartsWith(key, StringComparison.Ordinal)), line);
    }

    /// <summary>
    /// No two balls on the table pass into each other: their centres stay at least 15 px apart (two radii are 20; the
    /// fixed-point steps let them touch a little inside that). Before balls already touching collided, 3 of these
    /// shots passed 5 to 15 px into each other.
    /// </summary>
    [Theory]
    [InlineData("8ball", 1)]
    [InlineData("8ball", 2)]
    [InlineData("8ball", 3)]
    [InlineData("9ball", 4)]
    [InlineData("9ball", 5)]
    [InlineData("training", 6)]
    [InlineData("9training", 7)]
    public void BallsNeverPassThroughEachOther(string game, int seed)
    {
        var workload = new ServerShotWorkload(game, seed, digest: false);
        var closest = double.MaxValue;
        workload.AfterShotTick = () =>
        {
            var balls = workload.Game.Balls.Balls;

            for (var first = 0; first < Table.Count; first++)
            {
                for (var second = first + 1; second < Table.Count && Table.IsInPlay(balls[first]); second++)
                {
                    if (Table.IsInPlay(balls[second]))
                    {
                        var apart = Vectors.Less(balls[second].Place, balls[first].Place);
                        closest = Math.Min(closest, Math.Sqrt((double)apart.X * apart.X + (double)apart.Y * apart.Y) / Fix.One);
                    }
                }
            }
        };

        workload.Play(ShotsPerRun);

        Assert.True(closest >= 15, $"two balls came {closest:F2} px apart");
    }

    /// <summary>A player's table, which has the balls from the server and hears of a strike, has them where the server does, all the way.</summary>
    [Theory]
    [InlineData("8ball", 1)]
    [InlineData("9ball", 4)]
    [InlineData("training", 6)]
    [InlineData("9training", 7)]
    public void APlayersTableShowsTheSame(string game, int seed)
    {
        var workload = new ServerShotWorkload(game, seed, digest: false);
        var shown = new ShownGame(workload.Game.Settings, new NullEngineHandler());

        workload.Struck = (before, tip, spin) =>
        {
            shown.Engine.Load(before, default, BallPositionKind.Placed, isRolling: false);
            shown.Engine.Strike(PoolRules.CueBall, new Aim(tip, spin, shown.Engine.Ahead(PoolRules.CueBall, tip).Ball, default));
        };

        workload.AfterShotTick = () =>
        {
            shown.Engine.Tick();

            // Once they have stopped, the server has put back those that go back.
            for (var ball = 0; ball < Table.Count && workload.Game.Rules.Phase == RulesPhase.Moving; ball++)
            {
                Assert.Equal(workload.Game.Balls.Balls[ball], shown.Engine.Now.Balls[ball]);
            }

            Assert.Equal(workload.Game.Rules.Phase == RulesPhase.Moving, shown.Engine.IsRolling);
        };

        workload.Play(100);
    }
}
