using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Xunit;
using YPool.Original.Numerics;
using YPool.Original.Pool;
using static YPool.Common.Tests.TestData;

namespace YPool.Common.Tests.Original;

/// <summary>
/// Replays every golden trace recorded from the original physics (baselines/physics/po) against the C# port
/// and requires a bit-for-bit match: per-tick state CRC (positions, velocities, spins and the hidden
/// vector caches), periodic full snapshots, and the rules outcome after every shot.
/// </summary>
public class TraceReplayTests
{
    public static TheoryData<string> Traces()
    {
        var data = new TheoryData<string>();

        foreach (var path in Directory.GetFiles(PathOf("physics", "po"), "*.trace.gz").OrderBy(filePath => filePath, StringComparer.Ordinal))
        {
            data.Add(Path.GetFileName(path));
        }

        return data;
    }

    [Fact]
    public void AllScenariosArePresent() => Assert.Equal(24, Traces().Count);

    [Theory]
    [MemberData(nameof(Traces))]
    public void ReplayMatchesBaseline(string file) => Replay(file, restore: false);

    /// <summary>
    /// The same replay, but before every shot and every 23 ticks during a shot the game is captured with
    /// <see cref="PoolSnapshot"/> and the run continues in a brand-new game restored from it. Every later tick must
    /// still match the original bit for bit, so the snapshot holds everything the physics depends on.
    /// </summary>
    [Theory]
    [MemberData(nameof(Traces))]
    public void ReplayMatchesBaselineThroughSnapshots(string file) => Replay(file, restore: true);

    /// <summary>
    /// <see cref="ShotReplay"/> (what the shot recorder uses): from the state captured before each strike, the replay
    /// must stop on the same tick as the original with the same final state, caches included.
    /// </summary>
    [Theory]
    [MemberData(nameof(Traces))]
    public void ShotReplayFromCapturedStateMatchesBaseline(string file)
    {
        var sim = new PoolSim();
        var jumps = new List<string>();
        string? game = null;
        ShotReplay? replay = null;
        var shots = 0;
        var lineNo = 0;

        foreach (var line in ReadLines(PathOf("physics", "po", file)))
        {
            lineNo++;
            var space = line.IndexOf(' ');
            var kind = space < 0 ? line : line[..space];
            var rest = space < 0 ? "" : line[(space + 1)..];

            switch (kind)
            {
                case "game":
                    game = rest;
                    sim.NewGame(game);
                    break;
                case "newgame":
                    sim.NewGame(game!);
                    break;
                case "select":
                    sim.Pool.SelectGroup(sim.Pool.Turn, BallGroup.Solids);
                    break;
                case "place":
                {
                    var fields = Fields(rest);
                    sim.Pool.DoUpdatePlacedBall(sim.Pool.Turn, int.Parse(fields["index"], CultureInfo.InvariantCulture),
                        Fixed.FromFloat((float)double.Parse(fields["x"], CultureInfo.InvariantCulture)),
                        Fixed.FromFloat((float)double.Parse(fields["y"], CultureInfo.InvariantCulture)));

                    break;
                }
                case "input":
                {
                    var fields = Fields(rest);

                    YIPoint ReadPoint(string key)
                    {
                        var xy = fields[key].Split(',');
                        return new YIPoint(Fixed.FromRaw(Hex32(xy[0])), Fixed.FromRaw(Hex32(xy[1])));
                    }

                    var strike = new StrikeInfo(int.Parse(fields["turn"], CultureInfo.InvariantCulture), int.Parse(fields["index"], CultureInfo.InvariantCulture),
                        ReadPoint("cueDist"), ReadPoint("english"), ReadPoint("firstColl"), int.Parse(fields["collBall"], CultureInfo.InvariantCulture));
                    replay = ShotReplay.Run(PoolSim.Properties(game!), 2, PoolSnapshot.Capture(sim.Pool), strike, recordFrames: false, applyRules: false);
                    Assert.Equal(fields["accepted"] == "true", replay.Accepted);
                    sim.Strike(strike.Turn, strike.Index, strike.CueTip, strike.EnglishOffset, strike.FirstContact, strike.HintBall);
                    shots++;

                    break;
                }
                case "t":
                    sim.Tick();
                    break;
                case "stop":
                    if (replay is { Accepted: true } && !rest.Contains("TIMEOUT", StringComparison.Ordinal))
                    {
                        Assert.Equal($"ticks={replay.Ticks}", rest.Split(' ')[0]);
                    }

                    break;
                case "final":
                    if (replay is { Accepted: true, Stopped: true })
                    {
                        Assert.True(rest == PoolSim.StateLineOf(replay.Game), $"{file}:{lineNo} replayed final state differs (shot {shots})");
                    }

                    if (replay is not null)
                    {
                        jumps.AddRange(replay.Events.Where(replayEvent => replayEvent.What == "jump").Select(replayEvent => $"shot {shots} {replayEvent}"));

                        if (file == "8ball_game_fuzz_b.trace.gz" && shots == 46)
                        {
                            Assert.Contains(replay.Suspicious, replayEvent => replayEvent is { Tick: 122, Ball: 4, What: "shift from intersect (was overlapping ball 9)" }
                                && Math.Abs(replayEvent.Distance - 12.0) < 0.01);
                        }
                    }

                    sim.ApplyRules();
                    replay = null;
                    break;
            }
        }

        Assert.True(shots > 0);
        // On real shots the jump check never fires: the engine's own fix-ups are reported by name instead (the
        // recorded shots include three "shift from intersect" moves, one of 12 px in 8ball_game_fuzz_b shot 46).
        Assert.True(jumps.Count == 0, string.Join("\n", jumps.Take(10)));
    }

