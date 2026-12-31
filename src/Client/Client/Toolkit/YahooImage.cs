using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary>
/// A component that shows an image at its natural size, or stretched to its preferred
/// size. (The original's image observer, which repainted when an image finished loading, has no
/// counterpart: a <see cref="PixelImage"/> is always complete.)
/// </summary>
public class YahooImage : YahooComponent
{
    private PixelImage? _image;

    /// <summary>What it shows.</summary>
    public PixelImage? Image => _image;

    /// <summary>Repaint on every image update (only meaningful for loading images).</summary>
    private readonly bool _update;

    private readonly bool _stretch;

    public YahooImage(PixelImage image)
        : this(image, image.Width, image.Height, false)
    {
    }

    public YahooImage(PixelImage image, double proportion)
        : this(image, (int)(image.Width * proportion), (int)(image.Height * proportion), false, true)
    {
    }

    public YahooImage(PixelImage image, double proportion, bool update)
        : this(image, (int)(image.Width * proportion), (int)(image.Height * proportion), update, true)
    {
    }

    public YahooImage(PixelImage? image, int width, int height)
        : this(image, width, height, false, false)
    {
    }

    public YahooImage(PixelImage? image, int width, int height, bool stretch)
        : this(image, width, height, false, stretch)
    {
    }

    public YahooImage(PixelImage? image, int width, int height, bool update, bool stretch)
        : base(true, width, height)
    {
        _image = image;
        _update = update;
        _stretch = stretch;
    }

    /// <summary>Whether the original's image observer repainted on every update.</summary>
    public bool RepaintsOnUpdate => _update;

    public override void Paint(YahooGraphics g)
    {
        PaintBackground(g);

        if (_image is not null)
        {
            if (_stretch)
            {
                g.DrawImage(_image, 0, 0, PreferredWidth, PreferredHeight);
            }
            else
            {
                g.DrawImage(_image, 0, 0);
            }
        }
    }

    public virtual void SetImage(PixelImage? image)
    {
        _image = image;
        Invalidate();
    }
}
