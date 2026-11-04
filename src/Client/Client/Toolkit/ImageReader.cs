using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary>
/// <c>y.utils.ImageReader</c>: decodes the small bitmaps the applet carried as string literals. Layout of the
/// string: height, width, palette size n, then n colours as two chars each (high and low 16 bits of ARGB; alpha 0
/// means transparent white), then the pixel indices as bit planes, 7 bits per char, one plane after another.
/// Scaled by <c>scaleNum / scaleDen</c>, where pixels that land on the same target are averaged.
/// </summary>
public static class ImageReader
{
    /// <summary>Java <c>getHeight</c>: the scaled height.</summary>
    public static int GetHeight(string data, int scaleNumerator, int scaleDen) => (data[0] * scaleNumerator + scaleDen - 1) / scaleDen;

    /// <summary>Java <c>getWidth</c>: the scaled width.</summary>
    public static int GetWidth(string data, int scaleNumerator, int scaleDen) => (data[1] * scaleNumerator + scaleDen - 1) / scaleDen;

    public static PixelImage GetImage(string data) => GetImage(data, false);

    /// <summary>Java <c>getImage(data, flag)</c>: <paramref name="twoThirds"/> scales by 2/3. <c>"X"</c> is a 1×1 placeholder.</summary>
    public static PixelImage GetImage(string data, bool twoThirds)
    {
        if (data == "X")
        {
            data = "\u0001\u0001\u0001øﳸ\0";
        }

        return GetImage(data, twoThirds ? 2 : 1, twoThirds ? 3 : 1);
    }

    public static PixelImage GetImage(string data, int scaleNumerator, int scaleDen)
    {
        var width = GetWidth(data, scaleNumerator, scaleDen);
        var height = GetHeight(data, scaleNumerator, scaleDen);

        return PixelImage.FromPixels(width, height, GetImagePixels(data, scaleNumerator, scaleDen), 0, width);
    }

    /// <summary>Java <c>getImagePixels</c>: the decoded ARGB pixels, row by row.</summary>
    public static int[] GetImagePixels(string data, int scaleNumerator, int scaleDen)
    {
        var offset = -1;
        var height = data[++offset];
        var width = data[++offset];
        var colors = data[++offset];
        var palette = new int[colors];

        for (var colorIndex = 0; colorIndex < colors; colorIndex++)
        {
            var high = data[++offset];
            var low = data[++offset];
            palette[colorIndex] = (high << 16) + low;

            if ((palette[colorIndex] & unchecked((int)0xff000000)) == 0)
            {
                palette[colorIndex] = 0xffffff;
            }
        }

        var bits = 1;

        for (var size = 2; size < palette.Length; size *= 2)
        {
            bits++;
        }

        var outWidth = (width * scaleNumerator + scaleDen - 1) / scaleDen;
        var outHeight = (height * scaleNumerator + scaleDen - 1) / scaleDen;
        var result = new int[outWidth * outHeight];
        offset++;

        for (var pixelIndex = 0; pixelIndex < width * height; pixelIndex++)
        {
            var x = pixelIndex % width;
            var y = pixelIndex / width;
            x = x * scaleNumerator / scaleDen;
            y = y * scaleNumerator / scaleDen;
            var charIndex = pixelIndex / 7;
            var mask = 1L << pixelIndex % 7;
            var index = 0;
            var bit = 1;

            for (var plane = 0; plane < bits; plane++)
            {
                if ((data[offset + plane * ((width * height + 6) / 7) + charIndex] & mask) != 0L)
                {
                    index += bit;
                }

                bit *= 2;
            }

            var at = x + y * outWidth;
            var old = result[at];
            var color = palette[index];

            if (old != 0)
            {
                result[at] = 0;

                for (var channel = 0; channel < 4; channel++)
                {
                    var average = ((old >> 8 * channel & 0xff) + (color >> 8 * channel & 0xff)) / 2;
                    result[at] |= average << 8 * channel;
                }
            }
            else
            {
                result[at] = color;
            }
        }

        return result;
    }
}
