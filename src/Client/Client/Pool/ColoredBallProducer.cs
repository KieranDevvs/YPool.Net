using YPool.Client.Drawing;

namespace YPool.Client.Pool;

/// <summary>A ball of another colour, from the red one, by rotating the hue of its opaque pixels.</summary>
public class ColoredBallProducer : IBallProducer
{
    /// <summary>The hue shift (in turns).</summary>
    private readonly float _hueShift;

    private PixelImage? _source;

    private readonly int[] _grabbed = new int[400];

    private float[] _hsb = new float[3];

    public ColoredBallProducer(float hueShift)
    {
        _hueShift = hueShift;
    }

    public PixelImage Produce()
    {
        var pixels = new int[400];
        BallPixels.Grab(_source!, 20, 20, _grabbed);

        for (var i = 0; i < 400; i++)
        {
            var pixel = _grabbed[i];
            var converted = pixel;
            var alpha = unchecked((int)0xff000000) & pixel;
            var red = (0xff0000 & pixel) >> 16;
            var green = (0xff00 & pixel) >> 8;
            var blue = 0xff & pixel;

            if (alpha != 0)
            {
                _hsb = RgbColor.RgbToHsb(red, green, blue, _hsb);
                _hsb[0] += _hueShift;
                converted = RgbColor.HsbToRgb(_hsb[0], _hsb[1], _hsb[2]);
            }

            pixels[i] = converted;
        }

        return PixelImage.FromPixels(20, 20, pixels, 0, 20);
    }

    public void SetSource(PixelImage image) => _source = image;
}
