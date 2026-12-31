using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using YPool.Client.Core.Room;
using YPool.Common.Numerics;
using YPool.Common.Pool;

// Reads a shot recorder export (the table window's Options > Export) and replays its shots from their saved state.
//
//   YPool.ShotTool <file.json>                    every shot: summary, replay check, suspicious moves
//   YPool.ShotTool <file.json> --shot <number>    one shot in detail: every engine event
//   YPool.ShotTool <file.json> --shot <number> --csv <out.csv>
//                                                 ...and every ball's position on every engine step, as CSV
//
// Exit code: 0 = nothing suspicious, 1 = something to look at (a teleport, or a replay or server disagreement),
// 2 = the file couldn't be read.
if (args.Length == 0 || args[0] is "-h" or "--help")
{
    Console.WriteLine("usage: YPool.ShotTool <file.json> [--shot <number>] [--csv <out.csv>]");
    return 2;
}
long? only = null;
string? csv = null;
for (var i = 1; i + 1 < args.Length; i++)
{
    if (args[i] == "--shot")
    {
        only = long.Parse(args[++i], CultureInfo.InvariantCulture);
    }
    else if (args[i] == "--csv")
    {
        csv = args[++i];
    }
}

List<ShotCapture> shots;
try
{
    shots = ShotCaptureFile.Read(File.ReadAllBytes(args[0]));
}
catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
{
    Console.Error.WriteLine($"cannot read {args[0]}: {exception.Message}");
    return 2;
}

var anything = false;
foreach (var shot in shots.Where(capture => only is null || capture.Number == only))
{
    var replay = shot.Replay(recordFrames: csv is not null);
    Console.WriteLine(ShotCaptureFile.Describe(shot, replay));
    var problems = new List<string>();

    if (!replay.Accepted)
    {
        problems.Add("the replay's game refused the strike");
    }
    else if (!replay.Stopped)
    {
        problems.Add($"the replay hadn't stopped after {ShotReplay.MaxTicks} steps");
    }

    if (replay.Outcome is not null && shot.Local is not null)
    {
        problems.AddRange(replay.Outcome.Differences(shot.Local).Select(difference => $"replay vs this client: {difference}"));
    }

    if (replay.Outcome is not null && shot.Server is not null)
    {
        problems.AddRange(shot.DifferencesFromServer(replay.Outcome, replay.PutBack).Select(difference => $"replay vs server: {difference}"));
    }

    problems.AddRange(replay.Suspicious.Select(replayEvent => $"suspicious: {replayEvent}"));
    problems.AddRange(shot.MovedSinceLastResult.Select(movement => $"moved after the server's last result (tables and server no longer agree): {movement}"));

    foreach (var problem in problems)
    {
        Console.WriteLine($"  ! {problem}");
    }

    anything |= problems.Count > 0;

    if (only is not null)
    {
        Console.WriteLine($"  replay: {replay.Ticks} steps; rules after: {(replay.RulesAfter is { } rules ? ShotReplay.Describe(rules) : "not judged")}");

        foreach (var replayEvent in replay.Events)
        {
            Console.WriteLine($"  {replayEvent}");
        }
    }

    if (csv is not null && only is not null)
    {
        var builder = new StringBuilder("step");
        var balls = replay.Frames.Count > 0 ? replay.Frames[0].Length / 3 : 0;

        for (var ballIndex = 0; ballIndex < balls; ballIndex++)
        {
            builder.Append(CultureInfo.InvariantCulture, $",ball{ballIndex}_x,ball{ballIndex}_y,ball{ballIndex}_pocket");
        }

        builder.AppendLine();

        for (var frameIndex = 0; frameIndex < replay.Frames.Count; frameIndex++)
        {
            builder.Append(frameIndex.ToString(CultureInfo.InvariantCulture));
            var frame = replay.Frames[frameIndex];

            for (var i = 0; i < frame.Length; i += 3)
            {
                builder.Append(CultureInfo.InvariantCulture, $",{Fixed.FromRaw(frame[i]).ToDouble():0.####},{Fixed.FromRaw(frame[i + 1]).ToDouble():0.####},{frame[i + 2]}");
            }

            builder.AppendLine();
        }

        File.WriteAllText(csv, builder.ToString());
        Console.WriteLine($"  positions written to {csv}");
    }

    Console.WriteLine();
}
if (only is not null && !shots.Any(capture => capture.Number == only))
{
    Console.Error.WriteLine($"no shot {only} in the file (it has {string.Join(", ", shots.Select(capture => capture.Number))})");
    return 2;
}
return anything ? 1 : 0;
