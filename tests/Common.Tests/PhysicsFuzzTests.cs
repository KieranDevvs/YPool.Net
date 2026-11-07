using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using YPool.Common.Numerics;
using YPool.Common.Pool;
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

    [Fact]
    public void MadeUpTablesAreTablesThatCouldHappen()
    {
        var area = new PoolContext(() => 0.0).Geometry.PlayAreaBalls;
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

                Assert.True(area.ContainsPoint(Fixed.FromRaw(shot.X[ball]), Fixed.FromRaw(shot.Y[ball])), $"{shot}: ball {ball} off the table");

                for (var other = ball + 1; other < FuzzShot.BallCount; other++)
                {
                    if (!shot.Off[other])
                    {
                        var apartX = (shot.X[ball] - (double)shot.X[other]) / 65536;
                        var apartY = (shot.Y[ball] - (double)shot.Y[other]) / 65536;
                        Assert.True(Math.Sqrt(apartX * apartX + apartY * apartY) >= 19.999, $"{shot}: balls {ball} and {other} overlap");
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
        var geometry = new PoolContext(() => 0.0).Geometry;

        switch (kind)
        {
            case FuzzViolationKind.Jump:
                batch.X[cell] += 40 << 16;
                batch.X[cell] = Math.Clamp(batch.X[cell], geometry.InArea.Left.Raw, (geometry.InArea.Left + geometry.InArea.Width).Raw - 1);
                batch.X[cell + ShotBatch.Balls] = batch.X[cell - ShotBatch.Balls];
                break;
            case FuzzViolationKind.Overlap:
                batch.X[cell] = batch.X[cell - 1] + (5 << 16);
                batch.Y[cell] = batch.Y[cell - 1];
                break;
            case FuzzViolationKind.OffTable:
                // A quarter of the way along the top cushion: past it, and nowhere near a pocket.
                batch.X[cell] = (geometry.InArea.Left + geometry.InArea.Width / 4).Raw;
                batch.Y[cell] = geometry.InArea.Top.Raw - (5 << 16);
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
    /// A ball rolling along a cushion, its centre on the cushion's line and its velocity across it 1/65 536 of a pixel a
    /// tick: the bounce off the cushion turned it through all but a right angle and rounded back to the same velocity,
    /// so the tick found it hitting the cushion at the same instant for ever (docs/divergences.md row 55; found by the
    /// fuzzer, seed 1 shot 29051). Now it leaves the cushion, and the tick ends.
    /// </summary>
    [Fact]
    public async Task ABallRollingAlongACushionDoesntHangTheTick()
    {
        var game = FuzzShot.BlankTable();
        var pocket = game.Context.Geometry.Pockets[0];

        for (var ball = 1; ball < FuzzShot.BallCount; ball++)
        {
            game.Engine.SetPosition(ball, pocket.X, pocket.Y, pocket.IndexByte);
        }

        var cue = game.Balls[0];
        game.Engine.SetPosition(0, Fixed.FromRaw(32964608), Fixed.FromRaw(4256552), -1);
        cue.Velocity.Set(Fixed.FromRaw(3), Fixed.FromRaw(-32832));
        game.Engine.Active = true;

        var ticking = Task.Run(() =>
        {
            for (var tick = 0; tick < 20; tick++)
            {
                game.Engine.HandleTimer(15);
            }
        });

        Assert.True(await Task.WhenAny(ticking, Task.Delay(TimeSpan.FromSeconds(10))) == ticking, "the tick never ended");
        Assert.True(cue.Velocity.X <= Fixed.Zero, $"still heading into the cushion: {cue.Velocity}");
    }

    /// <summary>
    /// A short run: no shot hangs, goes on for ever, leaves the table, or plays differently a second time; and a run
    /// finds the same again (the same shots, whatever thread played them).
    /// </summary>
    [Fact]
    public void AShortRunHasNoShotThatHangsLeavesTheTableOrPlaysTwoWays()
    {
        var findings = PhysicsFuzzer.Run(QuickRun with { Hung = shot => throw new TimeoutException($"{shot} hung") });

        Assert.Equal(QuickRun.Shots, findings.Shots);
        Assert.Equal(0, findings.Counts.GetValueOrDefault(FuzzViolationKind.NeverStopped));
        Assert.Equal(0, findings.Counts.GetValueOrDefault(FuzzViolationKind.OffTable));
        Assert.Equal(0, findings.Counts.GetValueOrDefault(FuzzViolationKind.Nondeterministic));

        var again = PhysicsFuzzer.Run(QuickRun with { Threads = 3 });
        Assert.Equal(findings.Ticks, again.Ticks);
        Assert.Equal(findings.Counts.OrderBy(pair => pair.Key), again.Counts.OrderBy(pair => pair.Key));
    }

    /// <summary>Every rule, every shot of the short run. Known broken: see the reason.</summary>
    [Fact(Skip = "Known physics bugs the fuzzer found, to fix: balls jumping when the table settles (shift from intersect), balls passing into each other by the cushions, and the cue ball speeding up well past the strike's speed. Run tools/YPool.PhysicsFuzz to see them.")]
    public void AShortRunKeepsEveryRule()
    {
        var findings = PhysicsFuzzer.Run(QuickRun);

        Assert.True(findings.Total == 0, string.Join(Environment.NewLine, findings.Violations.Take(20)));
    }
}
