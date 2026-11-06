using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Xunit;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Protocol.Wire;
using static YPool.Common.Tests.TestData;

namespace YPool.Common.Tests;

/// <summary>
/// The rules, driven directly: thousands of made-up shot results (which balls were hit and pocketed, where
/// everything ended up), group choices, pocket calls, ball placements, resets and time-outs, for each game type.
/// After every step the test records what the game told its handler and the rules' state (phase, turn, groups,
/// ball-in-hand, every ball's group and position, the serialised game). Pinned by digest in
/// baselines/physics/rules-fuzz.txt (YPOOL_RECORD_BASELINES=1 rewrites it, only when a change is meant); the
/// recorded games reach every rules outcome, including choosing a group, which the physics traces never do.
/// </summary>
public class RulesFuzzTests
{
    private const int StepsPerGame = 4000;
    private static readonly string BaselinePath = PathOf("physics", "rules-fuzz.txt");

    [Theory]
    [InlineData("8ball", 0x5EED01L)]
    [InlineData("9ball", 0x5EED02L)]
    [InlineData("training", 0x5EED03L)]
    [InlineData("9training", 0x5EED04L)]
    [InlineData("8ball", 0x5EED05L)]
    public void RulesMatchTheRecording(string game, long seed)
    {
        var (digest, log) = Run(game, seed);
        var line = $"{game} {seed:x} {log.Count} {digest}";
        var key = $"{game} {seed:x} ";

        if (Environment.GetEnvironmentVariable("YPOOL_RECORD_BASELINES") == "1")
        {
            lock (typeof(RulesFuzzTests))
            {
                var lines = File.Exists(BaselinePath) ? File.ReadAllLines(BaselinePath).Where(existing => !existing.StartsWith(key, StringComparison.Ordinal)).ToList() : [];
                lines.Add(line);
                File.WriteAllLines(BaselinePath, lines.OrderBy(existing => existing, StringComparer.Ordinal));
            }

            return;
        }

        if (Environment.GetEnvironmentVariable("YPOOL_DUMP_CALLBACKS") is { Length: > 0 } folder)
        {
            File.WriteAllLines(Path.Combine(folder, $"rules-{game}-{seed:x}.txt"), log);
        }

        Assert.Equal(File.ReadAllLines(BaselinePath).Single(existing => existing.StartsWith(key, StringComparison.Ordinal)), line);
    }

    /// <summary>The recordings reach every outcome: a continued turn, a game over and a group to choose.</summary>
    [Fact]
    public void TheRecordedGamesReachEveryOutcome()
    {
        var (_, log) = Run("8ball", 0x5EED01L);

        Assert.Contains(log, line => line.StartsWith("chooseGroup", StringComparison.Ordinal));
        Assert.Contains(log, line => line.StartsWith("groups", StringComparison.Ordinal));
        Assert.Contains(log, line => line.StartsWith("gameOver", StringComparison.Ordinal));
        Assert.Contains(log, line => line.Contains(" phase=3 ", StringComparison.Ordinal));
        Assert.Contains(log, line => line.StartsWith("position", StringComparison.Ordinal) && line.Split(' ')[2] == "3");

        // Balls put back where they started (training resets); pocketing is in the physics traces (GameCallbackTests).
        var (_, training) = Run("training", 0x5EED03L);
        Assert.Contains(training, line => line.StartsWith("position", StringComparison.Ordinal) && line.Split(' ')[2] == "0");
    }

    /// <summary>Each ball's group in the racks (0 none, 0x400 solids, 0x800 stripes), and which are drawn striped.</summary>
    [Theory]
    [InlineData("8ball", "0:1024:2048:1024:2048:1024:0:1024:1024:2048:2048:1024:2048:1024:2048:2048", "0010100001101011")]
    [InlineData("9ball", "0:0:0:0:0:0:0:0:0:2048", "0000000001")]
    public void RackGroups(string game, string groups, string stripes)
    {
        var sim = new PoolSim();
        sim.NewGame(game);

        Assert.Equal(groups, string.Join(":", sim.Pool.Balls.Select(ball => ((int)ball.Group).ToString(CultureInfo.InvariantCulture))));
        Assert.Equal(stripes, string.Concat(sim.Pool.Balls.Select(ball => ball.IsStripe ? '1' : '0')));
    }

