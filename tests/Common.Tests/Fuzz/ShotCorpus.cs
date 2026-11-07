using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using YPool.Common.Numerics;
using YPool.Common.Pool;

namespace YPool.Common.Tests.Fuzz;

/// <summary>
/// Shots players took in real games (baselines/fuzz/real-shots.txt): where the balls were, the cue tip and the
/// spin, the cue ball first. The fuzzer plays them as they were and varied a little (<see cref="FuzzScenario.Real"/>),
/// so what it tries looks like what players do, not only what it makes up. Made from shot recorder files and the
/// recorded sessions by <c>RealShotCorpusExport</c> (tests/Client.Core.Tests).
/// </summary>
public static class ShotCorpus
{
    /// <summary>The corpus's file, under the baselines folder.</summary>
    public static readonly string[] FilePath = ["fuzz", "real-shots.txt"];

    private static readonly Lazy<IReadOnlyList<FuzzShot>> Loaded = new(Load);

    /// <summary>The real shots (none when the file isn't found: the fuzzer then only makes shots up).</summary>
    public static IReadOnlyList<FuzzShot> Real => Loaded.Value;

    /// <summary>One shot as a line of the file: its source, the cue tip, the spin, and each ball's centre or "-" (16.16).</summary>
    public static string Format(string source, int[] x, int[] y, bool[] off, YIPoint cueTip, YIPoint english)
    {
        var line = new StringBuilder();
        line.Append(source.Replace('\t', ' ')).Append('\t');
        line.Append(CultureInfo.InvariantCulture, $"{cueTip.X.Raw},{cueTip.Y.Raw}\t{english.X.Raw},{english.Y.Raw}");

        for (var ball = 0; ball < FuzzShot.BallCount; ball++)
        {
            line.Append(ball == 0 ? '\t' : ' ');
            line.Append(off[ball] ? "-" : string.Create(CultureInfo.InvariantCulture, $"{x[ball]},{y[ball]}"));
        }

        return line.ToString();
    }

    /// <summary>The shots in <paramref name="lines"/> (lines starting '#' are comments).</summary>
    public static List<FuzzShot> Parse(IEnumerable<string> lines)
    {
        var shots = new List<FuzzShot>();

        foreach (var line in lines)
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            var fields = line.Split('\t');
            var balls = fields[3].Split(' ');
            var x = new int[FuzzShot.BallCount];
            var y = new int[FuzzShot.BallCount];
            var off = new bool[FuzzShot.BallCount];

            for (var ball = 0; ball < FuzzShot.BallCount; ball++)
            {
                if (balls[ball] == "-")
                {
                    off[ball] = true;
                }
                else
                {
                    (x[ball], y[ball]) = Pair(balls[ball]);
                }
            }

            var (tipX, tipY) = Pair(fields[1]);
            var (englishX, englishY) = Pair(fields[2]);
            shots.Add(new FuzzShot
            {
                Seed = 0,
                Number = shots.Count,
                Scenario = FuzzScenario.Real,
                X = x,
                Y = y,
                Off = off,
                CueTip = new YIPoint(Fixed.FromRaw(tipX), Fixed.FromRaw(tipY)),
                English = new YIPoint(Fixed.FromRaw(englishX), Fixed.FromRaw(englishY)),
                From = $"real shot {shots.Count} ({fields[0]})",
            });
        }

        return shots;
    }

    /// <summary>The baselines folder, looked for above the program's own folder (null: not found).</summary>
    public static string? BaselinesDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "baselines");

            if (File.Exists(Path.Combine(candidate, "README.md")))
            {
                return candidate;
            }
        }

        return null;
    }

    private static List<FuzzShot> Load()
    {
        var baselines = BaselinesDirectory();
        var path = baselines is null ? null : Path.Combine([baselines, .. FilePath]);

        return path is not null && File.Exists(path) ? Parse(File.ReadLines(path)) : [];
    }

    private static (int First, int Second) Pair(string text)
    {
        var comma = text.IndexOf(',', StringComparison.Ordinal);

        return (int.Parse(text.AsSpan(0, comma), CultureInfo.InvariantCulture), int.Parse(text.AsSpan(comma + 1), CultureInfo.InvariantCulture));
    }
}
