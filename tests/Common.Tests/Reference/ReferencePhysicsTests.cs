using System.Linq;
using Xunit;
using Xunit.Abstractions;
using YPool.Common.Tests.Fuzz;

namespace YPool.Common.Tests.Reference;

/// <summary>
/// The engine's ticks against the double-precision reference of its model (<see cref="ReferenceTable"/>), each tick
/// from the engine's own state: they agree but for what 16.16 does to the model.
/// </summary>
public class ReferencePhysicsTests(ITestOutputHelper output)
{
    private const long Seed = 20261107;
    private const int Shots = 3000;

    [Fact]
    public void TheEngineFollowsItsModelInDoublePrecision()
    {
        var comparison = new ReferenceComparison();

        for (var number = 0; number < Shots; number++)
        {
            comparison.Run(ShotGenerator.Generate(Seed, number));
        }

        foreach (var line in comparison.Summary())
        {
            output.WriteLine(line);
        }

        Assert.True(comparison.Ticks > Shots * 10, "the shots are played");
        // Measured (seed 20261107, 3000 shots, about 580 000 ticks): 96.7% of ticks agree exactly, the median is 0, 99%
        // are within 0.012 px, 99.88% within 0.1 px, 99.99% within 0.32 px; the worst, 9 px, is the bottom-left corner
        // pocket's box missing a sliver of its jaw (a ball there is put back by one and not the other). Velocities: the
        // median 7e-5 px/tick, 99.4% within 0.1 px/tick. The bounds leave room for the engine to change a little.
        var positions = comparison.PositionDifferences;
        Assert.True(ReferenceComparison.Quantile(positions, 0.5) <= 0.001, "the median tick agrees within 0.001 px");
        Assert.True(ReferenceComparison.FractionWithin(positions, 0.1) >= 0.995, "99.5% of ticks agree within 0.1 px");
        Assert.True(ReferenceComparison.FractionWithin(positions, 1) >= 0.9999, "99.99% of ticks agree within 1 px");
        Assert.True(ReferenceComparison.FractionWithin(comparison.VelocityDifferences, 0.1) >= 0.99, "99% of ticks' velocities agree within 0.1 px/tick");
    }

    [Fact]
    public void ATableLoadedIsTheEnginesExactly()
    {
        var shot = ShotGenerator.Generate(Seed, 1);
        var game = OriginalShots.NewTable(shot);
        Assert.True(OriginalShots.Strike(shot, game));
        var reference = ReferenceTable.From(game);

        foreach (var ball in game.Engine.Balls)
        {
            var model = reference.Balls[ball.Index];
            Assert.Equal(ball.X.Raw, model.X * 65536);
            Assert.Equal(ball.Y.Raw, model.Y * 65536);
            Assert.Equal(ball.Velocity.X.Raw, model.VelocityX * 65536);
            Assert.Equal(ball.Velocity.Y.Raw, model.VelocityY * 65536);
            Assert.Equal(ball.Roll.X.Raw, model.Roll.X * 65536);
            Assert.Equal(ball.SpinState.Spin.Raw, model.Spin * 65536);
            Assert.Equal(ball.Sliding, model.Sliding);
            Assert.Equal(ball.InSlot, !model.OnTable);
        }

        Assert.Equal(game.Engine.BallsInPlayArea.Select(ball => ball.Index), reference.InPlay.ToArray().Select(ball => ball.Index));
    }
}