    private static (string Digest, List<string> Log) Run(string game, long seed)
    {
        var random = new Lcg48Random(seed);
        var log = new List<string>();
        PoolSim? sim = null;
        sim = new PoolSim { Handlers = () => new Recorder(log, () => sim!.Pool) };
        sim.NewGame(game);

        for (var step = 0; step < StepsPerGame; step++)
        {
            var pool = sim.Pool;

            if (!pool.Running)
            {
                log.Add("new game");
                sim.NewGame(game);

                continue;
            }

            var action = random.NextInt(100);
            var turn = random.NextInt(10) == 0 ? 1 - pool.Turn : pool.Turn;

            if (action < 55)
            {
                // A shot: the balls were moving, now the server reports how it ended.
                pool.Phase = random.NextInt(8) == 0 ? pool.Phase : GamePhase.Moving;
                var result = MadeUpResult(pool, random);
                log.Add($"notify {pool.DoNotifyTStat(result)}");
            }
            else if (action < 70)
            {
                int[] choices = [1024, 2048, 1024, 2048, 0, 3];
                log.Add($"select {pool.SelectGroup(turn, (BallGroup)choices[random.NextInt(choices.Length)])}");
            }
            else if (action < 78)
            {
                log.Add($"slot {pool.DoSetSlot(turn, random.NextInt(8) - 1)}");
            }
            else if (action < 86)
            {
                var x = Fixed.FromInt(40 + random.NextInt(460));
                var y = Fixed.FromInt(40 + random.NextInt(220));
                log.Add($"place {pool.DoUpdatePlacedBall(turn, random.NextInt(pool.Balls.Length), x, y)}");
            }
            else if (action < 92)
            {
                pool.Phase = GamePhase.Moving;
                log.Add($"timeElapsed {pool.DoNotifyTimeElapsed(random.NextBoolean() ? MadeUpResult(pool, random) : null)}");
            }
            else if (action < 96)
            {
                log.Add($"reset {pool.ActionReset(random.NextInt(3))}");
            }
            else
            {
                log.Add($"resign {pool.DoResign(turn)}");
            }

            log.Add(State(pool));
        }

        return (Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', log)))), log);
    }

    /// <summary>A shot result: maybe a first contact and a cushion, some balls pocketed, the rest somewhere on the table.</summary>
    private static ShotResult MadeUpResult(PoolGame pool, Lcg48Random random)
    {
        var result = new ShotResult();
        var balls = pool.Balls.Length;
        result.TurnCollided = random.NextInt(5) != 0;
        result.SideCollided = random.NextBoolean();

        if (result.TurnCollided)
        {
            result.FirstCollidedBall = random.NextInt(balls);
        }

        var pockets = random.NextInt(4) == 0 ? 0 : random.NextInt(3) + 1;
        var pocketed = new HashSet<int>();

        for (var i = 0; i < pockets; i++)
        {
            pocketed.Add(random.NextInt(5) == 0 ? 0 : random.NextInt(balls));
        }

        foreach (var index in pocketed)
        {
            result.TurnPocketed.Add(index);
        }

        for (var index = 0; index < balls; index++)
        {
            var ball = pool.Balls[index];
            var inPocket = pocketed.Contains(index) || ball.InSlot && random.NextInt(4) != 0;
            result.TurnInArea.Add(index);
            result.TurnInArea.Add(Fixed.FromInt(40 + random.NextInt(460)).Raw);
            result.TurnInArea.Add(Fixed.FromInt(40 + random.NextInt(220)).Raw);
            result.TurnInArea.Add(inPocket ? random.NextInt(6) : -1);
        }

        return result;
    }

    private static string State(PoolGame pool)
    {
        if (pool.Balls is null || pool.Rules is null)
        {
            return "state none";
        }

        var writer = new JavaDataWriter(4096);
        pool.Write(writer);
        var balls = string.Join(",", pool.Balls.Select(ball => string.Create(CultureInfo.InvariantCulture, $"{(int)ball.Group}:{ball.X.Raw}:{ball.Y.Raw}:{ball.PocketIndex}")));

        return string.Create(CultureInfo.InvariantCulture,
            $"state turn={pool.Turn} phase={(int)pool.Phase} groups={(int)pool.Group0}/{(int)pool.Group1} inHand={pool.InitialAimState} running={pool.Running} balls={balls} wire={Convert.ToHexString(SHA256.HashData(writer.WrittenMemory.Span))}");
    }

    private sealed class Recorder(List<string> log, Func<PoolGame> game) : NullPoolHandler
    {
        public override void OnGroupsAssigned(BallGroup type0) => log.Add($"groups {(int)type0}");

        public override void HandleCollision(CollisionKind kind) => log.Add($"collision {(int)kind}");

        public override void HandleSetPosition(int index, BallPositionKind kind, Fixed x, Fixed y, YIVector? roll, Vel? spin) =>
            log.Add(string.Create(CultureInfo.InvariantCulture, $"position {index} {(int)kind} {x.Raw} {y.Raw}"));

        public override void OnChooseGroup(int turn) => log.Add($"chooseGroup {turn}");

        public override void OnGameOver(IWireSerializable result)
        {
            var writer = new JavaDataWriter(64);
            result.Write(writer);
            log.Add($"gameOver {Convert.ToHexString(writer.WrittenMemory.Span)}");
        }

        public override void OnTurnChanged(int turn, bool ballInHand) => log.Add($"turn {turn} {ballInHand}");

        public override void OnPocketSelected(int pocket) => log.Add($"pocket {pocket}");

        public override void OnBallPlaced(PoolBall ball) => log.Add($"placed {ball.Index}");

        public override void OnTableReset() => log.Add($"tableReset {game().Turn}");

        public override void HandleStart() => log.Add("start");

        public override void HandleStop(IWireSerializable? data) => log.Add("stop");

        public override string? GetSeatName(int seat) => $"seat{seat}";
    }
}
