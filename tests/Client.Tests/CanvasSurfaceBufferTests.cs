using System;
using SkiaSharp;
using Xunit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Tests;

/// <summary>The canvas's two copies of its secondary buffer, shown in turn (<see cref="Toolkit.CanvasSurface.TwoBuffers"/>).</summary>
public class CanvasSurfaceBufferTests
{
    private static SKBitmap Pixels(SKImage image)
    {
        var bitmap = new SKBitmap(new SKImageInfo(image.Width, image.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        image.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0);

        return bitmap;
    }

    /// <summary>Where two pictures differ (for the failure message).</summary>
    private static string Difference(SKBitmap expected, SKBitmap actual)
    {
        var (left, top, right, bottom, count) = (int.MaxValue, int.MaxValue, -1, -1, 0);

        for (var y = 0; y < expected.Height; y++)
        {
            for (var x = 0; x < expected.Width; x++)
            {
                if (expected.GetPixel(x, y) != actual.GetPixel(x, y))
                {
                    (left, top, right, bottom, count) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y), count + 1);
                }
            }
        }

        return $"in {count} pixels within ({left}, {top}) to ({right}, {bottom})";
    }

    /// <summary>
    /// Frame after frame of a cue turning (a little of the table changing each time), the copy shown, one then the
    /// other, is the secondary buffer exactly; and two more frames with nothing changing, one from each copy, are the
    /// same: neither missed a change the other was shown with.
    /// </summary>
    [Theory]
    [InlineData(1F, 6)]
    [InlineData(1F, 7)]
    [InlineData(2F, 7)]
    public void TakingTurnsNeitherBufferMissesAChange(float scale, int frames)
    {
        using var headless = new Headless(Toolkit.CanvasSurface.DefaultSettings with { Scale = scale });
        headless.Surface.AlternateBuffers = true;
        var table = new PoolTestTable(PoolTestTable.Props());
        headless.Container.Add(table.Area, 1, 1, 0, 0);
        headless.Show();
        table.Start();
        headless.Snapshot(1000).Dispose();
        var aimerX = table.Area.PoolAimer.GetWorldLeft(headless.Container);
        var aimerY = table.Area.PoolAimer.GetWorldTop(headless.Container);
        var ball = table.Pool.GetBall(0);
        var start = Math.Atan2(table.Area.CueSprite.Cue.Y, table.Area.CueSprite.Cue.X) - Math.PI / 2;

        (int, int) Round(double angle) => (aimerX + (int)(ball.FloatX + Math.Cos(angle) * 90), aimerY + (int)(ball.FloatY + Math.Sin(angle) * 90));

        var (x, y) = Round(start);
        headless.Touch(MouseEventKind.Down, x, y);

        for (var frame = 1; frame <= frames; frame++)
        {
            (x, y) = Round(start + frame * 0.15);
            headless.Touch(MouseEventKind.Drag, x, y);
            using var shown = headless.Snapshot(15);

            // What's shown is the secondary buffer exactly, whichever copy shows it.
            using var secondary = headless.Surface.SecondarySnapshot();
            using var secondaryPixels = Pixels(secondary);
            Assert.True(secondaryPixels.Bytes.AsSpan().SequenceEqual(shown.Bytes), $"frame {frame} differs from the buffer {Difference(secondaryPixels, shown)}");
        }

        headless.Touch(MouseEventKind.Up, x, y);
        headless.Surface.Paint()!.Dispose();

        // No time passes and nothing happens: only the buffers change.
        using var first = headless.Surface.Paint()!;
        using var second = headless.Surface.Paint()!;
        using var firstPixels = Pixels(first);
        using var secondPixels = Pixels(second);

        Assert.True(firstPixels.Bytes.AsSpan().SequenceEqual(secondPixels.Bytes), $"one buffer missed a change {Difference(firstPixels, secondPixels)}");
    }
}
