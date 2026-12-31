using System;
using YPool.Common.Pool.Kernel;

namespace YPool.Common.Pool;

/// <summary>A strike as the player made it, before a break is varied or its pull made longer.</summary>
/// <param name="Turn">The seat that struck.</param>
/// <param name="Index">The ball struck.</param>
/// <param name="Tip">Where the cue's tip is, from the ball's centre (16.16).</param>
/// <param name="Offset">Where on the ball it strikes, from the middle: the spin.</param>
/// <param name="Hint">The ball the shot leads to, or -1.</param>
public sealed record StrikeInfo(int Turn, int Index, Vec Tip, Vec Offset, int Hint)
{
    private const double Pixel = 65536;

    /// <summary>A ball's radius, in pixels: a cue that isn't pulled back is this far from the ball's centre.</summary>
    private const double Radius = 10;

    /// <summary>Aim direction in degrees (0 = towards +x on the table, 90 = towards +y, i.e. down the screen).</summary>
    public double AngleDegrees()
    {
        var degrees = Math.Atan2(-(double)Tip.Y, -(double)Tip.X) * 180 / Math.PI;

        return degrees < 0 ? degrees + 360 : degrees;
    }

    /// <summary>Power: how far the cue is pulled back from the ball's edge, in pixels.</summary>
    public double Power() => Math.Sqrt((double)Tip.X * Tip.X + (double)Tip.Y * Tip.Y) / Pixel - Radius;
}
