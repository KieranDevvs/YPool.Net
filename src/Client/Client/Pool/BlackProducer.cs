using YPool.Client.Drawing;

namespace YPool.Client.Pool;

/// <summary>Java <c>y.po.BlackProducer</c>: the black ball, from the red one (a red channel above 70 takes the green value).</summary>
public class BlackProducer : IBallProducer
{
    /// <summary>Java <c>a</c>.</summary>
    private PixelImage? _source;

    /// <summary>Java <c>b</c>.</summary>
    private readonly int[] _grabbed = new int[400];

    public PixelImage Produce()
    {
        BallPixels.Grab(_source!, 20, 20, _grabbed);
        var pixels = new int[400];

        for (var i = 0; i < 20; i++)
        {
            for (var j = 0; j < 20; j++)
            {
                var pixel = _grabbed[i * 20 + j];
                var alpha = unchecked((int)0xff000000) & pixel;
                var red = (0xff0000 & pixel) >> 16;
                var green = (0xff00 & pixel) >> 8;
                var blue = 0xff & pixel;

                if (red > 70)
                {
                    red = green;
                }

                var converted = alpha | red << 16 | green << 8 | blue;
                pixels[i * 20 + j] = converted;
            }
        }

        return PixelImage.FromPixels(20, 20, pixels, 0, 20);
    }

    public void SetSource(PixelImage image) => _source = image;
}
