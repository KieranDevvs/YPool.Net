using System.Collections.Generic;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace YPool.Common.Tests.Fuzz;


/// <summary>
/// Plays made-up shots (<see cref="ShotGenerator"/>) on every thread, each thread filling its own batch of columns
/// (<see cref="ShotBatch"/>) and checking it whole when it's full (<see cref="ShotChecks"/>): the shots share nothing,
/// so the threads don't wait for one another, and nothing is allocated per tick. One shot in
/// <see cref="FuzzOptions.SteerEvery"/> is instead one that came near a limit, varied by a hair: the threads share
/// those (<see cref="NearMissPool"/>), each batch's offered when it's checked.
/// </summary>
public static class PhysicsFuzzer
{
    /// <summary>Shot numbers a thread takes at a time.</summary>
    private const int Chunk = 64;

    public static FuzzFindings Run(FuzzOptions options, Action<long>? progress = null)
    {
        var findings = new FuzzFindings();
        var next = options.First;
        var end = options.First + options.Shots;
        var watch = Stopwatch.StartNew();
        var played = 0L;
        var gate = new object();
        var steering = new NearMissPool();
        var nearMisses = Array.Empty<FuzzShot>();

        // Each thread's shot and when it started on it: a shot taking too long is reported as hung.
        var playing = new FuzzShot?[options.Threads];
        var since = new long[options.Threads];
        var reported = new bool[options.Threads];
        using var watchdog = new Timer(_ =>
        {
            for (var thread = 0; thread < playing.Length; thread++)
            {
                if (Volatile.Read(ref playing[thread]) is { } shot && !reported[thread]
                    && Stopwatch.GetElapsedTime(Volatile.Read(ref since[thread])) > options.HangAfter)
                {
                    reported[thread] = true;
                    options.Hung?.Invoke(shot);
                }
            }
        }, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));

        Parallel.For(0, options.Threads, new ParallelOptions { MaxDegreeOfParallelism = options.Threads }, thread =>
        {
            var batch = new ShotBatch(options.BatchRows);
            var again = new ShotBatch(1);
            var mine = new FuzzFindings();
            var offered = new NearMissPool();

            while (true)
            {
                var from = Interlocked.Add(ref next, Chunk) - Chunk;

                if (from >= end || (options.Duration is { } duration && watch.Elapsed >= duration))
                {
                    break;
                }

                for (var number = from; number < Math.Min(from + Chunk, end); number++)
                {
                    if (batch.IsFull)
                    {
                        var checking = Stopwatch.GetTimestamp();
                        ShotChecks.Check(batch, options.Limits, mine, offered);
                        mine.CheckTime += Stopwatch.GetTimestamp() - checking;
                        batch.Clear();

                        lock (gate)
                        {
                            steering.TakeFrom(offered);
                            Volatile.Write(ref nearMisses, steering.Shots());
                        }
                    }

                    var generating = Stopwatch.GetTimestamp();
                    var shot = Next(options, number, Volatile.Read(ref nearMisses), mine);
                    var playStart = Stopwatch.GetTimestamp();
                    mine.GenerateTime += playStart - generating;
                    Volatile.Write(ref since[thread], Stopwatch.GetTimestamp());
                    Volatile.Write(ref playing[thread], shot);

                    var diagnose = options.DiagnoseEvery > 0 && number % options.DiagnoseEvery == 0;

                    var played = batch.Play(shot, diagnose);
                    mine.PlayTime += Stopwatch.GetTimestamp() - playStart;

                    if (played && options.DeterminismEvery > 0 && number % options.DeterminismEvery == 0)
                    {
                        CheckDeterminism(batch, again, mine);
                    }
                }

                progress?.Invoke(Interlocked.Add(ref played, Math.Min(Chunk, end - from)));
            }

            Volatile.Write(ref playing[thread], null);
            ShotChecks.Check(batch, options.Limits, mine, offered);

            lock (gate)
            {
                steering.TakeFrom(offered);
                findings.Merge(mine);
            }
        });

