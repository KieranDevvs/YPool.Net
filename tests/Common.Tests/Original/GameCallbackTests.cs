using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Xunit;
using YPool.Common.Protocol.Wire;
using YPool.Original;
using YPool.Original.Numerics;
using YPool.Original.Pool;
using static YPool.Common.Tests.TestData;

namespace YPool.Common.Tests.Original;

/// <summary>
/// What the game tells its handler, and the rules' state, through every recorded game: each callback with its
/// arguments (ball position kinds, collision kinds, groups, turns), and after every callback that ends a step of
/// play the phase, the groups, every ball's group and the game's serialised form. Pinned by digest per trace in
/// baselines/physics/callbacks.txt (set YPOOL_RECORD_BASELINES=1 to rewrite it, only when a change is meant).
/// Codes are written as their numbers, so the digests don't depend on how the code names them.
/// </summary>
public class GameCallbackTests
{
    private static readonly string BaselinePath = PathOf("physics", "callbacks.txt");

    public static TheoryData<string> Traces() => TraceReplayTests.Traces();

    [Theory]
    [MemberData(nameof(Traces))]
    public void CallbacksAndRulesStateMatchTheRecording(string file)
    {
        var (digest, count) = Record(file);
        var line = $"{file} {count} {digest}";

        if (Environment.GetEnvironmentVariable("YPOOL_RECORD_BASELINES") == "1")
        {
            lock (typeof(GameCallbackTests))
            {
                var lines = File.Exists(BaselinePath) ? File.ReadAllLines(BaselinePath).Where(existing => !existing.StartsWith($"{file} ", StringComparison.Ordinal)).ToList() : [];
                lines.Add(line);
                File.WriteAllLines(BaselinePath, lines.OrderBy(existing => existing, StringComparer.Ordinal));
            }

            return;
        }

        var expected = File.ReadAllLines(BaselinePath).Single(existing => existing.StartsWith($"{file} ", StringComparison.Ordinal));
        Assert.Equal(expected, line);
    }

    [Fact]
    public void EveryTraceHasARecording() =>
        Assert.Equal(Directory.GetFiles(PathOf("physics", "po"), "*.trace.gz").Select(Path.GetFileName).Order(StringComparer.Ordinal), File.ReadAllLines(BaselinePath).Select(line => line.Split(" ")[0]));

    private static (string Digest, int Count) Record(string file)
    {
        var log = new List<string>();
        PoolSim? sim = null;
        sim = new PoolSim { Handlers = () => new RecordingHandler(log, () => sim!.Pool) };
        TraceReplayTests.Replay(file, restore: false, sim);
        var text = string.Join('\n', log);

        // For finding a difference: YPOOL_DUMP_CALLBACKS=<folder> writes each trace's callbacks there.
        if (Environment.GetEnvironmentVariable("YPOOL_DUMP_CALLBACKS") is { Length: > 0 } folder)
        {
            File.WriteAllText(Path.Combine(folder, $"{file}.txt"), text);
        }

        return (Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))), log.Count);
    }

    private sealed class RecordingHandler(List<string> log, Func<PoolGame> game) : NullPoolHandler
    {
        private static string Number(Fixed value) => value.Raw.ToString(CultureInfo.InvariantCulture);

        private void Add(string text) => log.Add(text);

        /// <summary>The rules' state: phase, groups, each ball's group, and the game's serialised form.</summary>
        private void State(string when)
        {
            var pool = game();

            if (pool?.Balls is null || pool.Rules is null)
            {
                return;
            }

            var writer = new JavaDataWriter(4096);
            pool.Write(writer);
            var balls = string.Join(",", pool.Balls.Select(ball => ((int)ball.Group).ToString(CultureInfo.InvariantCulture)));
            Add(string.Create(CultureInfo.InvariantCulture,
                $"state@{when} phase={(int)pool.Phase} groups={(int)pool.Group0}/{(int)pool.Group1} balls={balls} wire={Convert.ToHexString(SHA256.HashData(writer.WrittenMemory.Span))}"));
        }

        public override void HandleStart() => Add("start");

        public override void HandleStartTick(int time) => Add($"startTick {time}");

        public override void HandleStop(IWireSerializable? data) => Add("stop");

        public override void HandleStopTick() => Add("stopTick");

        public override void HandleUpdateStatus(bool allSeatsStarted) => Add($"status {allSeatsStarted}");

        public override void OnTurnTimeElapsed() => Add("timeElapsed");

        public override void OnGroupsAssigned(BallGroup type0) => Add($"groups {(int)type0}");

        public override void HandleCollision(CollisionKind kind) => Add($"collision {(int)kind}");

        public override void HandleFirstContact(PoolBall ball) => Add($"firstContact {ball.Index}");

        public override void HandleIterate() => Add("iterate");

        public override void HandleSetPosition(int index, BallPositionKind kind, Fixed x, Fixed y, YIVector? roll, Vel? spin) =>
            Add($"position {index} {(int)kind} {Number(x)} {Number(y)} {(roll is null ? "-" : $"{Number(roll.X)},{Number(roll.Y)}")} {(spin is null ? "-" : Number(spin.Spin))}");

        public override void HandleShiftFromIntersect()
        {
            Add("shiftFromIntersect");
            State("shift");
        }

        public override void HandleStopMoving()
        {
            Add("stopMoving");
            State("stopMoving");
        }

        public override void HandleUpdateCue(int turn) => Add($"updateCue {turn}");

        public override void HandleUpdateEnglish(int turn) => Add($"updateEnglish {turn}");

        public override void OnChooseGroup(int turn)
        {
            Add($"chooseGroup {turn}");
            State("chooseGroup");
        }

        public override void OnGameOver(IWireSerializable result)
        {
            var writer = new JavaDataWriter(256);
            result.Write(writer);
            Add($"gameOver {Convert.ToHexString(writer.WrittenMemory.Span)}");
        }

        public override void OnBallPlaced(PoolBall ball) => Add($"placed {ball.Index}");

        public override void OnStateLoaded() => Add("stateLoaded");

        public override void OnGameStarted() => Add("gameStarted");

        public override void OnPocketSelected(int pocket) => Add($"pocket {pocket}");

        public override void OnTableReset() => Add("tableReset");

        public override void OnStrike(int turn)
        {
            Add($"strike {turn}");
            State("strike");
        }

        public override void OnTurnChanged(int turn, bool ballInHand)
        {
            Add($"turn {turn} {ballInHand}");
            State("turn");
        }
    }
}
