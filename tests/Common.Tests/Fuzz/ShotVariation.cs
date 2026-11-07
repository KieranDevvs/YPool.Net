using System;
using YPool.Common.Pool;

namespace YPool.Common.Tests.Fuzz;

/// <summary>
/// A shot changed a little: one to three of its aim, power, spin and a ball's place, each by an amount drawn evenly
/// across four orders of magnitude up to a largest (so a hair as often as a ball's width). Bugs sit at edges: a
/// shot that came near a limit (<see cref="NearMissPool"/>), changed by a hair, may cross it.
/// </summary>
public static class ShotVariation
{
    /// <summary>A ball's width: centres closer than this overlap.</summary>
    private const double Width = 20;

    /// <summary>As far off centre as the English control lets a player put the tip (see <see cref="ShotGenerator"/>).</summary>
    private const double SpinReach = 6.5;

    /// <summary>
    /// <paramref name="shot"/> varied by up to <paramref name="largest"/> pixels (a ball's move; the aim turns the
    /// cue tip by up to that much at 50 pixels, the pull changes by four times it, the spin by 0.4 times it), as shot
    /// <paramref name="number"/> of the run seeded <paramref name="seed"/>.
    /// </summary>
    public static FuzzShot Vary(FuzzShot shot, Random random, double largest, long seed, long number, string from)
    {
        if (largest <= 0)
        {
            // As it was.
            return new FuzzShot
            {
                Seed = seed,
                Number = number,
                Scenario = shot.Scenario,
                X = shot.X,
                Y = shot.Y,
                Off = shot.Off,
                CueTip = shot.CueTip.NewCopy(),
                English = shot.English.NewCopy(),
                From = from,
            };
        }

        var x = (int[])shot.X.Clone();
        var y = (int[])shot.Y.Clone();
        var off = shot.Off;
        var cueX = x[0] / 65536.0;
        var cueY = y[0] / 65536.0;
        var tipX = shot.CueTip.X.ToDouble();
        var tipY = shot.CueTip.Y.ToDouble();
        var englishX = shot.English.X.ToDouble();
        var englishY = shot.English.Y.ToDouble();
        var changes = 1 + random.Next(3);

        for (var change = 0; change < changes; change++)
        {
            var size = largest * Math.Pow(10, -4 * random.NextDouble());
            var sign = random.Next(2) == 0 ? -1 : 1;

            switch (random.Next(4))
            {
                case 0:
                {
                    // The aim: the cue tip turned round the cue ball.
                    var angle = sign * size / 50;
                    var (fromX, fromY) = (tipX - cueX, tipY - cueY);
                    tipX = cueX + fromX * Math.Cos(angle) - fromY * Math.Sin(angle);
                    tipY = cueY + fromX * Math.Sin(angle) + fromY * Math.Cos(angle);

                    break;
                }
                case 1:
                {
                    // The power: the cue tip pulled back further or less.
                    var (fromX, fromY) = (tipX - cueX, tipY - cueY);
                    var pull = Math.Sqrt(fromX * fromX + fromY * fromY);
                    var pulled = Math.Clamp(pull + sign * size * 4, Math.Min(pull, 10.5), Math.Max(pull, 140));
                    tipX = cueX + fromX / pull * pulled;
                    tipY = cueY + fromY / pull * pulled;

                    break;
                }
                case 2:
                {
                    // The spin, kept within the English control's reach.
                    var angle = random.NextDouble() * Math.PI * 2;
                    englishX += Math.Cos(angle) * size * 0.4;
                    englishY += Math.Sin(angle) * size * 0.4;
                    var reach = Math.Sqrt(englishX * englishX + englishY * englishY);

                    if (reach > SpinReach)
                    {
                        (englishX, englishY) = (englishX / reach * SpinReach, englishY / reach * SpinReach);
                    }

                    break;
                }
                default:
                {
                    // A ball moved (the cue ball with the cue, so the aim stays), if it stays on the table and no
                    // nearer any other ball than it was.
                    var ball = random.Next(FuzzShot.BallCount);

                    if (off[ball])
                    {
                        break;
                    }

                    var angle = random.NextDouble() * Math.PI * 2;
                    var moveX = (int)Math.Round(Math.Cos(angle) * size * 65536);
                    var moveY = (int)Math.Round(Math.Sin(angle) * size * 65536);

                    if (Fits(x, y, off, ball, x[ball] + moveX, y[ball] + moveY))
                    {
                        x[ball] += moveX;
                        y[ball] += moveY;

                        if (ball == 0)
                        {
                            (cueX, cueY) = (x[0] / 65536.0, y[0] / 65536.0);
                            tipX += moveX / 65536.0;
                            tipY += moveY / 65536.0;
                        }
                    }

                    break;
                }
            }
        }

        return new FuzzShot
        {
            Seed = seed,
            Number = number,
            Scenario = shot.Scenario,
            X = x,
            Y = y,
            Off = off,
            CueTip = YIPoint.FromFloats((float)tipX, (float)tipY),
            English = YIPoint.FromFloats((float)englishX, (float)englishY),
            From = from,
        };
    }

    /// <summary>Whether <paramref name="ball"/> may go to (newX, newY): in the play area, and no nearer another ball than it was, unless clear of it.</summary>
    private static bool Fits(int[] x, int[] y, bool[] off, int ball, int newX, int newY)
    {
        if (newX < ShotGenerator.Left * 65536 || newX > ShotGenerator.Right * 65536 || newY < ShotGenerator.Top * 65536 || newY > ShotGenerator.Bottom * 65536)
        {
            return false;
        }

        const long touching = (long)(Width * 65536) * (long)(Width * 65536);

        for (var other = 0; other < FuzzShot.BallCount; other++)
        {
            if (other == ball || off[other])
            {
                continue;
            }

            var after = Squared(newX - (long)x[other], newY - (long)y[other]);

            if (after < touching && after < Squared(x[ball] - (long)x[other], y[ball] - (long)y[other]))
            {
                return false;
            }
        }

        return true;
    }

    private static long Squared(long apartX, long apartY) => apartX * apartX + apartY * apartY;
}