        findings.NearMisses.TakeFrom(steering);

        return findings;
    }

    /// <summary>Shot <paramref name="number"/>: a near miss varied by a hair, one in <see cref="FuzzOptions.SteerEvery"/>, or made up.</summary>
    private static FuzzShot Next(FuzzOptions options, long number, FuzzShot[] nearMisses, FuzzFindings findings)
    {
        if (options.SteerEvery > 0 && number % options.SteerEvery == options.SteerEvery - 1 && nearMisses.Length > 0)
        {
            var random = new Random(ShotGenerator.Mix(options.Seed, number) ^ 0x2545F491);
            var parent = nearMisses[random.Next(nearMisses.Length)];
            findings.Varied++;

            return ShotVariation.Vary(parent, random, 1, options.Seed, number, parent.Root);
        }

        var shot = ShotGenerator.Generate(options.Seed, number);
        findings.Real += shot.Scenario == FuzzScenario.Real ? 1 : 0;

        return shot;
    }

    /// <summary>The shot just played into <paramref name="batch"/>, played again: every tick must be the same.</summary>
    private static void CheckDeterminism(ShotBatch batch, ShotBatch again, FuzzFindings findings)
    {
        var first = batch.Shots[^1];
        again.Clear();
        again.Play(first.Shot);
        var second = again.Shots[0];
        var tick = FirstDifference(batch, first, again, second);

        if (tick >= 0)
        {
            findings.Add(new FuzzViolation(FuzzViolationKind.Nondeterministic, first.Shot, tick, -1, -1, 0, 0));
        }
    }

    /// <summary>The first tick at which two plays of a shot differ (-1: none).</summary>
    private static int FirstDifference(ShotBatch firstBatch, BatchShot first, ShotBatch secondBatch, BatchShot second)
    {
        var length = Math.Min(first.Length, second.Length);

        foreach (var (left, right) in new[]
        {
            (firstBatch.X, secondBatch.X), (firstBatch.Y, secondBatch.Y), (firstBatch.VelocityX, secondBatch.VelocityX),
            (firstBatch.VelocityY, secondBatch.VelocityY), (firstBatch.Slot, secondBatch.Slot),
        })
        {
            var played = left.AsSpan(first.Start * ShotBatch.Balls, length * ShotBatch.Balls);
            var playedAgain = right.AsSpan(second.Start * ShotBatch.Balls, length * ShotBatch.Balls);
            var index = played.CommonPrefixLength(playedAgain);

            if (index < played.Length)
            {
                return index / ShotBatch.Balls;
            }
        }

        return first.Length == second.Length ? -1 : length;
    }

    /// <summary>
    /// <paramref name="violation"/>'s shot with as few balls on the table as still break the same rule: each object
    /// ball taken off in turn, kept off when the rule is still broken without it.
    /// </summary>
    public static FuzzShot Shrink(FuzzViolation violation, FuzzLimits limits)
    {
        var shot = violation.Shot;
        var batch = new ShotBatch(1);

        for (var ball = FuzzShot.BallCount - 1; ball > 0; ball--)
        {
            if (shot.Off[ball] || ball == violation.Ball || ball == violation.Other)
            {
                continue;
            }

            var smaller = shot.Without(ball);

            if (Breaks(smaller, violation.Kind, batch, limits))
            {
                shot = smaller;
            }
        }

        return shot;
    }

    /// <summary>Whether <paramref name="shot"/> breaks a rule of the kind <paramref name="kind"/>.</summary>
    public static bool Breaks(FuzzShot shot, FuzzViolationKind kind, ShotBatch batch, FuzzLimits limits)
    {
        batch.Clear();

        if (!batch.Play(shot))
        {
            return false;
        }

        var findings = new FuzzFindings();
        ShotChecks.Check(batch, limits, findings);

        return findings.Counts.GetValueOrDefault(kind) > 0;
    }
}
