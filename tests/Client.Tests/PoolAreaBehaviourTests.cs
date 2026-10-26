using System;
using System.Linq;
using Xunit;
using YPool.Client.Awt;
using YPool.Client.Pool;
using YPool.Common.Java;
using YPool.Common.Pool;

namespace YPool.Client.Tests;

/// <summary>Input on the pool table (y.po) and what reaches the table window (<see cref="IPoolAreaHandler"/>).</summary>
public class PoolAreaBehaviourTests
{
    private const int Right = 4;

    /// <summary>An 8-ball table, started (my shot, ball in hand), shown in a headless container.</summary>
    private static (Headless H, PoolTestTable T, int Ax, int Ay) Start(string? kind = null)
    {
        var headless = new Headless();
        var props = kind switch
        {
            "9ball" => PoolTestTable.Props("nineBallGame", ""),
            "training" => PoolTestTable.Props("training", ""),
            _ => PoolTestTable.Props(),
        };
        var table = new PoolTestTable(props);
        headless.Container.Add(table.Area, 1, 1, 0, 0);
        headless.Show();
        table.Start();
        Paint(headless);
        int aimerX = table.Area.PoolAimer.GetWorldLeft(headless.Container), aimerY = table.Area.PoolAimer.GetWorldTop(headless.Container);

        return (headless, table, aimerX, aimerY);
    }

    private static void Paint(Headless headless)
    {
        headless.Container.Invalidate();
        headless.Container.RequestRepaint();
        headless.Snapshot(1000).Dispose();
    }

    /// <summary>A point on the cue, <paramref name="distance"/> pixels from the cue ball, in container coordinates.</summary>
    private static (int X, int Y) OnCue(PoolTestTable table, int aimerX, int aimerY, float distance)
    {
        var cue = table.Area.CueSprite;
        var ball = cue.SelectedBall!;
        var direction = new YVector(cue.Cue.X, cue.Cue.Y);
        direction.Normalize();

        return (aimerX + (int)(ball.FloatX + direction.X * distance), aimerY + (int)(ball.FloatY + direction.Y * distance));
    }

    [Fact]
    public void TheShooterGetsTheCueOnTheCueBall()
    {
        var (headless, table, _, _) = Start();

        using (headless)
        {
            var cue = table.Area.CueSprite;
            Assert.True(table.IsMyTurn());
            Assert.True(cue.IsVisible() && cue.IsActive());
            Assert.Same(table.Pool.GetBall(0), cue.SelectedBall);
            Assert.True(table.CueActive());
            Assert.True(table.Area.English.IsActive);
            // a fresh cue points at the ball from (275, 148), its tip 10 px from the centre, 150 long
            Assert.Equal(150F, cue.Cue.Abs(), 2);
            Assert.Equal(10F, cue.Tip.Distance(table.Pool.GetBall(0).FloatX, table.Pool.GetBall(0).FloatY), 2);
            Assert.True(cue.Cue.X < 0);
            // and the aimer predicts the shot: it hits the rack
            Assert.NotEqual(-1, table.Area.PoolAimer.GetIndex());
            Assert.Single(table.Area.PoolAimer.Aim.Path);
            Assert.Equal(3, table.Area.PoolAimer.Aim.Lines.Count);
        }
    }

