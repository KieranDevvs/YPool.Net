using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using YPool.Common.Tests.Fuzz;

namespace YPool.Common.Tests;

/// <summary>
/// The physics fuzzer (tests/Common.Tests/Fuzz; tools/YPool.PhysicsFuzz runs it for millions of shots): its shots, its
/// checks, and a short run of it.
/// </summary>
public class PhysicsFuzzTests
{
    /// <summary>The short run: the same shots every time.</summary>
    private static readonly FuzzOptions QuickRun = new() { Seed = 20261107, Shots = 20_000 };

    [Fact]
    public void AShotIsMadeTheSameFromItsSeedAndNumberAlone()
    {
        var shot = ShotGenerator.Generate(7, 123_456);
        var again = ShotGenerator.Generate(7, 123_456);
        var other = ShotGenerator.Generate(7, 123_457);

        Assert.Equal(shot.X, again.X);
        Assert.Equal(shot.Y, again.Y);
        Assert.Equal(shot.Off, again.Off);
        Assert.Equal((shot.CueTip.X, shot.CueTip.Y, shot.English.X, shot.English.Y), (again.CueTip.X, again.CueTip.Y, again.English.X, again.English.Y));
        Assert.Equal(shot.Scenario, again.Scenario);
        Assert.False(shot.X.SequenceEqual(other.X) && shot.Y.SequenceEqual(other.Y));
    }

    private static bool IsOnTable(double x, double y) => x >= ShotGenerator.Left && x <= ShotGenerator.Right && y >= ShotGenerator.Top && y <= ShotGenerator.Bottom;

    [Fact]
    public void MadeUpTablesAreTablesThatCouldHappen()
    {
        var scenarios = new HashSet<FuzzScenario>();

        for (var number = 0; number < 3000; number++)
        {
            var shot = ShotGenerator.Generate(1, number);
            scenarios.Add(shot.Scenario);
            Assert.False(shot.Off[0], "the cue ball is on the table");
            Assert.True(shot.OnTable >= 2, $"{shot}: a ball to hit");

            for (var ball = 0; ball < FuzzShot.BallCount; ball++)
            {
                if (shot.Off[ball])
                {
                    continue;
                }

                // A real game's balls are where they were (one can be at rest in a pocket's mouth).
                Assert.True(shot.Scenario == FuzzScenario.Real || IsOnTable(shot.X[ball] / 65536.0, shot.Y[ball] / 65536.0),
                    $"{shot}: ball {ball} off the table");

                for (var other = ball + 1; other < FuzzShot.BallCount; other++)
                {
                    if (!shot.Off[other])
                    {
                        var apartX = (shot.X[ball] - (double)shot.X[other]) / 65536;
                        var apartY = (shot.Y[ball] - (double)shot.Y[other]) / 65536;
                        // Balls at rest in a real game touch a hair inside each other.
                        Assert.True(Math.Sqrt(apartX * apartX + apartY * apartY) >= (shot.Scenario == FuzzScenario.Real ? 19.9 : 19.999),
                            $"{shot}: balls {ball} and {other} overlap");
                    }
                }
            }
        }

        Assert.Equal(Enum.GetValues<FuzzScenario>().Length, scenarios.Count);
    }

