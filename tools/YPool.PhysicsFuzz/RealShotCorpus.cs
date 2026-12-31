using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using YPool.Client.Core.Room;
using YPool.Common.Pool.Kernel;
using YPool.Common.Tests.Fuzz;

namespace YPool.PhysicsFuzz;

/// <summary>
/// Makes the fuzzer's corpus of real games' shots (<see cref="ShotCorpus"/>) from shot recorder files: each shot's
/// balls as they were before the strike (the struck ball made ball 0, the cue ball), the cue tip and the spin.
/// Shots already in it (the same balls, tip and spin) are left out.
/// </summary>
internal static class RealShotCorpus
{
    public static int Make(string output, IEnumerable<string> inputs)
    {
        var lines = new List<string>
        {
            "# Shots players took in real games, for the physics fuzzer (tests/Common.Tests/Fuzz/ShotCorpus.cs).",
            "# Made by: dotnet run --project tools/YPool.PhysicsFuzz -c Release -- corpus <this file> <shot recorder files or folders>",
            "# source, cue tip, English, then each ball's centre (16.16) or - off the table; ball 0 is the cue ball.",
        };
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var files = inputs.SelectMany(input => Directory.Exists(input) ? Directory.GetFiles(input, "*.json").Order(StringComparer.Ordinal) : (IEnumerable<string>)[input]);

        foreach (var file in files)
        {
            var added = 0;
            var captures = ShotCaptureFile.Read(File.ReadAllBytes(file));

            foreach (var capture in captures)
            {
                var game = capture.RestoreBefore();
                var struck = capture.Strike.Index;
                var x = new int[FuzzShot.BallCount];
                var y = new int[FuzzShot.BallCount];
                var off = new bool[FuzzShot.BallCount];

                for (var ball = 0; ball < FuzzShot.BallCount; ball++)
                {
                    // The struck ball first: the fuzzer strikes ball 0.
                    var from = ball == 0 ? struck : ball == struck ? 0 : ball;

                    if (from >= game.Balls.Length || game.Balls[from].InSlot)
                    {
                        off[ball] = true;
                    }
                    else
                    {
                        (x[ball], y[ball]) = (game.Balls[from].X.Raw, game.Balls[from].Y.Raw);
                    }
                }

                // Left out: no cue ball, or balls already inside one another (recorded on physics that let them).
                if (off[0] || Overlapping(x, y, off))
                {
                    continue;
                }

                // The tip as it struck: a break's further back than its player pulled it.
                var (tip, spin) = (capture.Strike.Tip, capture.Strike.Offset);
                var struckFrom = game.Engine.IsBoosted(struck, capture.Strike.Hint) ? Aiming.Stretched(tip) : tip;
                var line = ShotCorpus.Format($"{Path.GetFileName(file)} #{capture.Number}", x, y, off,
                    new Vec(x[0] + struckFrom.X, y[0] + struckFrom.Y),
                    spin);

                if (seen.Add(line[(line.IndexOf('\t', StringComparison.Ordinal) + 1)..]))
                {
                    lines.Add(line);
                    added++;
                }
            }

            Console.WriteLine($"{file}: {captures.Count} shots, {added} new");
        }

        File.WriteAllLines(output, lines);
        Console.WriteLine($"{lines.Count - 3} shots in {output}");

        return 0;
    }

    /// <summary>Two balls on the table more than a tenth of a pixel inside each other.</summary>
    private static bool Overlapping(int[] x, int[] y, bool[] off)
    {
        const double closest = 19.9 * 65536;

        for (var first = 0; first < FuzzShot.BallCount; first++)
        {
            for (var second = first + 1; second < FuzzShot.BallCount; second++)
            {
                if (!off[first] && !off[second] && Math.Sqrt(Math.Pow(x[first] - (double)x[second], 2) + Math.Pow(y[first] - (double)y[second], 2)) < closest)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
