using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using YPool.Client.Drawing;
using YPool.Client.Pool;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Tests;

/// <summary>
/// Input on the pool table, what it does to the drawing, and what reaches the table window (<see cref="IPoolAreaHandler"/>). What the
/// controls do with it is proved (<see cref="Controls"/>); that it gets to them, and that the screen shows what they say, is tested here.
/// </summary>
public class PoolAreaBehaviourTests
{
    private const ModifierKeys Right = ModifierKeys.Meta;

    /// <summary>A game (8-ball unless told), started, with the first shot ours and the ball in hand, shown in a headless container.</summary>
    private static (Headless H, PoolTestTable T, int Ax, int Ay) Start(TableSettings? settings = null)
    {
        var headless = new Headless();
        var table = new PoolTestTable(settings ?? PoolTestTable.EightBall);
        headless.Container.Add(table.Area, 1, 1, 0, 0);
        headless.Show();
        table.Start();
        Paint(headless);
        var aimerX = table.Area.PoolAimer.GetWorldLeft(headless.Container);
        var aimerY = table.Area.PoolAimer.GetWorldTop(headless.Container);

        return (headless, table, aimerX, aimerY);
    }

    private static void Paint(Headless headless)
    {
        headless.Container.Invalidate();
        headless.Container.RequestRepaint();
        headless.Snapshot(1000).Dispose();
    }

    private static YVector Along(PoolTestTable table)
    {
        var cue = table.Area.CueSprite.Cue;
        var direction = new YVector(cue.X, cue.Y);
        direction.Normalize();

        return direction;
    }

    /// <summary>A point on the cue, <paramref name="distance"/> pixels from the cue ball, in container coordinates.</summary>
    private static (int X, int Y) OnCue(PoolTestTable table, int aimerX, int aimerY, float distance)
    {
        var ball = table.Pool.Balls[0];
        var direction = Along(table);

        return (aimerX + (int)(ball.FloatX + direction.X * distance), aimerY + (int)(ball.FloatY + direction.Y * distance));
    }

    private static int PullOf(PoolTestTable table) => table.Area.Player.State.Pull >> 16;

    [Fact]
    public void TheShooterGetsTheCueOnTheCueBall()
    {
        var (headless, table, _, _) = Start();

        using (headless)
        {
            var cue = table.Area.CueSprite;
            var white = table.Pool.Balls[0];
            Assert.True(cue.IsVisible && cue.IsOurs);
            Assert.True(table.Area.Player.IsAiming);
            Assert.Equal(0, table.Area.Player.State.Ball);
            // a fresh cue points at the ball from (275, 148), its tip 10 px from the centre, 150 long
            Assert.Equal(150F, cue.Cue.Abs(), 2);
            Assert.Equal(10F, cue.Tip.Distance(white.FloatX, white.FloatY), 2);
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
            var white = table.Pool.Balls[0];
            var (cueX, cueY) = OnCue(table, aimerX, aimerY, 60);
            // drag the cue round to below the ball: the shot goes up
            var dragX = aimerX + (int)white.FloatX;
            var dragY = aimerY + (int)white.FloatY + 70;
            headless.Send(MouseEventKind.Down, cueX, cueY);
            headless.Send(MouseEventKind.Drag, (cueX + dragX) / 2, (cueY + dragY) / 2);
            headless.Send(MouseEventKind.Drag, dragX, dragY);
            headless.Send(MouseEventKind.Up, dragX, dragY);
            var cue = table.Area.CueSprite.Cue;
            Assert.True(Math.Abs(cue.X) < 1F && cue.Y > 149F, $"cue {cue}");
            // straight up from the kitchen there's no ball: the guide runs to the rail
            Assert.Equal(-1, table.Area.PoolAimer.GetIndex());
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
            var target = table.Pool.Balls[1];
            headless.Send(MouseEventKind.Down, aimerX + (int)target.FloatX, aimerY + (int)target.FloatY, Right);
            var cue = table.Area.CueSprite.Cue;
            var white = table.Pool.Balls[0];
            // the cue lies on the far side: from the ball away from the target
            var toTarget = new YVector(target.FloatX - white.FloatX, target.FloatY - white.FloatY);
            Assert.True(Math.Abs(cue.AngleFrom(toTarget)) > Math.PI - 0.01, $"cue {cue} target {toTarget}");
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
            var direction = Along(table);
            var (cueX, cueY) = OnCue(table, aimerX, aimerY, 50);

            headless.Send(MouseEventKind.Down, cueX, cueY, Right);
            headless.Send(MouseEventKind.Drag, cueX + (int)(direction.X * 30), cueY + (int)(direction.Y * 30), Right);
            var first = PullOf(table);
            Assert.InRange(first, 28, 31);
            Assert.Equal(first * 160 / 120, table.Area.PowerBar.Level);
            Assert.Equal(10F + first, cue.Tip.Distance(table.Pool.Balls[0].FloatX, table.Pool.Balls[0].FloatY), 1F);

            // the "how to shoot" hint replaces the pull hint once
            Assert.Single(table.Log, entry => entry.StartsWith("message:", StringComparison.Ordinal));
            Assert.False(table.PullHintPending);

            headless.Send(MouseEventKind.Drag, cueX + (int)(direction.X * 300), cueY + (int)(direction.Y * 300), Right);
            Assert.Equal(120, PullOf(table));
            Assert.Equal(160, table.Area.PowerBar.Level);
            Assert.Single(table.Log, entry => entry.StartsWith("message:", StringComparison.Ordinal));
            Assert.DoesNotContain("strike", table.Log);

            headless.Send(MouseEventKind.Up, cueX + (int)(direction.X * 300), cueY + (int)(direction.Y * 300), Right);
            Assert.Single(table.Log, "strike");

            // the cue is put down, and the table has the shot: the tip, with 120 px of pull at most
            Assert.False(cue.IsVisible);
            Assert.Equal(0, table.Area.PowerBar.Level);
            Assert.Equal(0, table.Struck.Ball);
            Assert.InRange(Vectors.Length(table.Struck.Tip), 129 << 16, 130 << 16);
        }
    }