    [Fact]
    public void DraggingTheCueAimsIt()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var white = table.Pool.GetBall(0);
            var (cueX, cueY) = OnCue(table, aimerX, aimerY, 60);
            // drag the cue round to below the ball: the shot goes up
            int dragX = aimerX + (int)white.FloatX, dragY = aimerY + (int)white.FloatY + 70;
            headless.Send(JEvent.MouseDown, cueX, cueY);
            Assert.True(table.Area.CueSprite.IsGrabbed());
            headless.Send(JEvent.MouseDrag, (cueX + dragX) / 2, (cueY + dragY) / 2);
            headless.Send(JEvent.MouseDrag, dragX, dragY);
            headless.Send(JEvent.MouseUp, dragX, dragY);
            var cue = table.Area.CueSprite;
            Assert.False(cue.IsGrabbed());
            Assert.True(Math.Abs(cue.Cue.X) < 1F && cue.Cue.Y > 149F, $"cue {cue.Cue}");
            // straight up from the kitchen there's no ball: the guide runs to the rail
            Assert.Equal(-1, table.Area.PoolAimer.GetIndex());
            Assert.Equal(new YIPoint(0, 0).X, table.Area.PoolAimer.GetFirstContact().X);
            var marker = table.Area.PoolAimer.Aim.Path[0];
            Assert.True(marker.Y < white.FloatY - 50, $"marker {marker}");
            Assert.DoesNotContain("strike", table.Log);
        }
    }

    [Fact]
    public void RightClickOnABallPointsTheCueAtIt()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var target = table.Pool.GetBall(1);
            headless.Send(JEvent.MouseDown, aimerX + (int)target.FloatX, aimerY + (int)target.FloatY, 0, Right);
            var cue = table.Area.CueSprite;
            var white = table.Pool.GetBall(0);
            // the cue lies on the far side: from the ball away from the target
            var toTarget = new YVector(target.FloatX - white.FloatX, target.FloatY - white.FloatY);
            Assert.True(cue.Cue.Angle(toTarget) > Math.PI - 0.01, $"cue {cue.Cue} target {toTarget}");
            Assert.Equal(1, table.Area.PoolAimer.GetIndex());
        }
    }

    [Fact]
    public void PullingTheCueFillsThePowerBarAndReleasingStrikes()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var cue = table.Area.CueSprite;
            var direction = new YVector(cue.Cue.X, cue.Cue.Y);
            direction.Normalize();
            var (cueX, cueY) = OnCue(table, aimerX, aimerY, 50);

            headless.Send(JEvent.MouseDown, cueX, cueY, 0, Right);
            Assert.True(cue.IsPulled());

            headless.Send(JEvent.MouseDrag, cueX + (int)(direction.X * 30), cueY + (int)(direction.Y * 30), 0, Right);
            var first = cue.PullPower;
            Assert.InRange(first, 28, 31);
            Assert.Equal(first * 160 / 120, table.Area.PowerBar.Level);

            // the "how to shoot" hint replaces the pull hint once
            Assert.Single(table.Log, entry => entry.StartsWith("Fd:", StringComparison.Ordinal));
            Assert.False(table.GetPullHintPending());

            headless.Send(JEvent.MouseDrag, cueX + (int)(direction.X * 300), cueY + (int)(direction.Y * 300), 0, Right);
            Assert.Equal(120, cue.PullPower);
            Assert.Equal(160, table.Area.PowerBar.Level);
            Assert.Single(table.Log, entry => entry.StartsWith("Fd:", StringComparison.Ordinal));
            Assert.DoesNotContain("strike", table.Log);

            headless.Send(JEvent.MouseUp, cueX + (int)(direction.X * 300), cueY + (int)(direction.Y * 300), 0, Right);
            Assert.Contains("strike", table.Log);
            Assert.False(cue.IsActive());
            Assert.False(cue.IsPulled());

            // the table takes the shot: the tip, clamped to 120 px of pull
            var tip = cue.GetPosition(true);
            Assert.Equal(cue.RestTip.X, cue.Tip.X);
            Assert.True(tip.Distance(cue.RestTip) <= 121F);
        }
    }

    [Fact]
    public void PullingForwardResetsTheCueButNotThePowerBar()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var cue = table.Area.CueSprite;
            var direction = new YVector(cue.Cue.X, cue.Cue.Y);
            direction.Normalize();
            var (cueX, cueY) = OnCue(table, aimerX, aimerY, 50);

            headless.Send(JEvent.MouseDown, cueX, cueY, 0, Right);
            headless.Send(JEvent.MouseDrag, cueX + (int)(direction.X * 40), cueY + (int)(direction.Y * 40), 0, Right);
            var level = table.Area.PowerBar.Level;
            Assert.True(level > 0);

            headless.Send(JEvent.MouseDrag, cueX - (int)(direction.X * 20), cueY - (int)(direction.Y * 20), 0, Right);
            Assert.Equal(cue.RestTip.X, cue.Tip.X);
            // CueSprite sends "releasePowerBar", PoolArea waits for "releasePowerbar": the bar stays (Java quirk)
            Assert.Equal(level, table.Area.PowerBar.Level);
            // released near the ball: no strike
            headless.Send(JEvent.MouseUp, cueX - (int)(direction.X * 20), cueY - (int)(direction.Y * 20), 0, Right);
            Assert.DoesNotContain("strike", table.Log);
            Assert.False(cue.IsPulled());
        }
    }

    [Fact]
    public void KeysTurnPullAndStrike()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            long now = 1000;
            CueSprite.Clock = () => now;

            try
            {
                var cue = table.Area.CueSprite;
                var (cueX, cueY) = OnCue(table, aimerX, aimerY, 60);
                headless.Send(JEvent.MouseDown, cueX, cueY);
                headless.Send(JEvent.MouseUp, cueX, cueY);
                Assert.Same(cue, headless.Container.FocusedComponent);
                var before = new YVector(cue.Cue.X, cue.Cue.Y);
                headless.Send(JEvent.KeyAction, 0, 0, JEvent.Right);
                // one tap: 8 units of 0.00025 rad, turned about the tip and then re-aimed from the ball's centre
                // (140 / 150 of it)
                Assert.InRange(before.AngleFrom(cue.Cue), 0.00186, 0.00188);
                headless.Send(JEvent.KeyActionRelease, 0, 0, JEvent.Right);
                // a held key repeats after 220 ms
                headless.Send(JEvent.KeyAction, 0, 0, JEvent.Left);
                now += 100;
                cue.Animate(now);
                Assert.Equal(0.0, before.AngleFrom(cue.Cue), 4);
                now += 200;
                cue.Animate(now);
                Assert.InRange(before.AngleFrom(cue.Cue), -0.00188, -0.00186); // repeated once
                headless.Send(JEvent.KeyActionRelease, 0, 0, JEvent.Left);
                // down pulls by 2 px a press; space strikes
                headless.Send(JEvent.KeyAction, 0, 0, JEvent.Down);
                headless.Send(JEvent.KeyAction, 0, 0, JEvent.Down);
                Assert.True(cue.IsPulled());
                Assert.Equal(4, cue.PullPower);
                Assert.Equal(4 * 160 / 120, table.Area.PowerBar.Level);
                headless.Send(JEvent.KeyPress, 0, 0, ' ');
                Assert.Contains("strike", table.Log);
            }
            finally
            {
                CueSprite.Clock = () => Environment.TickCount64;
            }
        }
    }

    [Fact]
    public void DraggingTheEnglishMarkSetsTheSpin()
    {
        var (headless, table, _, _) = Start();

        using (headless)
        {
            var english = table.Area.English;
            int englishX = english.GetWorldLeft(headless.Container), englishY = english.GetWorldTop(headless.Container);
            // the ball's centre is at (2 + 23, 20 + 23); the mark may go 13 px from it
            Assert.Equal((0F, 0F), (english.GetPosition().X, english.GetPosition().Y));
            english.SetChanged(false);
            headless.Send(JEvent.MouseDown, englishX + 25 + 9, englishY + 43 - 6);
            headless.Send(JEvent.MouseDrag, englishX + 25 + 10, englishY + 43 - 5);
            headless.Send(JEvent.MouseUp, englishX + 25 + 10, englishY + 43 - 5);
            Assert.True(english.IsChanged());
            Assert.Equal((33F, 18F), (english.Tip.X, english.Tip.Y));
            Assert.Equal((5F, -2F), (english.GetPosition().X, english.GetPosition().Y)); // half the offset, truncated
            // beyond the reach: ignored
            headless.Send(JEvent.MouseDown, englishX + 25 + 14, englishY + 43);
            Assert.Equal((33F, 18F), (english.Tip.X, english.Tip.Y));
            // on the wire: 8, then the tip in 16.16
            var writer = new JavaDataWriter();
            english.Write(writer);
            var reader = new JavaDataReader(writer.ToArray());
            Assert.Equal(8, reader.ReadInt());
            Assert.Equal(PoolMath.FloatToFixed(33F), reader.ReadInt());
            Assert.Equal(PoolMath.FloatToFixed(18F), reader.ReadInt());
            // a new turn resets it
            table.Area.SwapArrow(1);
            Assert.Equal((0F, 0F), (english.GetPosition().X, english.GetPosition().Y));
            // inactive (not my turn): ignored
            table.Area.Deactivate();
            headless.Send(JEvent.MouseDown, englishX + 25 + 5, englishY + 43);
            Assert.Equal((0F, 0F), (english.GetPosition().X, english.GetPosition().Y));
        }
    }

    [Fact]
    public void BallInHandIsDraggedAndPlaced()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var white = table.Pool.GetBall(0);
            var sprite = table.Area.BallSprites[0];
            int ballX = aimerX + (int)white.FloatX, by = aimerY + (int)white.FloatY;

            headless.Send(JEvent.MouseDown, ballX, by);
            Assert.True(table.Area.PlacingBall);
            Assert.Same(sprite, table.Area.PlacedBall);
            Assert.False(table.Area.CueSprite.IsVisible());
            Assert.False(table.Area.CueSprite.IsActive());
            Assert.Equal(40, sprite.RowSpan);

            headless.Send(JEvent.MouseDrag, ballX - 40, by - 50);
            Assert.Equal((ballX - 40 - aimerX - 10, by - 50 - aimerY - 10), (sprite.Left, sprite.Top));
            Assert.Equal(154F, white.FloatX); // the ball itself doesn't move until the table says so

            headless.Send(JEvent.MouseUp, ballX - 40, by - 50);
            int x = PoolMath.IntToFixed(ballX - 40 - aimerX), y = PoolMath.IntToFixed(by - 50 - aimerY);
            Assert.Contains($"updatePB:0,{x},{y}", table.Log);
            Assert.False(table.Area.PlacingBall);
            Assert.Equal(20, sprite.RowSpan);

            // the table accepted it: the ball is there and the cue is back on it
            Assert.Equal((x, y), (white.X, white.Y));
            Assert.True(table.Area.CueSprite.IsVisible() && table.Area.CueSprite.IsActive());
        }
    }

    [Fact]
    public void BallInHandDroppedOutsideTheKitchenGoesBack()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var white = table.Pool.GetBall(0);
            var sprite = table.Area.BallSprites[0];
            int left = sprite.Left, top = sprite.Top;
            int ballX = aimerX + (int)white.FloatX, by = aimerY + (int)white.FloatY;
            headless.Send(JEvent.MouseDown, ballX, by);
            headless.Send(JEvent.MouseDrag, ballX + 60, by - 40);
            headless.Send(JEvent.MouseUp, ballX + 60, by - 40);
            // the break must be taken from behind the head string: refused by the area itself
            Assert.DoesNotContain(table.Log, entry => entry.StartsWith("updatePB", StringComparison.Ordinal));
            Assert.Equal((left, top), (sprite.Left, sprite.Top));
            Assert.True(table.Area.CueSprite.IsVisible() && table.Area.CueSprite.IsActive());
        }
    }

    [Fact]
    public void ClickingAPocketCallsIt()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var pockets = table.GetSlots()!;
            var pocket = pockets[3];
            headless.Send(JEvent.MouseDown, aimerX + PoolMath.FixedToInt(pocket.X), aimerY + PoolMath.FixedToInt(pocket.Y));
            Assert.Contains("setSlot:3", table.Log);
            // just inside the radius counts, the rim doesn't
            table.Log.Clear();
            headless.Send(JEvent.MouseDown, aimerX + PoolMath.FixedToInt(pocket.X) + 12, aimerY + PoolMath.FixedToInt(pocket.Y));
            Assert.Contains("setSlot:3", table.Log);
            table.Log.Clear();
            headless.Send(JEvent.MouseDown, aimerX + PoolMath.FixedToInt(pocket.X) + 14, aimerY + PoolMath.FixedToInt(pocket.Y));
            Assert.DoesNotContain("setSlot:3", table.Log);
            // when the table confirms the call, the arrow points at the pocket
            table.Pool.SelectedSlotIndex = 3;
            table.OnPocketSelected(3);
            Assert.Equal(3, table.Area.SelectedSlot);
            Assert.True(table.Area.PoolAimer.Arrow.ArrowVisible);
            Assert.Equal((PoolMath.FixedToInt(pocket.X) - 5, PoolMath.FixedToInt(pocket.Y) - 20), (table.Area.PoolAimer.Arrow.Left, table.Area.PoolAimer.Arrow.Top));
            // it bobs on the aimer's 200 ms timer, and hides at the end of the turn
            table.Area.PoolAimer.HandleTimer(0);
            Assert.Equal(PoolMath.FixedToInt(pocket.Y) - 30, table.Area.PoolAimer.Arrow.Top);
            table.Area.PoolAimer.HandleTimer(0);
            Assert.Equal(PoolMath.FixedToInt(pocket.Y) - 20, table.Area.PoolAimer.Arrow.Top);
            table.Area.PoolAimer.HideArrow();
            Assert.False(table.Area.PoolAimer.Arrow.ArrowVisible);
        }
    }

    [Fact]
    public void NoInputWhileBallsMoveOrBeforeTheGameIsSetUp()
    {
        using var headless = new Headless();
        var table = new PoolTestTable(PoolTestTable.Props());
        headless.Container.Add(table.Area, 1, 1, 0, 0);
        headless.Show();

        Assert.False(table.Area.Ready);
        int aimerX = table.Area.PoolAimer.GetWorldLeft(headless.Container), aimerY = table.Area.PoolAimer.GetWorldTop(headless.Container);
        headless.Send(JEvent.MouseDown, aimerX + 33, aimerY + 33);
        Assert.DoesNotContain(table.Log, entry => entry.StartsWith("setSlot", StringComparison.Ordinal));

        table.Start();
        table.Pool.CurrentState = 1;
        headless.Send(JEvent.MouseDown, aimerX + 33, aimerY + 33);
        Assert.DoesNotContain(table.Log, entry => entry.StartsWith("setSlot", StringComparison.Ordinal));
    }

    [Fact]
    public void NineBallShowsTheBallToHitAndTrainingHasAResetButton()
    {
        var (headless, table, _, _) = Start("9ball");

        using (headless)
        {
            Assert.All(table.Area.BallSprites.Skip(1), sprite => Assert.True(sprite.NumberVisible));
            Assert.Same(table.Area.BallSprites[1].NumberImage, YahooPoolImageList.LoadImages().Numbers[1]);
            table.Area.HideNumbers();
            Assert.All(table.Area.BallSprites, sprite => Assert.False(sprite.NumberVisible));
        }

        var (trainingHeadless, trainingTable, _, _) = Start("training");

        using (trainingHeadless)
        {
            Assert.Equal(1, trainingTable.GetSitCount());
            Assert.NotNull(trainingTable.Area.ResetButton);
            trainingTable.Area.ShowResetButton();
            var resetButton = trainingTable.Area.ResetButton!;
            Paint(trainingHeadless);
            int buttonX = resetButton.GetWorldLeft(trainingHeadless.Container) + 5, by = resetButton.GetWorldTop(trainingHeadless.Container) + 5;
            trainingHeadless.Send(JEvent.MouseDown, buttonX, by);
            trainingHeadless.Send(JEvent.MouseUp, buttonX, by);
            Assert.Contains("reset", trainingTable.Log);
        }
    }

    [Fact]
    public void TableColourRecoloursTheBarsAndTheCloth()
    {
        var (headless, table, _, _) = Start();

        using (headless)
        {
            table.Area.SetTableColor(new JColor(0, 168, 168));
            Assert.Equal(new JColor(0, 75, 75), table.Area.GetBackColor());
            Assert.Equal(new JColor(71, 192, 192), table.Area.Seat0Bar.BackColor);
            Assert.Equal(new JColor(107, 204, 204), table.Area.SideBar.BackColor);

            table.Area.PoolAimer.SetTableColor(new JColor(45, 109, 43));
            Assert.Equal(new JColor(45, 109, 43), table.Area.PoolAimer.ClothColor);
            table.Area.PoolAimer.SetTableColor(new JColor(0, 168, 168));
            Assert.NotEqual(new JColor(0, 168, 168), table.Area.PoolAimer.ClothColor); // darkened for the cloth

            table.Area.SetTableColor(null);
            Assert.Equal(new JColor(0, 75, 75), table.Area.GetBackColor());
        }
    }

    [Fact]
    public void RemoteCueIsShownAndAnimated()
    {
        var (headless, table, _, _) = Start();

        using (headless)
        {
            var cue = table.Area.CueSprite;
            // what the shooter sends
            var writer = new JavaDataWriter();
            cue.Write(writer);
            var reader = new JavaDataReader(writer.ToArray());
            Assert.Equal(20, reader.ReadInt());
            Assert.Equal(PoolMath.FloatToFixed(cue.Tip.X), reader.ReadInt());
            Assert.Equal(PoolMath.FloatToFixed(cue.Tip.Y), reader.ReadInt());
            Assert.Equal(PoolMath.FloatToFixed(cue.Cue.X), reader.ReadInt());
            Assert.Equal(PoolMath.FloatToFixed(cue.Cue.Y), reader.ReadInt());
            Assert.Equal(0, reader.ReadInt());
            // a watcher receives a cue pointing down, pulled 30 px, and animates to it in 10 steps
            cue.Read(new YPoint(0, 0), new YVector(0, 150), 30);
            cue.Update();

            for (var i = 0; i < 10; i++)
            {
                cue.Animate(i);
            }

            var white = table.Pool.GetBall(0);
            Assert.Equal(30, cue.PullPower);
            Assert.Equal(white.FloatX, cue.Tip.X, 1);
            // Java quirk: update() places the received tip with the previous pull (0), then takes the new one
            Assert.Equal(white.FloatY + 10, cue.Tip.Y, 1);
            Assert.True(cue.Cue.Y > 149F);
            cue.ApplyRemoteState();
            Assert.Equal(white.FloatY + 10, cue.RestTip.Y, 1);
            Assert.Equal(white.FloatY + 10 + 30, cue.Tip.Y, 1);
        }
    }
}
