using System;
using System.Collections.Generic;

namespace YPool.Common.Tests.Fuzz;

/// <summary>What fuzzing found: the rules broken (the first few of each kind kept, all counted) and how close it came to the limits.</summary>
public sealed class FuzzFindings
{
    /// <summary>How many of each kind are kept to show (all are counted).</summary>
    public const int Kept = 25;

    public long Shots { get; set; }

    /// <summary>Time spent (<see cref="System.Diagnostics.Stopwatch"/> ticks, all threads together) making up the shots, playing them, and checking them.</summary>
    public long GenerateTime { get; set; }

    public long PlayTime { get; set; }

    public long CheckTime { get; set; }

    public long Ticks { get; set; }

    /// <summary>How many of the shots were near misses varied (<see cref="FuzzOptions.SteerEvery"/>).</summary>
    public long Varied { get; set; }

    /// <summary>How many were real games' shots (<see cref="FuzzScenario.Real"/>).</summary>
    public long Real { get; set; }

    /// <summary>The shots that came nearest each limit.</summary>
    public NearMissPool NearMisses { get; } = new();

    public Dictionary<FuzzViolationKind, long> Counts { get; } = [];

    public List<FuzzViolation> Violations { get; } = [];

    /// <summary>What the engine reported, by kind (collisions, cushions, its own direct moves of balls), over <see cref="Diagnosed"/> shots: how often its rarer paths ran.</summary>
    public Dictionary<string, long> FixUps { get; } = new(StringComparer.Ordinal);

    /// <summary>How many shots reported to <see cref="FixUps"/>.</summary>
    public long Diagnosed { get; set; }

    /// <summary>The closest two balls on the table came (pixels between centres).</summary>
    public double Closest { get; set; } = double.MaxValue;

    /// <summary>The most a ball moved in a tick beyond its faster speed of the tick's two ends (pixels).</summary>
    public double FurthestBeyondSpeed { get; set; } = double.MinValue;

    /// <summary>The fastest a ball went, as a multiple of what the strike can make it go.</summary>
    public double FastestAfterStrike { get; set; }

    public long Total
    {
        get
        {
            long total = 0;

            foreach (var count in Counts.Values)
            {
                total += count;
            }

            return total;
        }
    }

    public void Add(FuzzViolation violation)
    {
        var count = Counts.GetValueOrDefault(violation.Kind);
        Counts[violation.Kind] = count + 1;

        if (count < Kept)
        {
            Violations.Add(violation);
        }
    }

    /// <summary>Adds <paramref name="other"/>'s findings to these.</summary>
    public void Merge(FuzzFindings other)
    {
        Shots += other.Shots;
        Ticks += other.Ticks;
        Varied += other.Varied;
        Real += other.Real;
        NearMisses.TakeFrom(other.NearMisses);
        Diagnosed += other.Diagnosed;
        GenerateTime += other.GenerateTime;
        PlayTime += other.PlayTime;
        CheckTime += other.CheckTime;

        foreach (var violation in other.Violations)
        {
            if (Violations.FindAll(kept => kept.Kind == violation.Kind).Count < Kept)
            {
                Violations.Add(violation);
            }
        }

        foreach (var (kind, count) in other.Counts)
        {
            Counts[kind] = Counts.GetValueOrDefault(kind) + count;
        }

        foreach (var (what, count) in other.FixUps)
        {
            FixUps[what] = FixUps.GetValueOrDefault(what) + count;
        }

        Closest = Math.Min(Closest, other.Closest);
        FurthestBeyondSpeed = Math.Max(FurthestBeyondSpeed, other.FurthestBeyondSpeed);
        FastestAfterStrike = Math.Max(FastestAfterStrike, other.FastestAfterStrike);
    }
}