    /// <summary>Leaves the graphics with a big bold font, as a component drawing text in its own font does.</summary>
    private sealed class FontSetter() : YahooComponent(10, 10)
    {
        public override void Paint(YahooGraphics g) => g.SetFont(new Font(DefaultFont.Name, FontStyle.Bold, 20));
    }

    /// <summary>
    /// The "English" and "Power" captions are drawn in their own font, whatever font the graphics were left with by
    /// what painted before them (pulling the cue repaints the power bar alone, which used to draw its caption a size
    /// smaller than when the whole table repainted).
    /// </summary>
    [Fact]
    public void CaptionsKeepTheirFont()
    {
        uint[] Captions(bool fontSetFirst)
        {
            using var headless = new Headless();
            var table = new PoolTestTable(PoolTestTable.EightBall);

            if (fontSetFirst)
            {
                headless.Container.Add(new FontSetter(), 1, 1, 0, 0);
            }

            headless.Container.Add(table.Area, 1, 1, 0, 1);
            headless.Show();
            table.Start();
            headless.Container.Invalidate();
            headless.Container.RequestRepaint();
            using var snapshot = headless.Snapshot(1000);
            var pixels = new List<uint>();

            foreach (var caption in GalleryPoolTests.Captions(table.Area, headless.Container))
            {
                for (var y = caption.Y; y < caption.Y + caption.Height; y++)
                {
                    for (var x = caption.X; x < caption.X + caption.Width; x++)
                    {
                        pixels.Add((uint)snapshot.GetPixel(x, y));
                    }
                }
            }

            return [.. pixels];
        }

        var alone = Captions(fontSetFirst: false);
        Assert.Contains(alone, pixel => pixel == 0xff000000);
        Assert.Equal(alone, Captions(fontSetFirst: true));
    }

    [Fact]
    public void PullingForwardPutsTheCueBackAndEmptiesThePowerBar()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var cue = table.Area.CueSprite;
            var restX = cue.Tip.X;
            var direction = Along(table);
            var (cueX, cueY) = OnCue(table, aimerX, aimerY, 50);

            headless.Send(MouseEventKind.Down, cueX, cueY, Right);
            headless.Send(MouseEventKind.Drag, cueX + (int)(direction.X * 40), cueY + (int)(direction.Y * 40), Right);
            var level = table.Area.PowerBar.Level;
            Assert.True(level > 0);

            // Pushed forwards past the ball, still held: the cue is back at rest with no power, the bar empty.
            headless.Send(MouseEventKind.Drag, cueX - (int)(direction.X * 20), cueY - (int)(direction.Y * 20), Right);
            Assert.Equal(restX, cue.Tip.X);
            Assert.Equal(0, table.Area.PowerBar.Level);

            // Pulled again, the bar fills again.
            headless.Send(MouseEventKind.Drag, cueX + (int)(direction.X * 40), cueY + (int)(direction.Y * 40), Right);
            Assert.Equal(level, table.Area.PowerBar.Level);
            headless.Send(MouseEventKind.Drag, cueX - (int)(direction.X * 20), cueY - (int)(direction.Y * 20), Right);
            Assert.Equal(0, table.Area.PowerBar.Level);

