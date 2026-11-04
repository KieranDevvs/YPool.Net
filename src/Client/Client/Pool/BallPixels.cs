using System;
using YPool.Client.Drawing;

namespace YPool.Client.Pool;

/// <summary>Helpers shared by the producers.</summary>
internal static class BallPixels
{
    /// <summary>
    /// <c>new PixelGrabber(image, 0, 0, w, h, pixels, 0, w).grabPixels()</c>: the top-left w×h pixels; what lies
    /// outside the image stays as it was in <paramref name="pixels"/>.
    /// </summary>
    public static void Grab(PixelImage image, int width, int height, int[] pixels)
    {
        var copyWidth = Math.Min(width, image.Width);
        var copyHeight = Math.Min(height, image.Height);

        for (var y = 0; y < copyHeight; y++)
        {
            for (var x = 0; x < copyWidth; x++)
            {
                pixels[y * width + x] = image.GetPixel(x, y);
            }
        }
    }
}
