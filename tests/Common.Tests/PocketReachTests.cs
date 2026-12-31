using System;
using Xunit;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;
using YPool.Common.Tests.Fuzz;

namespace YPool.Common.Tests;

/// <summary>A pocket takes every ball that comes within its reach (docs/divergences.md row 63).</summary>
public class PocketReachTests
{
    /// <summary>
    /// A ball rolled gently at a corner pocket, stopping inside its reach, drops. It used to stay up, 12 pixels from
    /// the pocket's centre: the part of the table where pockets aren't looked for overlapped the corner pockets.
    /// </summary>
    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(2, -1, 1)]
    [InlineData(3, -1, -1)]
    [InlineData(5, 1, -1)]
    public void ABallStoppingWithinACornerPocketsReachDrops(int pocketIndex, int awayX, int awayY)
    {
        var game = TableWithOnlyTheCueBall();
        var pocket = Pockets.Centre(pocketIndex);
        var cue = game.Balls[0];
        game.Engine.SetPosition(0, Fixed.FromRaw(pocket.X + (45 * awayX << 16)), Fixed.FromRaw(pocket.Y + (45 * awayY << 16)));

        // The cue tip is behind the ball, on the pocket's diagonal: a ball's radius (10) and a pull of 7.
        var behind = Fixed.FromFloat(17F / MathF.Sqrt(2F)).Raw;
        game.Engine.Strike(0, new Aim(new Vec(behind * awayX, behind * awayY), default, Aiming.NoBall, default));

        var nearest = double.MaxValue;

        for (var tick = 0; tick < 6000 && game.Engine.Moving && !cue.InSlot; tick++)
        {
            game.Engine.Tick();
            nearest = Math.Min(nearest, cue.InSlot ? nearest : FromCentre());
        }

        Assert.True(cue.InSlot, $"stayed up at {cue.X.ToDouble()}, {cue.Y.ToDouble()}, {FromCentre()} from the pocket's centre");
        Assert.Equal(pocketIndex, cue.PocketIndex);
        Assert.True(nearest >= 14 - 0.01, $"rolled on to {nearest} from the centre before it dropped");

        double FromCentre() => TestShot.Distance((pocket.X / 65536.0, pocket.Y / 65536.0), (cue.X.ToDouble(), cue.Y.ToDouble()));
    }

    private static ShownGame TableWithOnlyTheCueBall()
    {
        var game = FuzzShot.BlankTable();
        FuzzShot.PotTheRest(game);

        return game;
    }
}