    internal static void Replay(string file, bool restore, PoolSim? simulation = null)
    {
        var sim = simulation ?? new PoolSim();
        var restores = 0;

        void Restore()
        {
            sim.ContinueInFreshGame(PoolSnapshot.Capture(sim.Pool), viaNamedValues: restores % 3 == 2);
            restores++;
        }

        string? game = null;
        string? lastGoodSnap = null;
        var ticks = 0;
        var totalTicks = 0;
        var shots = 0;
        var lineNo = 0;

        foreach (var line in ReadLines(PathOf("physics", "po", file)))
        {
            lineNo++;
            var space = line.IndexOf(' ');
            var kind = space < 0 ? line : line[..space];
            var rest = space < 0 ? "" : line[(space + 1)..];

            void Expect(string expected, string actual, string what)
            {
                if (expected != actual)
                {
                    Assert.Fail($"{file}:{lineNo} {what} differs (shot {shots}, tick {ticks}).\n{DescribeDifferences(expected, actual)}\nlast matching snapshot: {lastGoodSnap ?? "(none)"}");
                }
            }

            switch (kind)
            {
                case "YPOOL-TRACE":
                case "variant":
                case "scenario":
                case "shot":
                case "note":
                case "end":
                case "HANG":
                    break;
                case "game":
                    game = rest;
                    sim.NewGame(game);
                    break;
                case "newgame":
                    sim.NewGame(game!);
                    break;
                case "init":
                    Expect(rest, sim.StateLine(), "initial state");
                    break;
                case "select":
                {
                    var ok = sim.Pool.SelectGroup(sim.Pool.Turn, BallGroup.Solids);
                    Assert.Equal(rest.EndsWith("ok=true", StringComparison.Ordinal), ok);

                    break;
                }
                case "place":
                {
                    var fields = Fields(rest);
                    var index = int.Parse(fields["index"], CultureInfo.InvariantCulture);
                    var x = Fixed.FromFloat((float)double.Parse(fields["x"], CultureInfo.InvariantCulture));
                    var y = Fixed.FromFloat((float)double.Parse(fields["y"], CultureInfo.InvariantCulture));
                    Assert.True(sim.Pool.DoUpdatePlacedBall(sim.Pool.Turn, index, x, y), $"{file}:{lineNo} placement rejected");

                    break;
                }
                case "input":
                {
                    var fields = Fields(rest);
                    var turn = int.Parse(fields["turn"], CultureInfo.InvariantCulture);
                    var index = int.Parse(fields["index"], CultureInfo.InvariantCulture);

                    YIPoint ReadPoint(string key)
                    {
                        var xy = fields[key].Split(',');
                        return new YIPoint(Fixed.FromRaw(Hex32(xy[0])), Fixed.FromRaw(Hex32(xy[1])));
                    }

                    if (restore)
                        {
                            Restore();
                        }

                        var accepted = sim.Strike(turn, index, ReadPoint("cueDist"), ReadPoint("english"), ReadPoint("firstColl"), int.Parse(fields["collBall"], CultureInfo.InvariantCulture));
                    Assert.Equal(fields["accepted"] == "true", accepted);
                    shots++;
                    ticks = 0;

                    break;
                }
                case "t":
                {
                    var parts = rest.Split(' ');

                    if (restore && ticks % 23 == 7)
                        {
                            Restore();
                        }

                        sim.Tick();
                    ticks++;
                    totalTicks++;
                    Assert.Equal(int.Parse(parts[0], CultureInfo.InvariantCulture), ticks);
                    var expected = Convert.ToUInt32(parts[1], 16);
                    var actual = Crc32.Compute(sim.StateBytes());

                    if (expected != actual)
                        {
                            Assert.Fail($"{file}:{lineNo} state CRC differs at shot {shots} tick {ticks}: expected {expected:x8}, got {actual:x8}.\nC# state now: {sim.StateLine()}\nlast matching snapshot: {lastGoodSnap ?? "(none)"}");
                        }

                        break;
                }
                case "stop":
                    Assert.Equal($"ticks={ticks}", rest.Split(' ')[0]);

                    if (!rest.Contains("TIMEOUT", StringComparison.Ordinal))
                    {
                        Assert.False(sim.Moving(), $"{file}:{lineNo} C# still moving at stop");
                    }

                    break;
                case "final":
                    Expect(rest, sim.StateLine(), "final state");
                    sim.ApplyRules();
                    break;
                case "rules":
                    Expect(rest, sim.RulesLine(), "rules");
                    break;
                case "after":
                    Expect(rest, sim.StateLine(), "state after rules");
                    break;
                case "snap":
                {
                    var state = rest[(rest.IndexOf(' ') + 1)..];
                    Expect(state, sim.StateLine(), "snapshot");
                    lastGoodSnap = $"tick {ticks} of shot {shots}";

                    break;
                }
                default:
                    throw new InvalidDataException($"{file}:{lineNo}: unknown record '{kind}'");
            }
        }

        Assert.True(shots > 0 && totalTicks > 0, "trace had no shots");

        if (restore)
        {
            Assert.True(restores >= shots);
        }
    }

    private static Dictionary<string, string> Fields(string text) =>
        text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(token => token.Split('=', 2)).ToDictionary(pair => pair[0], pair => pair[1]);

    /// <summary>Shows which space-separated entries (balls) differ.</summary>
    private static string DescribeDifferences(string expected, string actual)
    {
        var expectedEntries = expected.Split(' ');
        var actualEntries = actual.Split(' ');
        var lines = new List<string>();

        for (var i = 0; i < Math.Max(expectedEntries.Length, actualEntries.Length); i++)
        {
            var expectedEntry = i < expectedEntries.Length ? expectedEntries[i] : "(missing)";
            var actualEntry = i < actualEntries.Length ? actualEntries[i] : "(missing)";

            if (expectedEntry != actualEntry)
            {
                lines.Add($"  expected {expectedEntry}\n  actual   {actualEntry}");
            }
        }

        return lines.Count == 0 ? "  (no field difference)" : string.Join('\n', lines.Take(6));
    }
}
