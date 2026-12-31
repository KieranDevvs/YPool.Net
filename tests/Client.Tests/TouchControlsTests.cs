using System;
using Xunit;
using YPool.Client.Pool;
using YPool.Client.Toolkit.Input;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Tests;

/// <summary>Aiming and shooting with a finger (<see cref="TableHands"/>).</summary>
public class TouchControlsTests
{
    /// <summary>An 8-ball table, started (my shot, ball in hand), shown in a headless container.</summary>
    private static (Headless H, PoolTestTable T, int Ax, int Ay) Start()
    {
        var headless = new Headless();
        var table = new PoolTestTable(PoolTestTable.EightBall);
        headless.Container.Add(table.Area, 1, 1, 0, 0);
        headless.Show();
        table.Start();
        headless.Container.Invalidate();
        headless.Container.RequestRepaint();
        headless.Snapshot(1000).Dispose();

        return (headless, table, table.Area.PoolAimer.GetWorldLeft(headless.Container), table.Area.PoolAimer.GetWorldTop(headless.Container));
    }

    /// <summary>The cue's direction from the ball towards its butt.</summary>
    private static YVector Along(CueSprite cue)
    {
        var direction = new YVector(cue.Cue.X, cue.Cue.Y);
        direction.Normalize();

        return direction;
    }

    private static double CueAngle(CueSprite cue) => Math.Atan2(cue.Cue.Y, cue.Cue.X);

    /// <summary>The cue is at <paramref name="expected"/> (radians, either way round), to a tenth of a radian.</summary>
    private static void AssertCueAngle(double expected, CueSprite cue)
    {
        var difference = Math.IEEERemainder(CueAngle(cue) - expected, 2 * Math.PI);
        Assert.True(Math.Abs(difference) < 0.05, $"cue at {CueAngle(cue)}, expected {expected}");
    }

    /// <summary>A point on the cue, <paramref name="distance"/> pixels from the cue ball, in container coordinates.</summary>
    private static (int X, int Y) OnCue(PoolTestTable table, int aimerX, int aimerY, float distance)
    {
        var ball = table.Pool.Balls[0];
        var along = Along(table.Area.CueSprite);

        return (aimerX + (int)(ball.FloatX + along.X * distance), aimerY + (int)(ball.FloatY + along.Y * distance));
    }

    private static int PullOf(PoolTestTable table) => table.Area.Player.State.Pull >> 16;

    /// <summary><paramref name="distance"/> pixels from the cue ball at <paramref name="angle"/> (radians, y down), in container coordinates.</summary>
    private static (int X, int Y) Round(PoolTestTable table, int aimerX, int aimerY, double angle, double distance)
    {
        var ball = table.Pool.Balls[0];

        return (aimerX + (int)Math.Round(ball.FloatX + Math.Cos(angle) * distance), aimerY + (int)Math.Round(ball.FloatY + Math.Sin(angle) * distance));
    }

    [Fact]
    public void SweepingAFingerRoundTheBallTurnsTheCueByTheSweptAngle()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var cue = table.Area.CueSprite;
            var start = CueAngle(cue);

            // A quarter turn round from the cue: the cue stays put (no jump to the finger) and turns as the finger goes round.
            var (x, y) = Round(table, aimerX, aimerY, start - Math.PI / 2, 80);
            headless.Touch(MouseEventKind.Down, x, y);
            Assert.Equal(start, CueAngle(cue), 3);

            for (var step = 1; step <= 6; step++)
            {
                (x, y) = Round(table, aimerX, aimerY, start - Math.PI / 2 + step * Math.PI / 12, 80);
                headless.Touch(MouseEventKind.Drag, x, y);
            }

            headless.Touch(MouseEventKind.Up, x, y);

