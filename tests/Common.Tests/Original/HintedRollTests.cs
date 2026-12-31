using System;
using Xunit;
using YPool.Common.Tests.Fuzz;
using YPool.Common.Tests.Reference;
using YPool.Original.Numerics;
using YPool.Original.Pool;

namespace YPool.Common.Tests.Original;

/// <summary>A shot sent with the aimer's hint rolls as far as the same shot without it (docs/divergences.md row 64).</summary>
public class HintedRollTests
{
    private const double StartX = 70;
    private const double StartY = 150;
    private const double ContactX = 470;

    /// <summary>
    /// A soft shot down the table at a ball too far off to reach, with the first contact the aimer worked out and
    /// without. With it, the ball used to stop a fifth short: 152 pixels, not 189, at a pull of 15.
    /// </summary>
    [Theory]
    [InlineData(8, 0.0)]
    [InlineData(15, 0.0)]
    [InlineData(15, 0.013)]
    [InlineData(15, -0.1)]
    [InlineData(20, 0.05)]
    public void AHintDoesntShortenAShot(int pull, double angle)
    {
        var plain = Rolled(pull, angle, hinted: false);
        var hinted = Rolled(pull, angle, hinted: true);

        Assert.True(plain > 40, $"rolled {plain}");
        Assert.True(Math.Abs(hinted - plain) < 0.5, $"rolled {hinted} with the hint, {plain} without");
    }

    /// <summary>Turning keeps the speed (to 1/65536 of a pixel) and points where it should, whatever the speed and the way.</summary>
    [Fact]
    public void TurningKeepsTheSpeed()
    {
        var random = new Random(64);

        for (var i = 0; i < 20_000; i++)
        {
            var speed = Math.Pow(10, random.NextDouble() * 4 - 2.3);
            var heading = random.NextDouble() * Math.Tau;
            var velocity = new YIVector(Pixels(speed * Math.Cos(heading)), Pixels(speed * Math.Sin(heading)));
            var before = Length(velocity);
            var away = Math.Pow(10, random.NextDouble() * 4 - 1.3);
            var bearing = random.NextDouble() * Math.Tau;
            var direction = new YIVector(Pixels(away * Math.Cos(bearing)), Pixels(away * Math.Sin(bearing)));
            velocity.TurnTo(direction);

            Assert.True(Math.Abs(Length(velocity) - before) <= 1.0 / 65536, $"{before} became {Length(velocity)}, towards {direction}");
            var across = velocity.X.ToDouble() * direction.Y.ToDouble() - velocity.Y.ToDouble() * direction.X.ToDouble();
            Assert.True(Math.Abs(across) / Length(direction) <= 1.0 / 65536, $"{velocity} isn't towards {direction}");
            Assert.True(velocity.X.ToDouble() * direction.X.ToDouble() + velocity.Y.ToDouble() * direction.Y.ToDouble() > 0, "turned the wrong way");
        }
    }

    [Fact]
    public void TurningTowardsNothingChangesNothing()
    {
        var velocity = new YIVector(Pixels(3), Pixels(-1));
        velocity.TurnTo(new YIVector());

        Assert.Equal((Pixels(3), Pixels(-1)), (velocity.X, velocity.Y));
    }

    private static double Length(YIVector vector) => Math.Sqrt(Math.Pow(vector.X.ToDouble(), 2) + Math.Pow(vector.Y.ToDouble(), 2));

    /// <summary>How far the cue ball gets.</summary>
    private static double Rolled(int pull, double angle, bool hinted)
    {
        var game = OriginalShots.BlankTable();
        var pocket = game.Context.Geometry.Pockets[0];

        for (var ball = 1; ball < FuzzShot.BallCount; ball++)
        {
            game.Engine.SetPosition(ball, pocket.X, pocket.Y, pocket.IndexByte);
        }

        var contactY = StartY + (ContactX - StartX) * Math.Tan(angle);
        var cue = game.Balls[0];
        game.Engine.SetPosition(0, Pixels(StartX), Pixels(StartY), -1);
        game.Engine.SetPosition(1, Pixels(ContactX + 20 * Math.Cos(angle)), Pixels(contactY + 20 * Math.Sin(angle)), -1);

        var behind = cue.Radius.ToDouble() + pull;
        var tip = new YIPoint(Pixels(StartX - behind * Math.Cos(angle)), Pixels(StartY - behind * Math.Sin(angle)));
        var contact = hinted ? new YIPoint(Pixels(ContactX), Pixels(contactY)) : new YIPoint();
        Assert.True(game.DoStrike(0, 0, tip, new YIPoint(), contact, hinted ? 1 : -1));

        for (var tick = 0; tick < 6000 && game.Engine.Moving; tick++)
        {
            game.Engine.HandleTimer(15);
        }

        return Math.Sqrt(Math.Pow(cue.X.ToDouble() - StartX, 2) + Math.Pow(cue.Y.ToDouble() - StartY, 2));
    }

    private static Fixed Pixels(double value) => Fixed.FromRaw((int)Math.Round(value * 65536));
}
