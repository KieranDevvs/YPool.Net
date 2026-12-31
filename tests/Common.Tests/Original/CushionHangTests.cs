using System;
using System.Threading.Tasks;
using Xunit;
using YPool.Common.Tests.Fuzz;
using YPool.Common.Tests.Reference;
using YPool.Original.Numerics;

namespace YPool.Common.Tests.Original;

/// <summary>A tick of the frozen physics always ends (docs/divergences.md row 55). In the game's own physics that is proved.</summary>
public class CushionHangTests
{
    /// <summary>
    /// A ball rolling along a cushion, its centre on the cushion's line and its velocity across it 1/65 536 of a pixel a
    /// tick: the bounce off the cushion turned it through all but a right angle and rounded back to the same velocity,
    /// so the tick found it hitting the cushion at the same instant for ever (docs/divergences.md row 55; found by the
    /// fuzzer, seed 1 shot 29051). Now it leaves the cushion, and the tick ends.
    /// </summary>
    [Fact]
    public async Task ABallRollingAlongACushionDoesntHangTheTick()
    {
        var game = OriginalShots.BlankTable();
        var pocket = game.Context.Geometry.Pockets[0];

        for (var ball = 1; ball < FuzzShot.BallCount; ball++)
        {
            game.Engine.SetPosition(ball, pocket.X, pocket.Y, pocket.IndexByte);
        }

        var cue = game.Balls[0];
        game.Engine.SetPosition(0, Fixed.FromRaw(32964608), Fixed.FromRaw(4256552), -1);
        cue.Velocity.Set(Fixed.FromRaw(3), Fixed.FromRaw(-32832));
        game.Engine.Active = true;

        var ticking = Task.Run(() =>
        {
            for (var tick = 0; tick < 20; tick++)
            {
                game.Engine.HandleTimer(15);
            }
        });

        Assert.True(await Task.WhenAny(ticking, Task.Delay(TimeSpan.FromSeconds(10))) == ticking, "the tick never ended");
        Assert.True(cue.Velocity.X <= Fixed.Zero, $"still heading into the cushion: {cue.Velocity}");
    }
}
