using System;
using System.Linq;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Client.Table;
using YPool.Client.Toolkit;
using YPool.Common.Pool.Kernel;
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>
/// Every table window draws each ball where it is, and nowhere else (T47 of docs/physics-verification-plan.md): the proved
/// <see cref="BallView"/> says where that is, and these see that the windows go by it.
/// </summary>
[Collection("windows")]
public sealed class DrawnBallTests : IDisposable
{
    private const int Potted = 3;

    private readonly bool _wasSmooth = ClientSettings.SmoothMotion;
    private readonly SimulatedRoom _room = new();

    public void Dispose()
    {
        ClientSettings.SmoothMotion = _wasSmooth;
        _room.Dispose();
    }

    /// <summary>
    /// With smooth motion on, a potted ball was drawn on its way from the pocket to the rail, across the table, for a frame or two.
    /// </summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    [InlineData(5, true)]
    [InlineData(1, false)]
    public void APottedBallIsDrawnOnTheRailOrNotAtAll(int pocket, bool isSmooth)
    {
        ClientSettings.SmoothMotion = isSmooth;
        var (table, window) = Train();
        LineUp(window, pocket);
        var watcher = table.Come("bob");
        var unseen = 0;
        var between = 0;
        _room.Stepped = () =>
        {
            foreach (var each in new[] { window, watcher })
            {
                var sprite = each.PoolArea.BallSprites[Potted];

                if (!each.Client.Pool.Balls[Potted].InSlot)
                {
                    Assert.True(sprite.Active);
                }
                else if (!sprite.Active)
                {
                    unseen++;
                }
                else
                {
                    Assert.Equal(BallView.RailY, sprite.CentreY);
                    Assert.InRange(sprite.CentreX, Rail.Start + 1, Rail.PlaceOf(0));
                    between += (sprite.CentreX - Rail.Start) % Rail.Speed == 0 ? 0 : 1;
                }
            }
        };
        Pot(window);
        RunFrames(2500);
        Assert.True(unseen > 0, "the ball never waited for the rail");
        Assert.Equal(isSmooth, between > 0);
        Assert.All(new[] { window, watcher }, each => Assert.Equal((Rail.PlaceOf(0), BallView.RailY), CentreOf(each, Potted)));
    }

    /// <summary>They saw an empty table, on which each ball appeared as it first moved.</summary>
    [Fact]
    public void WhoeverComesToARunningGameSeesItsBalls()
    {
        var (table, window) = Train();
        AssertShownAlike(window, table.Come("bob"));
        LineUp(window, 1);
        Pot(window);
        _room.RunUntil(() => window.Client.Pool.Balls[Potted].InSlot, "the ball drops");

        // It waits for the rail as they come: it isn't drawn, but the others are.
        var carol = table.Come("carol");
        Assert.True(carol.Client.Pool.Balls[Potted].InSlot);
        Assert.False(carol.PoolArea.BallSprites[Potted].Active);
        Assert.All(carol.PoolArea.BallSprites.Where(sprite => sprite.Index != Potted), sprite => Assert.True(sprite.Active));
        RunFrames(2500);
        AssertShownAlike(window, carol);
    }

    /// <summary>A seated player whose connection is lost, and who comes back, sees the balls as they were.</summary>
    [Fact]
    public void WhoeverComesBackSeesTheBalls()
    {
        var table = new SimulatedTable(_room, new TableOptions { Rated = false }, "alice", "bob");
        table.Start();
        table.AppletOf("bob").LeaveTable(table.Number);
        _room.RunUntil(() => table.Find("bob") is null, "bob has left");
        AssertShownAlike(table.WindowOf("alice"), table.Come("bob"));
    }

    [Fact]
    public void BeforeTheFirstGameTheTableIsEmpty()
    {
        var table = new SimulatedTable(_room, new TableOptions { Rated = false }, "alice", "bob");
        _room.RunFor(300);
        Assert.All(table.Windows.SelectMany(window => window.PoolArea.BallSprites), sprite => Assert.False(sprite.Active));
        table.Start();
        Assert.All(table.Windows.SelectMany(window => window.PoolArea.BallSprites), sprite => Assert.True(sprite.Active));
    }

    /// <summary>In training a ball can be taken back from the rail. It is on the table at once, and not on its way there.</summary>
    [Fact]
    public void ABallPutBackOnTheTableIsThereAtOnce()
    {
        ClientSettings.SmoothMotion = true;
        var (_, window) = Train();
        LineUp(window, 1);
        Pot(window);
        RunFrames(2500);
        Assert.True(window.Client.PlaceBall(Potted, 200 << 16, 200 << 16));
        _room.Stepped = () => Assert.Contains(CentreOf(window, Potted), new[] { (Rail.PlaceOf(0), BallView.RailY), (200, 200) });
        RunFrames(300);
        Assert.Equal((200, 200), CentreOf(window, Potted));
    }

    private (SimulatedTable Table, PoolTableWindow Window) Train()
    {
        var table = new SimulatedTable(_room, new TableOptions { Rated = false, Training = true }, "alice");
        table.Start();

        return (table, table.WindowOf("alice"));
    }

    /// <summary>Puts the cue ball and the one to pot in line with a pocket.</summary>
    private void LineUp(PoolTableWindow window, int pocket)
    {
        var hole = Pockets.Centre(pocket);
        var middle = new Vec(272 << 16, 149 << 16);
        double x = middle.X - hole.X;
        double y = middle.Y - hole.Y;
        var length = Math.Sqrt(x * x + y * y);

        foreach (var (ball, away) in new[] { (Potted, 50), (PoolRules.CueBall, 100) })
        {
            var scale = (away << 16) / length;
            Assert.True(window.Client.PlaceBall(ball, hole.X + (int)(x * scale), hole.Y + (int)(y * scale)));
            _room.RunFor(300);
        }
    }

    private static void Pot(PoolTableWindow window) =>
        Assert.True(window.Client.Strike(PoolRules.CueBall, TestStrike.At(window.Client.Pool, 60, Potted), default));

    /// <summary>Display frames 5 ms apart, three to an engine step.</summary>
    private void RunFrames(int milliseconds)
    {
        for (var gone = 0; gone < milliseconds; gone += 5)
        {
            _room.Step(5);
        }

        _room.Stepped = null;
    }

    private static (int X, int Y) CentreOf(PoolTableWindow window, int ball) =>
        (window.PoolArea.BallSprites[ball].CentreX, window.PoolArea.BallSprites[ball].CentreY);

    private static void AssertShownAlike(PoolTableWindow one, PoolTableWindow other)
    {
        Assert.All(other.PoolArea.BallSprites, sprite => Assert.True(sprite.Active));
        Assert.Equal(
            one.PoolArea.BallSprites.Select(sprite => (sprite.CentreX, sprite.CentreY)),
            other.PoolArea.BallSprites.Select(sprite => (sprite.CentreX, sprite.CentreY)));
    }
}