    /// <summary>A shot's rows, played, with one value then changed to break a rule: the checks find exactly that.</summary>
    [Theory]
    [InlineData(FuzzViolationKind.Jump)]
    [InlineData(FuzzViolationKind.Overlap)]
    [InlineData(FuzzViolationKind.OffTable)]
    [InlineData(FuzzViolationKind.SpeedUp)]
    public void TheChecksFindABrokenRule(FuzzViolationKind kind)
    {
        // A quiet shot: an open table that keeps every rule.
        var batch = new ShotBatch(1);
        FuzzShot? shot = null;

        for (var number = 0; shot is null; number++)
        {
            var candidate = ShotGenerator.Generate(3, number);

            if (candidate.Scenario == FuzzScenario.Open && !PhysicsFuzzer.Breaks(candidate, kind, batch, new FuzzLimits())
                && batch.Shots[0].Length > 30 && Clean(batch))
            {
                shot = candidate;
            }
        }

        // Ball 1 (on the table, whatever the shot) in row 20.
        var row = batch.Shots[0].Start + 20;
        var cell = row * ShotBatch.Balls + 1;

        switch (kind)
        {
            case FuzzViolationKind.Jump:
                batch.X[cell] += 40 << 16;
                batch.X[cell] = Math.Clamp(batch.X[cell], ShotChecks.InLeft, ShotChecks.InRight - 1);
                batch.X[cell + ShotBatch.Balls] = batch.X[cell - ShotBatch.Balls];
                break;
            case FuzzViolationKind.Overlap:
                batch.X[cell] = batch.X[cell - 1] + (5 << 16);
                batch.Y[cell] = batch.Y[cell - 1];
                break;
            case FuzzViolationKind.OffTable:
                // A quarter of the way along the top cushion: past it, and nowhere near a pocket.
                batch.X[cell] = ShotChecks.InLeft + (ShotChecks.InRight - ShotChecks.InLeft) / 4;
                batch.Y[cell] = ShotChecks.InTop - (5 << 16);
                break;
            default:
                batch.VelocityX[cell] = 100 << 16;
                break;
        }

        var findings = new FuzzFindings();
        ShotChecks.Check(batch, new FuzzLimits(), findings);

        Assert.True(findings.Counts.GetValueOrDefault(kind) > 0, $"no {kind} found in {shot}");
        Assert.Contains(findings.Violations, violation => violation.Kind == kind && violation.Tick is 19 or 20 or 21);
    }

    private static bool Clean(ShotBatch batch)
    {
        var findings = new FuzzFindings();
        ShotChecks.Check(batch, new FuzzLimits(), findings);

        return findings.Total == 0;
    }

    /// <summary>
    /// A short run: no shot hangs, goes on for ever, leaves the table, or plays differently a second time; and, without
    /// the near misses varied (they depend on which shots came first), a run finds the same again: the same shots,
    /// whatever thread played them.
    /// </summary>
    [Fact]
    public void AShortRunHasNoShotThatHangsLeavesTheTableOrPlaysTwoWays()
    {
        var made = QuickRun with { SteerEvery = 0 };
        var findings = PhysicsFuzzer.Run(made with { Hung = shot => throw new TimeoutException($"{shot} hung") });

        Assert.Equal(QuickRun.Shots, findings.Shots);
        Assert.Equal(0, findings.Varied);
        Assert.True(findings.Real > 0, "real games' shots played");
        Assert.Equal(0, findings.Counts.GetValueOrDefault(FuzzViolationKind.NeverStopped));
        Assert.Equal(0, findings.Counts.GetValueOrDefault(FuzzViolationKind.OffTable));
        Assert.Equal(0, findings.Counts.GetValueOrDefault(FuzzViolationKind.Nondeterministic));

        var again = PhysicsFuzzer.Run(made with { Threads = 3 });
        Assert.Equal(findings.Ticks, again.Ticks);
        Assert.Equal(findings.Counts.OrderBy(pair => pair.Key), again.Counts.OrderBy(pair => pair.Key));
    }

    /// <summary>
    /// Every rule, every shot of the short run, a quarter of them near misses varied by a hair. (Millions of shots
    /// may still find one in a few million: a ball wedged against a cushion put back a pixel or two into another; see
    /// the README's Fuzzing the physics.)
    /// </summary>
    [Fact]
    public void AShortRunKeepsEveryRule()
    {
        var findings = PhysicsFuzzer.Run(QuickRun);
        Assert.True(findings.Varied > QuickRun.Shots / 8, $"{findings.Varied} near misses varied");

        Assert.True(findings.Total == 0, string.Join(Environment.NewLine, findings.Violations.Take(20)));
    }
}
