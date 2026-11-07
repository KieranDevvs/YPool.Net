using System;
using System.Collections.Generic;

namespace YPool.Common.Tests.Fuzz;

/// <summary>
/// The shots that came nearest each limit (<see cref="ShotChecks"/>: balls overlapping, a ball jumping, a ball
/// speeding up), by how near: 1 is the limit itself. The fuzzer varies them by a hair (<see cref="ShotVariation"/>):
/// bugs sit at edges, and a shot near one is where to look for it. A few of each line of varied shots are kept at
/// most, so one shot and its variations can't crowd out the rest.
/// </summary>
public sealed class NearMissPool
{
    /// <summary>The rules a shot can come near (the others, a ball off the table or never stopping, have no measure of nearness).</summary>
    public static readonly FuzzViolationKind[] Kinds = [FuzzViolationKind.Overlap, FuzzViolationKind.Jump, FuzzViolationKind.SpeedUp];

    /// <summary>How many shots are kept for each rule.</summary>
    public const int Capacity = 32;

    /// <summary>How many of one line (<see cref="FuzzShot.Root"/>) are kept for each rule.</summary>
    public const int PerRoot = 3;

    private readonly List<(double Nearness, FuzzShot Shot)>[] _kept = [[], [], []];

    /// <summary>Every shot kept, for the fuzzer to pick from (a new array each time).</summary>
    public FuzzShot[] Shots()
    {
        var shots = new List<FuzzShot>();

        foreach (var kept in _kept)
        {
            foreach (var (_, shot) in kept)
            {
                shots.Add(shot);
            }
        }

        return [.. shots];
    }

    /// <summary>The shots kept for <paramref name="kind"/>, nearest first.</summary>
    public IReadOnlyList<(double Nearness, FuzzShot Shot)> Nearest(FuzzViolationKind kind) => _kept[Array.IndexOf(Kinds, kind)];

    /// <summary>Keeps <paramref name="shot"/> if it came nearer <paramref name="kind"/>'s limit than a shot kept.</summary>
    public void Offer(FuzzViolationKind kind, FuzzShot shot, double nearness)
    {
        var kept = _kept[Array.IndexOf(Kinds, kind)];

        if (double.IsNaN(nearness) || (kept.Count == Capacity && nearness <= kept[^1].Nearness))
        {
            return;
        }

        // At most a few of a line: a nearer one takes the place of its line's furthest.
        var root = shot.Root;
        var sameRoot = 0;
        var furthestOfRoot = -1;

        for (var index = 0; index < kept.Count; index++)
        {
            if (kept[index].Shot.Root == root)
            {
                sameRoot++;
                furthestOfRoot = index;
            }
        }

        if (sameRoot >= PerRoot)
        {
            if (nearness <= kept[furthestOfRoot].Nearness)
            {
                return;
            }

            kept.RemoveAt(furthestOfRoot);
        }

        var at = 0;

        while (at < kept.Count && kept[at].Nearness >= nearness)
        {
            at++;
        }

        kept.Insert(at, (nearness, shot));

        if (kept.Count > Capacity)
        {
            kept.RemoveAt(kept.Count - 1);
        }
    }

    /// <summary>Offers every shot <paramref name="other"/> kept, then forgets them there.</summary>
    public void TakeFrom(NearMissPool other)
    {
        for (var kind = 0; kind < Kinds.Length; kind++)
        {
            foreach (var (nearness, shot) in other._kept[kind])
            {
                Offer(Kinds[kind], shot, nearness);
            }

            other._kept[kind].Clear();
        }
    }
}