            // released near the ball: no strike
            headless.Send(MouseEventKind.Up, cueX - (int)(direction.X * 20), cueY - (int)(direction.Y * 20), Right);
            Assert.DoesNotContain("strike", table.Log);
            Assert.False(table.Area.Player.State.Pulled);
            Assert.True(cue.IsVisible);
        }
    }

    [Fact]
    public void KeysTurnPullAndStrike()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            long now = 1000;
            ClientTime.Simulated = () => now;

            try
            {
                var cue = table.Area.CueSprite;
                var (cueX, cueY) = OnCue(table, aimerX, aimerY, 60);
                headless.Send(MouseEventKind.Down, cueX, cueY);
                headless.Send(MouseEventKind.Up, cueX, cueY);
                Assert.Same(cue, headless.Container.FocusedComponent);
                var before = new YVector(cue.Cue.X, cue.Cue.Y);
                headless.Send(KeyEventKind.ActionPress, KeyCode.Right);
                // one tap: 8 units of 0.00025 rad, turned about the tip and then re-aimed from the ball's centre
                // (140 / 150 of it)
                Assert.InRange(before.AngleFrom(cue.Cue), 0.00186, 0.00188);
                headless.Send(KeyEventKind.ActionRelease, KeyCode.Right);
                // a held key repeats after 220 ms
                headless.Send(KeyEventKind.ActionPress, KeyCode.Left);
                now += 100;
                table.Area.Tick();
                Assert.Equal(0.0, before.AngleFrom(cue.Cue), 4);
                now += 200;
                table.Area.Tick();
                Assert.InRange(before.AngleFrom(cue.Cue), -0.00188, -0.00186); // repeated once
                headless.Send(KeyEventKind.ActionRelease, KeyCode.Left);
                now += 500;
                table.Area.Tick();
                Assert.InRange(before.AngleFrom(cue.Cue), -0.00188, -0.00186); // let go
                // down pulls by 2 px a press; space strikes
                headless.Send(KeyEventKind.ActionPress, KeyCode.Down);
                headless.Send(KeyEventKind.ActionPress, KeyCode.Down);
                Assert.Equal(4, PullOf(table));
                Assert.Equal(4 * 160 / 120, table.Area.PowerBar.Level);
                headless.Send(KeyEventKind.Press, KeyCode.Space);
                Assert.Single(table.Log, "strike");
            }
            finally
            {
                ClientTime.Simulated = null;
            }
        }
    }

    /// <summary>Up arrow back to rest, or Esc, puts the cue back at rest and empties the power bar.</summary>
    [Fact]
    public void ResettingThePulledCueWithKeysEmptiesThePowerBar()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var (cueX, cueY) = OnCue(table, aimerX, aimerY, 60);
            headless.Send(MouseEventKind.Down, cueX, cueY);
            headless.Send(MouseEventKind.Up, cueX, cueY);
            var restX = table.Area.CueSprite.Tip.X;

            headless.Send(KeyEventKind.ActionPress, KeyCode.Down);
            headless.Send(KeyEventKind.ActionPress, KeyCode.Down);
            Assert.Equal(4 * 160 / 120, table.Area.PowerBar.Level);
            headless.Send(KeyEventKind.ActionPress, KeyCode.Up);
            Assert.Equal(2 * 160 / 120, table.Area.PowerBar.Level);
            headless.Send(KeyEventKind.ActionPress, KeyCode.Up);
            Assert.False(table.Area.Player.State.Pulled);
            Assert.Equal(0, table.Area.PowerBar.Level);

            headless.Send(KeyEventKind.ActionPress, KeyCode.Down);
            headless.Send(KeyEventKind.ActionPress, KeyCode.Down);
            Assert.True(table.Area.PowerBar.Level > 0);
            headless.Send(KeyEventKind.Press, KeyCode.Escape);
            Assert.False(table.Area.Player.State.Pulled);
            Assert.Equal(restX, table.Area.CueSprite.Tip.X);
            Assert.Equal(0, table.Area.PowerBar.Level);
            Assert.DoesNotContain("strike", table.Log);
        }
    }

    [Fact]
    public void DraggingTheEnglishMarkSetsTheSpin()
    {
        var (headless, table, _, _) = Start();

        using (headless)
        {
            var english = table.Area.English;
            var englishX = english.GetWorldLeft(headless.Container);
            var englishY = english.GetWorldTop(headless.Container);
            // the ball's centre is at (2 + 23, 20 + 23); the mark may go 13 px from it
            Assert.Equal((23F, 23F), (english.Tip.X, english.Tip.Y));
            headless.Send(MouseEventKind.Down, englishX + 25 + 9, englishY + 43 - 6);
            headless.Send(MouseEventKind.Drag, englishX + 25 + 10, englishY + 43 - 5);
            headless.Send(MouseEventKind.Up, englishX + 25 + 10, englishY + 43 - 5);
            Assert.Equal((33F, 18F), (english.Tip.X, english.Tip.Y));
            // beyond the reach (anywhere on the control): on its edge, towards the pointer
            headless.Send(MouseEventKind.Down, englishX + 25 + 20, englishY + 43);
            Assert.Equal((36F, 23F), (english.Tip.X, english.Tip.Y));
            headless.Send(MouseEventKind.Drag, englishX + 25 - 20, englishY + 43 - 20);
            Assert.InRange(english.Tip.X, 23 - 10, 23 - 9);
            Assert.InRange(english.Tip.Y, 23 - 10, 23 - 9);
            headless.Send(MouseEventKind.Drag, englishX + 25 + 10, englishY + 43 - 5);
            headless.Send(MouseEventKind.Up, englishX + 25 + 10, englishY + 43 - 5);
            // the shot has half the offset, in whole pixels
            headless.Send(KeyEventKind.ActionPress, KeyCode.Down);
            headless.Send(KeyEventKind.Press, KeyCode.Space);
            Assert.Equal(new Vec(5 << 16, -2 << 16), table.Struck.Spin);
            // the next shot starts with the mark in the centre again
            table.NextShot(turn: 1);
            Assert.Equal((23F, 23F), (english.Tip.X, english.Tip.Y));
            // not our shot: ignored
            table.IsWatching = true;
            headless.Send(MouseEventKind.Down, englishX + 25 + 5, englishY + 43);
            Assert.Equal((23F, 23F), (english.Tip.X, english.Tip.Y));
        }
    }

    [Fact]
    public void BallInHandIsDraggedAndPlaced()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var white = table.Pool.Balls[0];
            var sprite = table.Area.BallSprites[0];
            var ballX = aimerX + (int)white.FloatX;
            var ballY = aimerY + (int)white.FloatY;

            headless.Send(MouseEventKind.Down, ballX, ballY);
            Assert.Equal(0, table.Area.Player.State.Carried);
            Assert.False(table.Area.CueSprite.IsVisible);
            Assert.Equal(40, sprite.RowSpan);

            headless.Send(MouseEventKind.Drag, ballX - 40, ballY - 50);
            Assert.Equal((ballX - 40 - aimerX - 10, ballY - 50 - aimerY - 10), (sprite.Left, sprite.Top));
            Assert.Equal(154F, white.FloatX); // the ball itself doesn't move until the table says so

            headless.Send(MouseEventKind.Up, ballX - 40, ballY - 50);
            Assert.Contains($"place:0,{ballX - 40 - aimerX},{ballY - 50 - aimerY}", table.Log);
            Assert.Equal(20, sprite.RowSpan);

            // the table accepted it: the ball is there and the cue is back on it
            Assert.Equal((ballX - 40 - aimerX, ballY - 50 - aimerY), (white.X.ToInt(), white.Y.ToInt()));
            Assert.True(table.Area.CueSprite.IsVisible);
            Assert.True(table.Area.Player.IsAiming);
            Assert.Equal(10F, table.Area.CueSprite.Tip.Distance(white.FloatX, white.FloatY), 1);
        }
    }

    /// <summary>
    /// The ball moves as far as the hand does, so it doesn't jump when it is taken by its edge, and a click on it alone doesn't move it
    /// (docs/physics-verification-plan.md, item 46).
    /// </summary>
    [Fact]
    public void TheBallInHandMovesOnlyAsFarAsTheHand()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var sprite = table.Area.BallSprites[0];
            var (left, top) = (sprite.Left, sprite.Top);
            var ballX = aimerX + 154 + 6;
            var ballY = aimerY + 148 - 5;
            headless.Send(MouseEventKind.Down, ballX, ballY);
            Assert.Equal((left, top), (sprite.Left, sprite.Top));
            headless.Send(MouseEventKind.Up, ballX, ballY);
            Assert.DoesNotContain(table.Log, entry => entry.StartsWith("place:", StringComparison.Ordinal));
            Assert.True(table.Area.CueSprite.IsVisible);

            headless.Send(MouseEventKind.Down, ballX, ballY);
            headless.Send(MouseEventKind.Drag, ballX - 10, ballY + 7);
            Assert.Equal((left - 10, top + 7), (sprite.Left, sprite.Top));
        }
    }

    [Fact]
    public void ForTheBreakTheBallInHandStaysBehindTheLine()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var sprite = table.Area.BallSprites[0];
            headless.Send(MouseEventKind.Down, aimerX + 154, aimerY + 148);
            headless.Send(MouseEventKind.Drag, aimerX + 214, aimerY + 108);
            Assert.Equal((143, 98), (sprite.Left, sprite.Top));
            headless.Send(MouseEventKind.Up, aimerX + 214, aimerY + 108);
            Assert.Contains("place:0,153,108", table.Log);
        }
    }

    [Fact]
    public void BallInHandDroppedWhereItMayNotGoGoesBack()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var sprite = table.Area.BallSprites[0];
            var (left, top) = (sprite.Left, sprite.Top);

            foreach (var end in new[] { MouseEventKind.Up, MouseEventKind.TakenAway })
            {
                // on the cushion
                headless.Send(MouseEventKind.Down, aimerX + 154, aimerY + 148);
                headless.Send(MouseEventKind.Drag, aimerX + 104, aimerY + 20);
                Assert.Equal((94, 10), (sprite.Left, sprite.Top));
                headless.Send(end, aimerX + 104, aimerY + 20);
                Assert.DoesNotContain(table.Log, entry => entry.StartsWith("place:", StringComparison.Ordinal));
                Assert.Equal((left, top), (sprite.Left, sprite.Top));
                Assert.True(table.Area.CueSprite.IsVisible);
            }
        }
    }

    /// <summary>The server never answered: until it does, there is no cue and nothing can be done.</summary>
    [Fact]
    public void APlacedBallWaitsForTheAnswer()
    {
        var (headless, table, aimerX, aimerY) = Start();
        table.AnswersPlacing = false;

        using (headless)
        {
            var sprite = table.Area.BallSprites[0];
            var (left, top) = (sprite.Left, sprite.Top);
            headless.Send(MouseEventKind.Down, aimerX + 154, aimerY + 148);
            headless.Send(MouseEventKind.Drag, aimerX + 100, aimerY + 100);
            headless.Send(MouseEventKind.Up, aimerX + 100, aimerY + 100);
            Assert.Equal((90, 90), (sprite.Left, sprite.Top));
            Assert.False(table.Area.CueSprite.IsVisible);

            // Refused: it goes back.
            table.Area.Player.Do(InputKind.Answer);
            Assert.Equal((left, top), (sprite.Left, sprite.Top));
            Assert.True(table.Area.CueSprite.IsVisible);
        }
    }

    /// <summary>Only the 8 is left to pot, for seat 0.</summary>
    private static RulesState OnTheEight(RulesState game) => game with
    {
        Group0 = BallGroup.Solids,
        OnTable = game.OnTable & ~PoolRules.BallsOf(BallGroup.Solids),
        BallInHand = false,
        CalledPocket = 5,
    };

    [Fact]
    public void ClickingAPocketCallsIt()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var pocketX = aimerX + Pockets.CentreX[3];
            var pocketY = aimerY + Pockets.CentreY[3];

            void Click(int x, int y)
            {
                table.Log.Clear();
                headless.Send(MouseEventKind.Down, x, y);
                headless.Send(MouseEventKind.Up, x, y);
            }

            // there is none to call yet
            Click(pocketX, pocketY);
            Assert.Empty(table.Log);

            table.Change(OnTheEight);
            Click(pocketX, pocketY);
            Assert.Equal(["pocket:3"], table.Log);
            // just inside the radius counts, the rim doesn't
            Click(pocketX + 12, pocketY);
            Assert.Equal(["pocket:3"], table.Log);
            Click(pocketX + 14, pocketY);
            Assert.Empty(table.Log);
            // when the table confirms the call, the arrow points at the pocket
            table.Change(game => game with { CalledPocket = 3 });
            var arrow = table.Area.PoolAimer.Arrow;
            Assert.True(arrow.ArrowVisible);
            Assert.Equal((Pockets.CentreX[3] - 5, Pockets.CentreY[3] - 20), (arrow.Left, arrow.Top));
            // it bobs on the aimer's 200 ms timer
            table.Area.PoolAimer.HandleTimer(0);
            Assert.Equal(Pockets.CentreY[3] - 30, arrow.Top);
            table.Area.PoolAimer.HandleTimer(0);
            Assert.Equal(Pockets.CentreY[3] - 20, arrow.Top);
            // and it is gone as soon as the shot is, a resignation included
            table.Change(game => game with { Phase = RulesPhase.Over });
            Assert.False(arrow.ArrowVisible);
        }
    }

    [Fact]
    public void NoInputWhileBallsMoveOrBeforeTheGameIsSetUp()
    {
        using var headless = new Headless();
        var table = new PoolTestTable(PoolTestTable.EightBall);
        headless.Container.Add(table.Area, 1, 1, 0, 0);
        headless.Show();

        Assert.False(table.Area.Ready);
        var aimerX = table.Area.PoolAimer.GetWorldLeft(headless.Container);
        var aimerY = table.Area.PoolAimer.GetWorldTop(headless.Container);
        table.Log.Clear();
        headless.Send(MouseEventKind.Down, aimerX + 33, aimerY + 33);
        headless.Send(MouseEventKind.Up, aimerX + 33, aimerY + 33);
        headless.Send(KeyEventKind.ActionPress, KeyCode.Down);
        table.Area.Tick();
        Assert.Empty(table.Log);

        table.Start();
        table.Change(game => OnTheEight(game) with { Phase = RulesPhase.Moving });
        table.Log.Clear();
        headless.Send(MouseEventKind.Down, aimerX + 33, aimerY + 33);
        headless.Send(MouseEventKind.Up, aimerX + 33, aimerY + 33);
        headless.Send(KeyEventKind.ActionPress, KeyCode.Down);
        headless.Send(KeyEventKind.Press, KeyCode.Space);
        table.Area.Tick();
        Assert.Empty(table.Log);
        Assert.False(table.Area.CueSprite.IsVisible);
    }

    [Fact]
    public void NineBallShowsTheBallToHitAndTrainingHasAResetButton()
    {
        var (headless, table, _, _) = Start(PoolTestTable.NineBall);

        using (headless)
        {
            Assert.All(table.Area.BallSprites.Skip(1), sprite => Assert.True(sprite.NumberVisible));
            Assert.Same(table.Area.BallSprites[1].NumberImage, YahooPoolImageList.LoadImages().Numbers[1]);
            table.Area.HideNumbers();
            Assert.All(table.Area.BallSprites, sprite => Assert.False(sprite.NumberVisible));
        }

        var (trainingHeadless, trainingTable, _, _) = Start(PoolTestTable.Training);

        using (trainingHeadless)
        {
            Assert.Equal(1, trainingTable.SitCount);
            Assert.NotNull(trainingTable.Area.ResetButton);
            trainingTable.Area.OfferReset(true);
            var resetButton = trainingTable.Area.ResetButton!;
            Paint(trainingHeadless);
            var buttonX = resetButton.GetWorldLeft(trainingHeadless.Container) + 5;
            var buttonY = resetButton.GetWorldTop(trainingHeadless.Container) + 5;
            trainingHeadless.Send(MouseEventKind.Down, buttonX, buttonY);
            trainingHeadless.Send(MouseEventKind.Up, buttonX, buttonY);
            Assert.Contains("reset", trainingTable.Log);
        }
    }

    [Fact]
    public void TableColourRecoloursTheBarsAndTheCloth()
    {
        var (headless, table, _, _) = Start();

        using (headless)
        {
            table.Area.SetTableColor(new RgbColor(0, 168, 168));
            Assert.Equal(new RgbColor(0, 75, 75), table.Area.GetBackColor());
            Assert.Equal(new RgbColor(71, 192, 192), table.Area.Seat0Bar.BackColor);
            Assert.Equal(new RgbColor(107, 204, 204), table.Area.SideBar.BackColor);

            table.Area.PoolAimer.SetTableColor(new RgbColor(45, 109, 43));
            Assert.Equal(new RgbColor(45, 109, 43), table.Area.PoolAimer.ClothColor);
            table.Area.PoolAimer.SetTableColor(new RgbColor(0, 168, 168));
            Assert.NotEqual(new RgbColor(0, 168, 168), table.Area.PoolAimer.ClothColor); // darkened for the cloth

            table.Area.SetTableColor(null);
            Assert.Equal(new RgbColor(0, 75, 75), table.Area.GetBackColor());
        }
    }

    /// <summary>
    /// Whoever watches sees the shooter's cue where the shooter has it. It used to be placed with the pull of the message before
    /// (docs/physics-verification-plan.md, item 53).
    /// </summary>
    [Fact]
    public void AWatchedCueGlidesToWhereTheShooterHasIt()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            table.IsWatching = true;
            var cue = table.Area.CueSprite;
            var white = table.Pool.Balls[0];
            Assert.True(cue.IsVisible);
            Assert.False(cue.IsOurs);
            Assert.True(cue.Cue.X < 0);

            // it now points up from below, pulled back 30 px, with the mark off the centre
            table.WatchedCue = new CueView(table.State.Turn, 0, new Vec(0, 150 << 16), 30 << 16, new Vec(6, -4));
            table.Area.ShowControls();
            Assert.Equal((26F, 21F), (table.Area.English.Tip.X, table.Area.English.Tip.Y));
            Assert.Equal(30 * 160 / 120, table.Area.PowerBar.Level);
            Assert.True(cue.Cue.X < 0);

            for (var step = 0; step < 10; step++)
            {
                table.Area.Tick();
            }

            Assert.Equal((white.FloatX, white.FloatY + 10 + 30), (cue.Tip.X, cue.Tip.Y));
            Assert.Equal((0F, 150F), (cue.Cue.X, cue.Cue.Y));

            // there is no shot to show, and it doesn't get in the way of the mouse
            Assert.Equal(-1, table.Area.PoolAimer.GetIndex());
            Assert.False(cue.Contains(aimerX + (int)cue.Tip.X, aimerY + (int)cue.Tip.Y + 60));

            // a new shot: the cue is laid there at once
            table.NextShot(turn: 1);
            Assert.Equal((-150F, 0F), (cue.Cue.X, cue.Cue.Y));
        }
    }

    [Fact]
    public void TheOthersAreShownTheCueOnlyWhenItHasMoved()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            table.Area.Tick();
            table.Area.Tick();
            var first = Assert.Single(table.Told);
            Assert.Equal(new CueView(table.State.Turn, 0, new Vec(-150 << 16, 0), 0, default), first);

            var (cueX, cueY) = OnCue(table, aimerX, aimerY, 60);
            headless.Send(MouseEventKind.Down, cueX, cueY);
            headless.Send(MouseEventKind.Drag, cueX, cueY + 20);
            headless.Send(MouseEventKind.Drag, cueX, cueY + 30);
            table.Area.Tick();
            table.Area.Tick();
            Assert.Equal(2, table.Told.Count);
            Assert.Equal(table.Area.Player.State.Cue, table.Told[1].Cue);
        }
    }

    /// <summary>Two buttons are two hands: what the one does ends with that one (docs/physics-verification-plan.md, item 48).</summary>
    [Fact]
    public void EachButtonOfTheMouseHasItsOwnHold()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var direction = Along(table);
            var (cueX, cueY) = OnCue(table, aimerX, aimerY, 60);
            headless.Send(MouseEventKind.Down, cueX, cueY);
            headless.Send(MouseEventKind.Down, cueX, cueY, Right);
            headless.Send(MouseEventKind.Drag, cueX + (int)(direction.X * 40), cueY, Right);
            Assert.InRange(PullOf(table), 39, 41);
            headless.Send(MouseEventKind.Up, cueX + (int)(direction.X * 40), cueY);
            Assert.DoesNotContain("strike", table.Log);
            Assert.InRange(PullOf(table), 39, 41);
            headless.Send(MouseEventKind.Up, cueX + (int)(direction.X * 40), cueY, Right);
            Assert.Single(table.Log, "strike");
        }
    }

    /// <summary>The system takes the pointer away, as when another window comes up: the cue goes back, and nobody shoots (item 48).</summary>
    [Fact]
    public void ATouchTakenAwayDoesNotShoot()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var direction = Along(table);
            var (cueX, cueY) = OnCue(table, aimerX, aimerY, 60);
            headless.Send(MouseEventKind.Down, cueX, cueY, Right);
            headless.Send(MouseEventKind.Drag, cueX + (int)(direction.X * 40), cueY, Right);
            headless.Send(MouseEventKind.TakenAway, cueX + (int)(direction.X * 40), cueY, Right);
            Assert.DoesNotContain("strike", table.Log);
            Assert.Equal(0, table.Area.PowerBar.Level);
            Assert.True(table.Area.CueSprite.IsVisible);
        }
    }

    /// <summary>An arrow key that was down when the keyboard went elsewhere turned the cue for good (item 48).</summary>
    [Fact]
    public void AKeyIsForgottenWhenTheKeyboardGoesElsewhere()
    {
        var (headless, table, _, _) = Start();

        using (headless)
        {
            long now = 1000;
            ClientTime.Simulated = () => now;

            try
            {
                headless.Container.DispatchEvent(new FocusEvent(headless.Container, gained: true));
                table.Area.CueSprite.RequestFocus(true);
                headless.Send(KeyEventKind.ActionPress, KeyCode.Left);
                now += 500;
                table.Area.Tick();
                var other = new YahooTextBox(headless.Container.Processor.Timers, 10);
                headless.Container.Add(other, 1, 1, 0, 1);
                other.RequestFocus(true);
                Assert.Same(other, headless.Container.FocusedComponent);
                var cue = table.Area.Player.State.Cue;
                now += 500;
                table.Area.Tick();
                Assert.Equal(cue, table.Area.Player.State.Cue);
            }
            finally
            {
                ClientTime.Simulated = null;
            }
        }
    }

    /// <summary>After a click on the spin ball the keys still turned nothing: they had gone with the click (item 48).</summary>
    [Fact]
    public void TheKeysStayWithTheCueWhereverOnTheTableTheClickIs()
    {
        var (headless, table, aimerX, aimerY) = Start();

        using (headless)
        {
            var english = table.Area.English;
            headless.Send(MouseEventKind.Down, english.GetWorldLeft(headless.Container) + 30, english.GetWorldTop(headless.Container) + 40);
            headless.Send(MouseEventKind.Up, english.GetWorldLeft(headless.Container) + 30, english.GetWorldTop(headless.Container) + 40);
            Assert.Same(table.Area.CueSprite, headless.Container.FocusedComponent);
            headless.Send(MouseEventKind.Down, aimerX + 300, aimerY + 60);
            headless.Send(MouseEventKind.Up, aimerX + 300, aimerY + 60);
            Assert.Same(table.Area.CueSprite, headless.Container.FocusedComponent);
            headless.Send(KeyEventKind.ActionPress, KeyCode.Down);
            Assert.Equal(2, PullOf(table));
        }
    }

    /// <summary>The space bar held down over the end of a shot didn't come up for the next one, and struck at once (item 48).</summary>
    [Fact]
    public void AKeyHeldSinceTheLastShotDoesNothing()
    {
        var (headless, table, _, _) = Start();

        using (headless)
        {
            table.Area.CueSprite.RequestFocus(true);
            headless.Send(KeyEventKind.ActionPress, KeyCode.Down);
            headless.Send(KeyEventKind.Press, KeyCode.Space);
            Assert.Single(table.Log, "strike");
            table.NextShot(turn: 0);
            headless.Send(KeyEventKind.ActionPress, KeyCode.Down);
            Assert.Equal(0, PullOf(table));
            headless.Send(KeyEventKind.ActionRelease, KeyCode.Down);
            headless.Send(KeyEventKind.ActionPress, KeyCode.Down);
            Assert.Equal(2, PullOf(table));
            headless.Send(KeyEventKind.Press, KeyCode.Space);
            Assert.Single(table.Log, "strike");
            headless.Send(KeyEventKind.Release, KeyCode.Space);
            headless.Send(KeyEventKind.Press, KeyCode.Space);
            Assert.Equal(2, table.Log.Count(entry => entry == "strike"));
        }
    }

    /// <summary>The strike couldn't be sent, such as with the clock just run out: the cue is there again, with the mark in the centre.</summary>
    [Fact]
    public void AStrikeThatWasNotSentIsTakenBack()
    {
        var (headless, table, _, _) = Start();
        table.TakesStrikes = false;

        using (headless)
        {
            table.Area.CueSprite.RequestFocus(true);
            headless.Send(KeyEventKind.ActionPress, KeyCode.Down);
            headless.Send(KeyEventKind.Press, KeyCode.Space);
            Assert.DoesNotContain("strike", table.Log);
            Assert.True(table.Area.CueSprite.IsVisible);
            Assert.True(table.Area.Player.IsAiming);
            Assert.Equal(0, table.Area.PowerBar.Level);
        }
    }

    /// <summary>
    /// In training any ball on the table may be struck, and the cue goes to the one that is clicked. The table used to lose its aim when
    /// that one lay in a pocket (docs/physics-verification-plan.md, item 95).
    /// </summary>
    [Fact]
    public void InTrainingTheCueGoesToTheBallClicked()
    {
        var (headless, table, aimerX, aimerY) = Start(PoolTestTable.Training);

        using (headless)
        {
            table.LeaveTwo((150, 150), (300, 217));
            headless.Send(MouseEventKind.Down, aimerX + 300, aimerY + 217);
            headless.Send(MouseEventKind.Up, aimerX + 300, aimerY + 217);
            Assert.Equal(1, table.Area.Player.State.Ball);
            Assert.Equal(10F, table.Area.CueSprite.Tip.Distance(300, 217), 1);

            // A ball in a pocket can't be struck, but it can be put back on the table.
            var potted = table.Area.BallSprites[5];
            headless.Send(MouseEventKind.Down, aimerX + potted.CentreX, aimerY + potted.CentreY);
            headless.Send(MouseEventKind.Drag, aimerX + 200, aimerY + 100);
            headless.Send(MouseEventKind.Up, aimerX + 200, aimerY + 100);
            Assert.Contains("place:5,200,100", table.Log);
            Assert.Equal(-1, table.Pool.Balls[5].PocketIndex);
        }
    }
}
