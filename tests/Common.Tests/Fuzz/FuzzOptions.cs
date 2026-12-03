using System;

namespace YPool.Common.Tests.Fuzz;

/// <summary>How a fuzzing run goes: which shots (a seed, from shot <see cref="First"/>), how many, on how many threads.</summary>
public sealed record FuzzOptions
{
    public long Seed { get; init; } = 1;

    /// <summary>The first shot's number (a run can carry on from where another stopped).</summary>
    public long First { get; init; }

    /// <summary>How many shots, at most.</summary>
    public long Shots { get; init; } = 10_000;

    /// <summary>Stop after this long, whatever the shots (null: when the shots are done).</summary>
    public TimeSpan? Duration { get; init; }

    public int Threads { get; init; } = Environment.ProcessorCount;

    /// <summary>The rows (ticks) each thread's batch is checked at: 1 024 is about 320 KB, in a core's own cache.</summary>
    public int BatchRows { get; init; } = 1_024;

    /// <summary>Every this many shots, one is played twice and the two compared (0: none).</summary>
    public int DeterminismEvery { get; init; } = 64;

    /// <summary>Every this many shots, one counts what the engine reports (each report costs it a string; 0: none).</summary>
    public int DiagnoseEvery { get; init; } = 16;

    /// <summary>
    /// One shot in this many is a shot that came near a limit (<see cref="NearMissPool"/>) varied by a hair, not one
    /// made up afresh (0: none). Those depend on what came before them, so they're saved whole when they fail.
    /// </summary>
    public int SteerEvery { get; init; } = 4;

    public FuzzLimits Limits { get; init; } = new();

    /// <summary>A shot still being played after this long is hung (the engine looping for ever).</summary>
    public TimeSpan HangAfter { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Called (on a timer thread) with a shot that hung: its thread can't be stopped, so the run doesn't finish
    /// (null: nothing is said).
    /// </summary>
    public Action<FuzzShot>? Hung { get; init; }
}
