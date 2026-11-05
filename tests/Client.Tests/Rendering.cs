using System;
using System.Collections.Generic;
using System.IO;
using SkiaSharp;
using YPool.Client.Drawing;

namespace YPool.Client.Tests;

/// <summary>Renders into a CPU bitmap with the drawing layer, and compares bitmaps.</summary>
internal static class Rendering
{
    public static SKBitmap Render(int width, int height, Action<Graphics> draw, RenderSettings? settings = null)
    {
        settings ??= RenderSettings.Original;
        var deviceWidth = (int)MathF.Round(width * settings.Scale);
        var deviceHeight = (int)MathF.Round(height * settings.Scale);
        var bitmap = new SKBitmap(new SKImageInfo(deviceWidth, deviceHeight, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        using var graphics = new Graphics(canvas, settings, width, height);
        draw(graphics);
        canvas.Flush();

        return bitmap;
    }

    public static SKBitmap Load(string path)
    {
        using var decoded = SKBitmap.Decode(path) ?? throw new FileNotFoundException(path);
        return decoded.Copy(SKColorType.Bgra8888)!;
    }

    /// <summary>Pixels that differ, as (x, y) in <paramref name="area"/> (all of it by default).</summary>
    public static List<(int X, int Y)> Differences(SKBitmap expected, SKBitmap actual, SKRectI? area = null)
    {
        var bounds = area ?? new SKRectI(0, 0, Math.Min(expected.Width, actual.Width), Math.Min(expected.Height, actual.Height));
        var differences = new List<(int, int)>();

        for (var y = bounds.Top; y < bounds.Bottom; y++)
        {
            for (var x = bounds.Left; x < bounds.Right; x++)
            {
                if ((uint)expected.GetPixel(x, y) != (uint)actual.GetPixel(x, y))
                {
                    differences.Add((x, y));
                }
            }
        }

        return differences;
    }

    /// <summary>Distinct colours in a bitmap (a guard against comparing two blank images).</summary>
    public static int ColourCount(SKBitmap bitmap)
    {
        var set = new HashSet<uint>();

        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                set.Add((uint)bitmap.GetPixel(x, y));
            }
        }

        return set.Count;
    }

    /// <summary>Writes expected | actual | difference side by side, for looking at failures.</summary>
    public static string SaveComparison(SKBitmap expected, SKBitmap actual, string name)
    {
        var width = Math.Max(expected.Width, actual.Width);
        var height = Math.Max(expected.Height, actual.Height);
        using var sheet = new SKBitmap(width * 3, height);

        using (var canvas = new SKCanvas(sheet))
        {
            canvas.Clear(SKColors.Magenta);
            canvas.DrawBitmap(expected, 0, 0);
            canvas.DrawBitmap(actual, width, 0);
        }

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var inBoth = x < expected.Width && y < expected.Height && x < actual.Width && y < actual.Height;
                var same = inBoth && (uint)expected.GetPixel(x, y) == (uint)actual.GetPixel(x, y);
                sheet.SetPixel(2 * width + x, y, same ? new SKColor(255, 255, 255) : new SKColor(255, 0, 0));
            }
        }

        var dir = Path.Combine(AppContext.BaseDirectory, "comparisons");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"{name}.png");
        using var data = sheet.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());

        return path;
    }
}