            // Swept a quarter turn: so did the cue, still on the ball, still 150 long.
            AssertCueAngle(start + Math.PI / 2, cue);
            Assert.Equal(150F, cue.Cue.Abs(), 1);
            Assert.Equal(10F, cue.Tip.Distance(table.Pool.Balls[0].FloatX, table.Pool.Balls[0].FloatY), 1);
            Assert.DoesNotContain("strike", table.Log);
            Assert.Equal(Controls.NoBall, table.Area.Player.State.Carried);
            Assert.True(cue.IsVisible);
        }
    }

    [Fact]
    public void DraggingTheCueBackPullsItAndLettingGoShoots()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var cue = table.Area.CueSprite;
            var along = Along(cue);
            var angle = CueAngle(cue);
            var (x, y) = OnCue(table, aimerX, aimerY, 70);

            headless.Touch(MouseEventKind.Down, x, y);
            headless.Touch(MouseEventKind.Drag, x + (int)(along.X * 20), y + (int)(along.Y * 20));
            Assert.True(table.Area.Player.State.Pulled);
            headless.Touch(MouseEventKind.Drag, x + (int)(along.X * 40), y + (int)(along.Y * 40));

            // Pulled a quarter further than the finger went (the edge of a phone's screen is never far), and not turned.
            Assert.InRange(PullOf(table), 47, 51);
            Assert.Equal(PullOf(table) * 160 / 120, table.Area.PowerBar.Level);
            Assert.Equal(angle, CueAngle(cue), 3);
            Assert.DoesNotContain("strike", table.Log);

            headless.Touch(MouseEventKind.Up, x + (int)(along.X * 40), y + (int)(along.Y * 40));
            Assert.Single(table.Log, "strike");
            Assert.False(cue.IsVisible);
        }
    }

    [Fact]
    public void SlidingThePulledCueBackTakesTheShotBack()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var along = Along(table.Area.CueSprite);
            var (x, y) = OnCue(table, aimerX, aimerY, 70);

            headless.Touch(MouseEventKind.Down, x, y);
            headless.Touch(MouseEventKind.Drag, x + (int)(along.X * 40), y + (int)(along.Y * 40));
            Assert.True(PullOf(table) > 40);
            headless.Touch(MouseEventKind.Drag, x - (int)(along.X * 5), y - (int)(along.Y * 5));
            headless.Touch(MouseEventKind.Up, x - (int)(along.X * 5), y - (int)(along.Y * 5));

            Assert.DoesNotContain("strike", table.Log);
            Assert.False(table.Area.Player.State.Pulled);
            Assert.Equal(0, table.Area.PowerBar.Level);
            Assert.True(table.Area.Player.IsAiming);
        }
    }

    [Fact]
    public void DraggingTheCueAcrossTurnsIt()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var cue = table.Area.CueSprite;
            var start = CueAngle(cue);
            var (x, y) = Round(table, aimerX, aimerY, start, 100);

            headless.Touch(MouseEventKind.Down, x, y);

            for (var step = 1; step <= 4; step++)
            {
                (x, y) = Round(table, aimerX, aimerY, start + step * 0.05, 100);
                headless.Touch(MouseEventKind.Drag, x, y);
            }

            headless.Touch(MouseEventKind.Up, x, y);

            Assert.False(table.Area.Player.State.Pulled);
            AssertCueAngle(start + 0.2, cue);
            Assert.DoesNotContain("strike", table.Log);
        }
    }

    [Fact]
    public void DraggingDownThePowerBarPullsAndLettingGoShoots()
    {
        var (headless, table, _, _) = Start();

        using (headless)
        {
            var bar = table.Area.PowerBar;
            var x = bar.GetWorldLeft(headless.Container) + 17;
            var y = bar.GetWorldTop(headless.Container) + 60;

            headless.Touch(MouseEventKind.Down, x, y);
            headless.Touch(MouseEventKind.Drag, x, y + 55);
            Assert.InRange(PullOf(table), 59, 60);
            Assert.Equal(PullOf(table) * 160 / 120, bar.Level);

            // Dragged past the bottom: no more than all the way back.
            headless.Touch(MouseEventKind.Drag, x, y + 400);
            Assert.Equal(120, PullOf(table));

            headless.Touch(MouseEventKind.Up, x, y + 400);
            Assert.Single(table.Log, "strike");
        }
    }

    [Fact]
    public void TheMouseCannotShootFromThePowerBar()
    {
        var (headless, table, _, _) = Start();

        using (headless)
        {
            var bar = table.Area.PowerBar;
            var x = bar.GetWorldLeft(headless.Container) + 17;
            var y = bar.GetWorldTop(headless.Container) + 60;

            headless.Send(MouseEventKind.Down, x, y);
            headless.Send(MouseEventKind.Drag, x, y + 55);
            headless.Send(MouseEventKind.Up, x, y + 55);

            Assert.False(table.Area.Player.State.Pulled);
            Assert.DoesNotContain("strike", table.Log);
        }
    }

    [Fact]
    public void TheBallInHandIsMovedHeldOffTheFinger()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var white = table.Pool.Balls[0];
            var ballX = aimerX + (int)Math.Round(white.FloatX);
            var ballY = aimerY + (int)Math.Round(white.FloatY);

            // Near the ball is on it (a finger is wider than a ball).
            headless.Touch(MouseEventKind.Down, ballX + 8, ballY + 10);
            Assert.Equal(0, table.Area.Player.State.Carried);

            headless.Touch(MouseEventKind.Drag, ballX - 30, ballY - 40);
            headless.Touch(MouseEventKind.Up, ballX - 30, ballY - 40);

            // The ball kept its place off the finger.
            Assert.Contains($"place:0,{ballX - 38 - aimerX},{ballY - 50 - aimerY}", table.Log);
            Assert.True(table.Area.CueSprite.IsVisible);
            Assert.True(table.Area.Player.IsAiming);
            Assert.DoesNotContain("strike", table.Log);
        }
    }

    [Fact]
    public void AFingerMovesTheEnglishMarkByHalfItsOwnMove()
    {
        var (headless, table, _, _) = Start();

        using (headless)
        {
            var english = table.Area.English;
            var left = english.GetWorldLeft(headless.Container);
            var top = english.GetWorldTop(headless.Container);

            // Down anywhere on the control (here off the ball): the mark stays in the centre (23, 23) until the finger moves.
            headless.Touch(MouseEventKind.Down, left + 40, top + 70);
            Assert.Equal((23F, 23F), (english.Tip.X, english.Tip.Y));

            headless.Touch(MouseEventKind.Drag, left + 40 + 6, top + 70 - 10);
            headless.Touch(MouseEventKind.Up, left + 40 + 6, top + 70 - 10);
            Assert.Equal((26F, 18F), (english.Tip.X, english.Tip.Y));

            // From where it was; and pushed beyond its reach, along the edge (13 from the centre).
            headless.Touch(MouseEventKind.Down, left + 10, top + 10);
            headless.Touch(MouseEventKind.Drag, left + 10 + 60, top + 10);
            headless.Touch(MouseEventKind.Up, left + 10 + 60, top + 10);
            Assert.InRange(english.Tip.X - 23F, 11F, 13F);
            Assert.True(english.Tip.Y < 23F);
            Assert.InRange(MathF.Sqrt((english.Tip.X - 23F) * (english.Tip.X - 23F) + (english.Tip.Y - 23F) * (english.Tip.Y - 23F)), 12F, 13F);

            // A double tap: back to the centre.
            headless.Touch(MouseEventKind.Down, left + 25, top + 43);
            headless.Touch(MouseEventKind.Up, left + 25, top + 43);
            headless.Touch(MouseEventKind.Down, left + 25, top + 43, clickCount: 2);
            headless.Touch(MouseEventKind.Up, left + 25, top + 43, clickCount: 2);
            Assert.Equal((23F, 23F), (english.Tip.X, english.Tip.Y));
            Assert.Equal(default, table.Area.Player.State.Mark);
        }
    }

    [Fact]
    public void NotOurTurnTheEnglishMarkStays()
    {
        var (headless, table, _, _) = Start();

        using (headless)
        {
            var english = table.Area.English;
            var left = english.GetWorldLeft(headless.Container);
            var top = english.GetWorldTop(headless.Container);
            table.IsWatching = true;

            headless.Touch(MouseEventKind.Down, left + 25, top + 43);
            headless.Touch(MouseEventKind.Drag, left + 45, top + 43);
            headless.Touch(MouseEventKind.Up, left + 45, top + 43);

            Assert.Equal((23F, 23F), (english.Tip.X, english.Tip.Y));
        }
    }

    [Fact]
    public void NotOurTurnAFingerTurnsNothing()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            table.IsWatching = true;
            var cue = table.Area.CueSprite;
            var start = CueAngle(cue);
            var (x, y) = Round(table, aimerX, aimerY, start - Math.PI / 2, 80);

            headless.Touch(MouseEventKind.Down, x, y);
            headless.Touch(MouseEventKind.Drag, x + 30, y + 30);
            headless.Touch(MouseEventKind.Up, x + 30, y + 30);

            Assert.Equal(start, CueAngle(cue), 3);
            Assert.DoesNotContain("strike", table.Log);
        }
    }

    /// <summary>
    /// One finger turns the cue while another pulls it by the power bar. They were mixed up: the first to come up ended what the other
    /// was doing, or shot (docs/physics-verification-plan.md, item 48).
    /// </summary>
    [Fact]
    public void TwoFingersEachHaveTheirOwnHold()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var bar = table.Area.PowerBar;
            var barX = bar.GetWorldLeft(headless.Container) + 17;
            var barY = bar.GetWorldTop(headless.Container) + 60;
            var start = CueAngle(table.Area.CueSprite);
            var (x, y) = Round(table, aimerX, aimerY, start - Math.PI / 2, 80);

            headless.Touch(MouseEventKind.Down, x, y, finger: 0);
            headless.Touch(MouseEventKind.Down, barX, barY, finger: 1);
            headless.Touch(MouseEventKind.Drag, barX, barY + 55, finger: 1);
            var pull = PullOf(table);
            Assert.InRange(pull, 59, 60);
            (x, y) = Round(table, aimerX, aimerY, start - Math.PI / 2 + 0.3, 80);
            headless.Touch(MouseEventKind.Drag, x, y, finger: 0);
            AssertCueAngle(start + 0.3, table.Area.CueSprite);
            Assert.Equal(pull, PullOf(table));

            headless.Touch(MouseEventKind.Up, x, y, finger: 0);
            Assert.DoesNotContain("strike", table.Log);
            headless.Touch(MouseEventKind.Up, barX, barY + 55, finger: 1);
            Assert.Single(table.Log, "strike");
        }
    }

    /// <summary>The system takes the finger, as for a swipe of its own: the pull goes back and nobody shoots (item 48).</summary>
    [Fact]
    public void AFingerTakenAwayDoesNotShoot()
    {
        var (headless, table, _, _) = Start();

        using (headless)
        {
            var bar = table.Area.PowerBar;
            var x = bar.GetWorldLeft(headless.Container) + 17;
            var y = bar.GetWorldTop(headless.Container) + 60;
            headless.Touch(MouseEventKind.Down, x, y);
            headless.Touch(MouseEventKind.Drag, x, y + 55);
            headless.Touch(MouseEventKind.TakenAway, x, y + 55);

            Assert.DoesNotContain("strike", table.Log);
            Assert.False(table.Area.Player.State.Pulled);
            Assert.Equal(0, bar.Level);
        }
    }

    /// <summary>In training a finger brings a potted ball back, as the mouse does (item 48).</summary>
    [Fact]
    public void InTrainingAFingerBringsAPottedBallBack()
    {
        var headless = new Headless();
        var table = new PoolTestTable(PoolTestTable.Training);
        headless.Container.Add(table.Area, 1, 1, 0, 0);
        headless.Show();
        table.Start();
        table.LeaveTwo((150, 150), (300, 217));

        using (headless)
        {
            var aimerX = table.Area.PoolAimer.GetWorldLeft(headless.Container);
            var aimerY = table.Area.PoolAimer.GetWorldTop(headless.Container);
            var potted = table.Area.BallSprites[5];
            var (x, y) = (aimerX + potted.CentreX, aimerY + potted.CentreY);
            headless.Touch(MouseEventKind.Down, x, y);
            headless.Touch(MouseEventKind.Drag, aimerX + 200, aimerY + 100);
            headless.Touch(MouseEventKind.Up, aimerX + 200, aimerY + 100);

            Assert.Contains("place:5,200,100", table.Log);
            Assert.False(table.Pool.Balls[5].InSlot);
        }
    }
}
