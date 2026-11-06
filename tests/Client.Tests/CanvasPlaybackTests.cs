using System;
using SkiaSharp;
using Xunit;
using YPool.Client.Hosting;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Tests;

/// <summary>
/// The canvas recorded on the UI thread and played into buffers where it's shown (<see cref="CanvasPlayback"/>): frame
/// for frame, the same pixels as painting it (<see cref="Toolkit.CanvasSurface.Paint"/>). Without a graphics card the
/// buffers are in memory, as here; with one, the same recordings are played on it.
/// </summary>
public class CanvasPlaybackTests
{
    /// <summary>A started table at <paramref name="scale"/>, laid out and not painted yet, untouched by timers.</summary>
    private static (Headless Headless, PoolTestTable Table) Table(float scale)
    {
        var headless = new Headless(Toolkit.CanvasSurface.DefaultSettings with { Scale = scale });
        var table = new PoolTestTable(PoolTestTable.Props());
        headless.Container.Add(table.Area, 1, 1, 0, 0);
        headless.Container.Attach();
        var (width, height) = headless.Container.GetPreferredSize();
        headless.Surface.SetSize(width, height);
        table.Start();
        table.FixRolls();

        return (headless, table);
    }

    private static SKBitmap Pixels(SKImage image)
    {
        var bitmap = new SKBitmap(new SKImageInfo(image.Width, image.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        image.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0);

        return bitmap;
    }

    [Theory]
    [InlineData(1F)]
    [InlineData(2F)]
    [InlineData(3.1F)]
    public void PlayedBackFramesArePaintedFrames(float scale)
    {
        var (painted, paintedTable) = Table(scale);
        var (recorded, recordedTable) = Table(scale);

        using (painted)
        using (recorded)
        {
            var playback = new CanvasPlayback(recorded.Surface, () => { });
            var width = (int)MathF.Round(recorded.Surface.Width * scale);
            var height = (int)MathF.Round(recorded.Surface.Height * scale);
            using var screen = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
            var aimerX = paintedTable.Area.PoolAimer.GetWorldLeft(painted.Container);
            var aimerY = paintedTable.Area.PoolAimer.GetWorldTop(painted.Container);
            var ball = paintedTable.Pool.GetBall(0);
            var start = Math.Atan2(paintedTable.Area.CueSprite.Cue.Y, paintedTable.Area.CueSprite.Cue.X) - Math.PI / 2;

            (int, int) Round(double angle) => (aimerX + (int)(ball.FloatX + Math.Cos(angle) * 90), aimerY + (int)(ball.FloatY + Math.Sin(angle) * 90));

            void Both(MouseEventKind kind, (int X, int Y) at)
            {
                painted.Touch(kind, at.X, at.Y);
                recorded.Touch(kind, at.X, at.Y);
            }

            // The first frame paints everything; then a cue turning, pulled back and shot, a little changing each frame.
            for (var frame = 0; frame <= 12; frame++)
            {
                if (frame == 1)
                {
                    Both(MouseEventKind.Down, Round(start));
                }
                else if (frame is > 1 and < 8)
                {
                    Both(MouseEventKind.Drag, Round(start + frame * 0.15));
                }
                else if (frame == 8)
                {
                    Both(MouseEventKind.Up, Round(start + 1.05));
                }

                painted.Container.FlushPendingRepaint();
                recorded.Container.FlushPendingRepaint();
                using var image = painted.Surface.Paint()!;
                using var expected = Pixels(image);

                playback.Enqueue(recorded.Surface.Record()!);
                screen.Canvas.Clear(SKColors.Magenta);
                playback.Draw(screen.Canvas, null, new SKRect(0, 0, width, height), new SKSamplingOptions(SKFilterMode.Nearest));
                using var shownImage = screen.Snapshot();
                using var shown = Pixels(shownImage);

                Assert.True(expected.Bytes.AsSpan().SequenceEqual(shown.Bytes), $"frame {frame} differs");
            }

            Assert.Equal(paintedTable.Log, recordedTable.Log);
            Assert.False(playback.OnGraphicsCard);
        }
    }

    /// <summary>Frames Avalonia never got round to drawing are all played at the next draw: none is lost.</summary>
    [Fact]
    public void FramesWaitingAreAllPlayed()
    {
        var (painted, paintedTable) = Table(1);
        var (recorded, _) = Table(1);

        using (painted)
        using (recorded)
        {
            var playback = new CanvasPlayback(recorded.Surface, () => { });
            var width = recorded.Surface.Width;
            var height = recorded.Surface.Height;
            using var screen = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
            var aimerX = paintedTable.Area.PoolAimer.GetWorldLeft(painted.Container);
            var aimerY = paintedTable.Area.PoolAimer.GetWorldTop(painted.Container);
            var ball = paintedTable.Pool.GetBall(0);

            foreach (var headless in new[] { painted, recorded })
            {
                headless.Touch(MouseEventKind.Down, aimerX + (int)ball.FloatX, aimerY + (int)ball.FloatY + 90);
            }

            for (var frame = 0; frame < 6; frame++)
            {
                foreach (var headless in new[] { painted, recorded })
                {
                    headless.Touch(MouseEventKind.Drag, aimerX + (int)ball.FloatX + frame * 12, aimerY + (int)ball.FloatY + 90);
                    headless.Container.FlushPendingRepaint();
                }

                painted.Surface.Paint()!.Dispose();
                playback.Enqueue(recorded.Surface.Record()!);
            }

            using var image = painted.Surface.Paint()!;
            using var expected = Pixels(image);
            playback.Enqueue(recorded.Surface.Record()!);
            playback.Draw(screen.Canvas, null, new SKRect(0, 0, width, height), new SKSamplingOptions(SKFilterMode.Nearest));
            using var shownImage = screen.Snapshot();
            using var shown = Pixels(shownImage);

            Assert.True(expected.Bytes.AsSpan().SequenceEqual(shown.Bytes), "a waiting frame was lost");
        }
    }
}
