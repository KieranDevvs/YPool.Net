using System;
using System.Collections.Generic;
using YPool.Common.Pool;

namespace YPool.Common.Tests.Fuzz;

/// <summary>
/// Makes up shots, each from its seed and number alone (so any shot of a run can be made again on its own), weighted
/// towards where the physics has its edge cases: balls against the cushions, balls touching, the pockets' mouths, the
/// corners, shots that only just catch a ball, and very hard and very soft shots.
/// </summary>
public static class ShotGenerator
{
    /// <summary>A ball's width: centres closer than this overlap.</summary>
    private const double Width = 20;

    private static readonly TableGeometry Geometry = new PoolContext(() => 0.0).Geometry;

    // Where ball centres may be (the play area for balls), in pixels.
    internal static readonly double Left = Geometry.PlayAreaBalls.Left.ToDouble();
    internal static readonly double Top = Geometry.PlayAreaBalls.Top.ToDouble();
    internal static readonly double Right = Left + Geometry.PlayAreaBalls.Width.ToDouble() - 1.0 / 65536;
    internal static readonly double Bottom = Top + Geometry.PlayAreaBalls.Height.ToDouble() - 1.0 / 65536;

    /// <summary>How often each kind of table comes up (out of the total; real games' shots only when there are some).</summary>
    private static readonly (FuzzScenario Scenario, int Weight)[] Weights =
    [
        (FuzzScenario.Open, 20), (FuzzScenario.Cushions, 25), (FuzzScenario.Cluster, 20),
        (FuzzScenario.Pockets, 15), (FuzzScenario.Graze, 12), (FuzzScenario.Rack, 8),
        (FuzzScenario.Real, ShotCorpus.Real.Count > 0 ? 20 : 0),
    ];

    /// <summary>Shot <paramref name="number"/> of the run seeded <paramref name="seed"/>.</summary>
    public static FuzzShot Generate(long seed, long number)
    {
        var random = new Random(Mix(seed, number));
        var scenario = Pick(random);

        if (scenario == FuzzScenario.Real)
        {
            // A real game's shot: one in five as it was, the rest varied by up to a quarter of a ball's width.
            var real = ShotCorpus.Real[random.Next(ShotCorpus.Real.Count)];

            return random.Next(5) == 0
                ? ShotVariation.Vary(real, random, 0, seed, number, real.From!)
                : ShotVariation.Vary(real, random, 5, seed, number, real.From!);
        }

        var placed = new List<(double X, double Y)>();

        switch (scenario)
        {
            case FuzzScenario.Cushions:
                AgainstCushions(random, placed, random.Next(1, 7));
                break;
            case FuzzScenario.Cluster:
                Cluster(random, placed, random.Next(2, 9));
                break;
            case FuzzScenario.Pockets:
                ByPockets(random, placed, random.Next(1, 5));
                break;
            case FuzzScenario.Rack:
                Rack(random, placed);
                break;
        }

        // The rest anywhere (fewer for the busy tables), the cue ball first among them when none is placed yet.
        var more = scenario is FuzzScenario.Rack or FuzzScenario.Cluster ? random.Next(0, 4) : random.Next(1, 9);

        for (var i = 0; i < more || placed.Count < 2; i++)
        {
            TryPlace(placed, Left + random.NextDouble() * (Right - Left), Top + random.NextDouble() * (Bottom - Top));
        }

        // The cue ball is one of them (the last placed: the open table's), the others are object balls.
        var cue = placed[^1];
        placed.RemoveAt(placed.Count - 1);
        placed.Insert(0, cue);

        var shot = Layout(placed);
        var (tip, english) = Aim(random, scenario, placed);

        return new FuzzShot
        {
            Seed = seed,
            Number = number,
            Scenario = scenario,
            X = shot.X,
            Y = shot.Y,
            Off = shot.Off,
            CueTip = tip,
            English = english,
        };
    }

