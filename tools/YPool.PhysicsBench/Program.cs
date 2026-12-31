using System;
using System.Diagnostics;
using System.Globalization;
using YPool.Common.Pool.Kernel;
using YPool.Common.Tests;

// Times the server's shot simulation: the physics tests' workload (ServerShotWorkload), without the digest.
//   dotnet run --project tools/YPool.PhysicsBench -c Release [-- rounds]
// Prints the time per tick (one 15 ms step of one table) and per shot, best of the rounds, and the digests of one
// run with them (which must match baselines/physics/server-physics.txt).

var rounds = args.Length > 0 ? int.Parse(args[0], CultureInfo.InvariantCulture) : 7;
(string Game, int Seed)[] runs = [("8ball", 1), ("8ball", 2), ("8ball", 3), ("9ball", 4), ("9ball", 5), ("training", 6), ("9training", 7)];
const int shots = 400;

foreach (var (game, seed) in runs)
{
    var check = new ServerShotWorkload(game, seed, digest: true);
    check.Play(shots);
    Console.WriteLine($"{game} {seed} {check.Shots} {check.Ticks} {check.IdleTicks} {check.Racks} {check.Digest}");
}

var best = double.MaxValue;
var bestTicking = double.MaxValue;
var shotTicks = 0;
var ticks = 0;
var played = 0;

for (var round = 0; round < rounds; round++)
{
    ticks = 0;
    played = 0;
    shotTicks = 0;
    long ticking = 0;
    var allocated = GC.GetAllocatedBytesForCurrentThread();
    var watch = Stopwatch.StartNew();

    foreach (var (game, seed) in runs)
    {
        var workload = new ServerShotWorkload(game, seed, digest: false);
        workload.Play(shots);
        ticks += workload.Ticks + workload.IdleTicks;
        shotTicks += workload.Ticks;
        ticking += workload.ShotTickTime;
        played += workload.Shots;
    }

    watch.Stop();
    best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
    bestTicking = Math.Min(bestTicking, ticking * 1000.0 / Stopwatch.Frequency);
    allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
    Console.WriteLine(FormattableString.Invariant($"round {round + 1}: {watch.Elapsed.TotalMilliseconds:F0} ms, {allocated / 1024} KB allocated"));
}

Console.WriteLine(FormattableString.Invariant(
    $"{played} shots, {ticks} ticks: best {best:F0} ms, {best * 1e6 / ticks:F0} ns per tick, {best * 1e3 / played:F1} us per shot; the shots' {shotTicks} ticks alone {bestTicking:F0} ms, {bestTicking * 1e6 / shotTicks:F0} ns per tick"));

// A table at rest, ticking while the players aim (the server ticks a table from the start of a game to its end).
var idle = new ServerShotWorkload("8ball", 1, digest: false);
idle.Play(1);
const int idleTicks = 2_000_000;
var bestIdle = double.MaxValue;

for (var round = 0; round < 3; round++)
{
    var watch = Stopwatch.StartNew();

    for (var i = 0; i < idleTicks; i++)
    {
        idle.Game.Tick();
    }

    bestIdle = Math.Min(bestIdle, watch.Elapsed.TotalMilliseconds);
}

var onTable = 0;

for (var ball = 0; ball < Table.Count; ball++)
{
    onTable += Table.IsInPlay(idle.Game.Balls.Balls[ball]) ? 1 : 0;
}

Console.WriteLine(FormattableString.Invariant($"idle table ({onTable} balls on it): {bestIdle * 1e6 / idleTicks:F0} ns per tick"));
