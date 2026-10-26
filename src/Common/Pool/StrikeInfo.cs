using System;

namespace YPool.Common.Pool;

/// <summary>
/// A strike as <see cref="PoolGame.DoStrike"/> received it. <see cref="CueTip"/> is the cue tip's position on the
/// table (16.16); the distance from it to the ball's centre beyond the ball's radius is the power, and the
/// direction from the tip through the centre is the aim. <see cref="EnglishOffset"/> is where the cue meets the ball
/// (spin). <see cref="FirstContact"/>/<see cref="HintBall"/> are the aimer's first-contact hint (X == 0: none).
/// </summary>
public sealed record StrikeInfo(int Turn, int Index, YIPoint CueTip, YIPoint EnglishOffset, YIPoint FirstContact, int HintBall)
{
    /// <summary>Aim direction in degrees (0 = towards +x on the table, 90 = towards +y, i.e. down the screen).</summary>
    public double AngleDegrees(PoolBall ball)
    {
        var deltaX = ball.X - (double)CueTip.X;
        var deltaY = ball.Y - (double)CueTip.Y;
        var degrees = Math.Atan2(deltaY, deltaX) * 180 / Math.PI;

        return degrees < 0 ? degrees + 360 : degrees;
    }

    /// <summary>Power: the tip's distance from the ball's centre beyond the ball's radius, in pixels.</summary>
    public double Power(PoolBall ball)
    {
        var deltaX = (ball.X - (double)CueTip.X) / PoolMath.One;
        var deltaY = (ball.Y - (double)CueTip.Y) / PoolMath.One;

        return Math.Sqrt(deltaX * deltaX + deltaY * deltaY) - ball.Radius / (double)PoolMath.One;
    }
}
