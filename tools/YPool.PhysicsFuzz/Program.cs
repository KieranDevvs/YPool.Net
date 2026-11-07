using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using YPool.Client.Core.Room;
using YPool.Common.Pool;
using YPool.Common.Tests.Fuzz;

// Fuzzes the physics: made-up shots, weighted towards the edge cases, on every core, every tick checked against the
// rules a shot must keep (no jumps, no overlaps, no balls off the table, no speeding up, always stopping, the same
// every time). Failures are shrunk to the fewest balls and saved as shot recorder files.
//   dotnet run --project tools/YPool.PhysicsFuzz -c Release -- [--shots N] [--minutes M] [--seed S] [--first F]
//       [--threads T] [--out folder]
// The same seed and shots always play the same shots; shot F of seed S is made again on its own by the same options.

var options = new FuzzOptions();
string? folder = null;

for (var i = 0; i < args.Length; i++)
{
    var value = i + 1 < args.Length ? args[i + 1] : "";

    switch (args[i])
    {
        case "--shots":
            options = options with { Shots = long.Parse(value, CultureInfo.InvariantCulture) };
            i++;
            break;
        case "--minutes":
            options = options with { Shots = long.MaxValue / 2, Duration = TimeSpan.FromMinutes(double.Parse(value, CultureInfo.InvariantCulture)) };
            i++;
            break;
        case "--seed":
            options = options with { Seed = long.Parse(value, CultureInfo.InvariantCulture) };
            i++;
            break;
        case "--first":
            options = options with { First = long.Parse(value, CultureInfo.InvariantCulture) };
            i++;
            break;
        case "--threads":
            options = options with { Threads = int.Parse(value, CultureInfo.InvariantCulture) };
            i++;
            break;
        case "--out":
            folder = value;
            i++;
            break;
        default:
            Console.Error.WriteLine($"unknown option {args[i]}");
            return 2;
    }
}

options = options with
{
    Hung = shot =>
    {
        // The engine is looping for ever: say which shot, and stop (its thread can't be).
        Console.WriteLine($"HUNG: {shot} has been playing for {options.HangAfter.TotalSeconds:F0} s; replay it with --seed {shot.Seed} --first {shot.Number} --shots 1");
        Environment.Exit(3);
    },
};

Console.WriteLine(FormattableString.Invariant($"seed {options.Seed}, shots from {options.First}, {options.Threads} threads"));
var allocated = GC.GetTotalAllocatedBytes(precise: true);
var watch = Stopwatch.StartNew();
var lastReport = 0L;
var findings = PhysicsFuzzer.Run(options, played =>
{
    var now = watch.ElapsedMilliseconds;

    if (now - lastReport >= 2000)
    {
        lastReport = now;
        Console.WriteLine(FormattableString.Invariant($"  {played:N0} shots, {played / watch.Elapsed.TotalSeconds:N0} a second"));
    }
});
watch.Stop();

Console.WriteLine(FormattableString.Invariant(
    $"{findings.Shots:N0} shots, {findings.Ticks:N0} ticks in {watch.Elapsed.TotalSeconds:F1} s: {findings.Shots / watch.Elapsed.TotalSeconds:N0} shots, {findings.Ticks / watch.Elapsed.TotalSeconds:N0} ticks a second"));
allocated = GC.GetTotalAllocatedBytes(precise: true) - allocated;
var spent = (double)(findings.GenerateTime + findings.PlayTime + findings.CheckTime);
Console.WriteLine(FormattableString.Invariant($"allocated {allocated / (double)findings.Shots / 1024:F1} KB a shot; {GC.CollectionCount(0)} collections"));
Console.WriteLine(FormattableString.Invariant(
    $"time: making up shots {findings.GenerateTime / spent:P0}, playing them {findings.PlayTime / spent:P0}, checking them {findings.CheckTime / spent:P0}; per shot {findings.PlayTime * 1e6 / Stopwatch.Frequency / findings.Shots:F1} us playing, {findings.CheckTime * 1e6 / Stopwatch.Frequency / findings.Shots:F1} us checking"));
Console.WriteLine(FormattableString.Invariant(
    $"closest two balls came: {findings.Closest:F3} px; most moved beyond speed in a tick: {findings.FurthestBeyondSpeed:F3} px; fastest after the strike: {findings.FastestAfterStrike:F3} times the strike"));

foreach (var (what, count) in findings.FixUps.OrderByDescending(pair => pair.Value))
{
    Console.WriteLine(FormattableString.Invariant($"engine '{what}': {count * (double)findings.Shots / Math.Max(1, findings.Diagnosed):N0} ({count * 1_000_000.0 / Math.Max(1, findings.Diagnosed):N0} per million shots; counted in 1 shot in {options.DiagnoseEvery})"));
}

if (findings.Total == 0)
{
    Console.WriteLine("no rule broken");

    return 0;
}

foreach (var (kind, count) in findings.Counts.OrderBy(pair => pair.Key))
{
    Console.WriteLine(FormattableString.Invariant($"{kind}: {count:N0} ({count * 1_000_000.0 / findings.Shots:F1} per million shots)"));
}

foreach (var group in findings.Violations.GroupBy(violation => violation.Kind))
{
    Console.WriteLine($"{group.Key}, the first few:");

    foreach (var violation in group.Take(5))
    {
        Console.WriteLine($"  {violation}");
    }

    // The first of each kind, with as few balls as still break the rule, saved to replay.
    var first = group.First();
    var shrunk = PhysicsFuzzer.Shrink(first, options.Limits);
    Console.WriteLine($"  smallest: {shrunk}");

    if (folder is not null)
    {
        Directory.CreateDirectory(folder);
        var table = shrunk.NewTable();
        var strike = new StrikeInfo(0, 0, shrunk.CueTip.NewCopy(), shrunk.English.NewCopy(), new YIPoint(), -1);
        var capture = ShotCapture.Made(shrunk.Number, FuzzShot.Properties, 1, table, strike);
        var path = Path.Combine(folder, $"fuzz-{group.Key}-seed{shrunk.Seed}-shot{shrunk.Number}.json".ToLowerInvariant());
        File.WriteAllBytes(path, ShotCaptureFile.Write(new List<ShotCapture> { capture }, includeFrames: true, DateTime.UtcNow));
        Console.WriteLine($"  saved: {path}");
    }
}

return 1;
