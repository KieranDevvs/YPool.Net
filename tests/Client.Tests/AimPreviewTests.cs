using System;
using Xunit;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Tests;

/// <summary>
/// The shot shown while aiming is the shot that is played (docs/divergences.md rows 78 to 80). The guide used to miss balls in a few
/// places, so there was no ghost ball, and the strike left a little off the line.
/// </summary>
public class AimPreviewTests
{
    /// <summary>An 8-ball table, started, with only the cue ball and ball 1 on the cloth.</summary>
    private static (Headless Headless, PoolTestTable Table) Start((int X, int Y) cue, (int X, int Y) ball)
    {
        var headless = new Headless();
        var table = new PoolTestTable(PoolTestTable.EightBall);
        headless.Container.Add(table.Area, 1, 1, 0, 0);
        headless.Show();
        table.Start();
        table.LeaveTwo(cue, ball);

        return (headless, table);
    }

    /// <summary>Points the cue straight at ball 1, with a click of the right button.</summary>
    private static void Aim(PoolTestTable table, (int X, int Y) ball) => table.Area.Player.Do(default(Input) with
    {
        Kind = InputKind.Press,
        With = HandKind.Right,
        On = Spot.Table,
        X = ball.X,
        Y = ball.Y,
        Ball = 1,
        Pocket = Pockets.None,
    });

    /// <summary>
    /// The guide went along the line in steps of about 20 pixels and missed a ball met just at the end of one (docs/physics-verification-plan.md,
    /// item 75), a ball the cue ball touches (92), any ball while the cue ball is in a pocket's mouth (66) and a ball in a mouth that is
    /// met inside it (90).
    /// </summary>
    [Theory]
    [InlineData(100, 150, 140, 150)] // at the end of a step
    [InlineData(211, 83, 171, 83)]
    [InlineData(94, 217, 279, 153)]
    [InlineData(200, 150, 220, 150)] // touching
    [InlineData(200, 150, 212, 166)]
    [InlineData(272, 42, 272, 150)] // from a mouth
    [InlineData(266, 40, 300, 200)]
    [InlineData(238, 51, 284, 39)] // into a mouth
    [InlineData(298, 47, 262, 37)]
    [InlineData(234, 51, 276, 38)]
    public void TheGuideFindsTheBallAhead(int cueX, int cueY, int ballX, int ballY)
    {
        var (headless, table) = Start((cueX, cueY), (ballX, ballY));
        using var _ = headless;
        Aim(table, (ballX, ballY));

        Assert.Equal(1, table.Area.PoolAimer.GetIndex());
        Assert.Equal(3, table.Area.PoolAimer.Aim.Lines.Count);
    }

    /// <summary>The cue's tip was cut to whole pixels before it was sent, so a soft shot left up to several degrees off the line (item 39).</summary>
    [Theory]
    [InlineData(4)]
    [InlineData(20)]
    [InlineData(120)]
    public void TheShotLeavesAlongTheLineShown(int pull)
    {
        var (headless, table) = Start((150, 150), (300, 217));
        using var _ = headless;
        Aim(table, (300, 217));

        for (var pulled = 0; pulled < pull; pulled += 2)
        {
            Press(table, ControlKey.Down);
        }

        Press(table, ControlKey.Shoot);
        var x = table.Struck.Tip.X / 65536.0;
        var y = table.Struck.Tip.Y / 65536.0;

        Assert.InRange(Math.Abs(Math.Atan2(-y, -x) - Math.Atan2(217 - 150, 300 - 150)) * 180 / Math.PI, 0, 0.02);
        Assert.Equal(pull + 10, Math.Sqrt(x * x + y * y), 0.01);
    }

    /// <summary>
    /// The space bar's shot left the cue in hand while the balls rolled, and moving it then changed the break on the shooter's own
    /// screen (item 74).
    /// </summary>
    [Fact]
    public void TheCueIsPutDownAfterEveryShot()
    {
        var (headless, table) = Start((150, 150), (300, 217));
        using var _ = headless;
        Press(table, ControlKey.Down);
        Press(table, ControlKey.Shoot);

        Assert.Contains("strike", table.Log);
        Assert.False(table.Area.CueSprite.IsVisible);
        Assert.False(table.Area.Player.IsAiming);
        var angle = table.Area.Player.State.Cue;
        Press(table, ControlKey.Left);
        Assert.Equal(angle, table.Area.Player.State.Cue);
    }

    private static void Press(PoolTestTable table, ControlKey key) => table.Area.Player.Do(default(Input) with { Kind = InputKind.KeyDown, Key = key });
}