    /// <summary>A seed of its own for each shot (SplitMix64 of the run's seed and the shot's number).</summary>
    internal static int Mix(long seed, long number)
    {
        var value = unchecked((ulong)seed * 0x9E3779B97F4A7C15UL + (ulong)number);
        value = unchecked((value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL);
        value = unchecked((value ^ (value >> 27)) * 0x94D049BB133111EBUL);

        return unchecked((int)(value ^ (value >> 31)));
    }

    private static FuzzScenario Pick(Random random)
    {
        var total = 0;

        foreach (var (_, weight) in Weights)
        {
            total += weight;
        }

        var pick = random.Next(total);

        foreach (var (scenario, weight) in Weights)
        {
            if (pick < weight)
            {
                return scenario;
            }

            pick -= weight;
        }

        return FuzzScenario.Open;
    }

    /// <summary>Places a ball at (x, y) if it's on the table and clear of the others (touching is clear).</summary>
    private static bool TryPlace(List<(double X, double Y)> placed, double x, double y)
    {
        if (placed.Count >= FuzzShot.BallCount || x < Left || x > Right || y < Top || y > Bottom)
        {
            return false;
        }

        foreach (var (otherX, otherY) in placed)
        {
            if ((x - otherX) * (x - otherX) + (y - otherY) * (y - otherY) < Width * Width)
            {
                return false;
            }
        }

        placed.Add((x, y));

        return true;
    }

    /// <summary>Balls lying on the cushions: their centres on the line a ball's centre can't cross, or a hair inside it.</summary>
    private static void AgainstCushions(Random random, List<(double X, double Y)> placed, int count)
    {
        for (var attempt = 0; attempt < count * 10 && count > 0; attempt++)
        {
            var inset = random.Next(3) == 0 ? 0 : random.NextDouble() * 1.5;
            var along = random.NextDouble();
            var (x, y) = random.Next(4) switch
            {
                0 => (Left + along * (Right - Left), Top + inset),
                1 => (Left + along * (Right - Left), Bottom - inset),
                2 => (Left + inset, Top + along * (Bottom - Top)),
                _ => (Right - inset, Top + along * (Bottom - Top)),
            };

            // Sometimes a second ball touching the first, along the cushion or off it.
            if (TryPlace(placed, x, y))
            {
                count--;

                if (random.Next(3) == 0)
                {
                    Touching(random, placed, x, y);
                }
            }
        }
    }

    /// <summary>Balls touching one another, grown from one anywhere.</summary>
    private static void Cluster(Random random, List<(double X, double Y)> placed, int count)
    {
        var start = placed.Count;

        if (!TryPlace(placed, Left + Width + random.NextDouble() * (Right - Left - 2 * Width), Top + Width + random.NextDouble() * (Bottom - Top - 2 * Width)))
        {
            return;
        }

        for (var attempt = 0; attempt < count * 10 && placed.Count - start < count; attempt++)
        {
            var (x, y) = placed[start + random.Next(placed.Count - start)];
            Touching(random, placed, x, y);
        }
    }

    /// <summary>A ball just touching the one at (x, y) (centres 20 to 20.3 pixels apart), in any direction.</summary>
    private static void Touching(Random random, List<(double X, double Y)> placed, double x, double y)
    {
        var angle = random.NextDouble() * Math.PI * 2;
        var distance = Width + random.NextDouble() * 0.3;
        TryPlace(placed, x + Math.Cos(angle) * distance, y + Math.Sin(angle) * distance);
    }

    /// <summary>Balls by a pocket's mouth: within a few ball widths of it, on the table.</summary>
    private static void ByPockets(Random random, List<(double X, double Y)> placed, int count)
    {
        for (var attempt = 0; attempt < count * 10 && count > 0; attempt++)
        {
            var pocket = Geometry.Pockets[random.Next(Geometry.Pockets.Length)];
            var angle = random.NextDouble() * Math.PI * 2;
            var distance = 10 + random.NextDouble() * 40;

            if (TryPlace(placed, pocket.X.ToDouble() + Math.Cos(angle) * distance, pocket.Y.ToDouble() + Math.Sin(angle) * distance))
            {
                count--;
            }
        }
    }

    /// <summary>A triangle of balls just touching, turned any way, anywhere it fits.</summary>
    private static void Rack(Random random, List<(double X, double Y)> placed)
    {
        var angle = random.NextDouble() * Math.PI * 2;
        var x = Left + 60 + random.NextDouble() * (Right - Left - 120);
        var y = Top + 50 + random.NextDouble() * (Bottom - Top - 100);
        var spacing = Width + random.NextDouble() * 0.2;
        var (alongX, alongY) = (Math.Cos(angle), Math.Sin(angle));
        var (acrossX, acrossY) = (-alongY, alongX);

        for (var row = 0; row < 5; row++)
        {
            for (var place = 0; place <= row; place++)
            {
                var along = row * spacing * Math.Sqrt(3) / 2;
                var across = (place - row / 2.0) * spacing;
                TryPlace(placed, x + alongX * along + acrossX * across, y + alongY * along + acrossY * across);
            }
        }
    }

    /// <summary>The balls as the shot holds them: the first placed is the cue ball, the rest object balls, and the balls not placed off the table.</summary>
    private static (int[] X, int[] Y, bool[] Off) Layout(List<(double X, double Y)> placed)
    {
        var x = new int[FuzzShot.BallCount];
        var y = new int[FuzzShot.BallCount];
        var off = new bool[FuzzShot.BallCount];

        for (var ball = 0; ball < FuzzShot.BallCount; ball++)
        {
            if (ball < placed.Count)
            {
                x[ball] = (int)Math.Round(placed[ball].X * 65536);
                y[ball] = (int)Math.Round(placed[ball].Y * 65536);
            }
            else
            {
                off[ball] = true;
            }
        }

        return (x, y, off);
    }

    /// <summary>
    /// The cue tip and spin: at an object ball (straight, cut, or only just catching it), at a pocket, along a
    /// cushion, or anywhere; soft, medium or as hard as a break.
    /// </summary>
    private static (YIPoint Tip, YIPoint English) Aim(Random random, FuzzScenario scenario, List<(double X, double Y)> placed)
    {
        var (cueX, cueY) = placed[0];
        double angle;

        if (scenario == FuzzScenario.Pockets && random.Next(2) == 0)
        {
            var pocket = Geometry.Pockets[random.Next(Geometry.Pockets.Length)];
            angle = Math.Atan2(pocket.Y.ToDouble() - cueY, pocket.X.ToDouble() - cueX) + (random.NextDouble() - 0.5) * 0.1;
        }
        else if (scenario == FuzzScenario.Cushions && random.Next(3) == 0)
        {
            // Along a cushion: nearly flat to it.
            angle = random.Next(4) * Math.PI / 2 + (random.NextDouble() - 0.5) * 0.2;
        }
        else if (placed.Count > 1 && random.Next(10) < 8)
        {
            var (targetX, targetY) = placed[1 + random.Next(placed.Count - 1)];
            var distance = Math.Sqrt((targetX - cueX) * (targetX - cueX) + (targetY - cueY) * (targetY - cueY));
            angle = Math.Atan2(targetY - cueY, targetX - cueX);

            // Only just catching it: the cue ball's path passes a hair inside a ball's width from the target's centre.
            var cut = scenario == FuzzScenario.Graze ? Width - random.NextDouble() * 0.5 : random.NextDouble() * Width;

            if (distance > Width)
            {
                angle += (random.Next(2) == 0 ? 1 : -1) * Math.Asin(Math.Min(1, cut / distance)) * (scenario == FuzzScenario.Graze ? 1 : random.NextDouble());
            }
        }
        else
        {
            angle = random.NextDouble() * Math.PI * 2;
        }

        // How far the cue tip is pulled back past the ball: the shot's power. A player's cue pulls back 120 at most,
        // but the recorded games' breaks went to 172 (baselines/fuzz/real-shots.txt), and the opening break's boost
        // sends the rack's balls off up to a quarter faster again: so one hard shot in four goes up to 215 (41
        // pixels a tick, about what a boosted break makes).
        var power = random.Next(10) switch
        {
            < 2 => 1 + random.NextDouble() * 10,
            < 7 => 10 + random.NextDouble() * 70,
            _ => random.Next(4) == 0 ? 120 + random.NextDouble() * 95 : 80 + random.NextDouble() * 40,
        };

        if (scenario == FuzzScenario.Rack || scenario == FuzzScenario.Pockets)
        {
            power = Math.Max(power, 60 + random.NextDouble() * 112);
        }

        var reach = 10 + power;
        var tip = YIPoint.FromFloats((float)(cueX - Math.Cos(angle) * reach), (float)(cueY - Math.Sin(angle) * reach));
        var english = new YIPoint();

        if (random.Next(2) == 0)
        {
            var spinAngle = random.NextDouble() * Math.PI * 2;
            // As far off centre as the English control lets a player put the tip (13 of its 23 pixels, halved).
            var spinReach = random.NextDouble() * 6.5;
            english = YIPoint.FromFloats((float)(Math.Cos(spinAngle) * spinReach), (float)(Math.Sin(spinAngle) * spinReach));
        }

        return (tip, english);
    }
}
