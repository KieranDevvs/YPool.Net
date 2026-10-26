using YPool.Client.Awt;

namespace YPool.Client.Toolkit;

/// <summary>
/// <c>y.utils.YahooImage</c>: a component that shows an image at its natural size, or stretched to its preferred
/// size. (Java's <c>ImageObserver.imageUpdate</c>, which repainted when an image finished loading, has no
/// counterpart: a <see cref="JImage"/> is always complete.)
/// </summary>
public class YahooImage : YahooComponent
{
    private JImage? _image;

    /// <summary>Java <c>update</c>: repaint on every image update (only meaningful for loading images).</summary>
    private readonly bool _update;

    private readonly bool _stretch;

    public YahooImage(JImage image)
        : this(image, image.Width, image.Height, false)
    {
    }

    public YahooImage(JImage image, double proportion)
        : this(image, (int)(image.Width * proportion), (int)(image.Height * proportion), false, true)
    {
    }

    public YahooImage(JImage image, double proportion, bool update)
        : this(image, (int)(image.Width * proportion), (int)(image.Height * proportion), update, true)
    {
    }

    public YahooImage(JImage? image, int width, int height)
        : this(image, width, height, false, false)
    {
    }

    public YahooImage(JImage? image, int width, int height, bool stretch)
        : this(image, width, height, false, stretch)
    {
    }

    public YahooImage(JImage? image, int width, int height, bool update, bool stretch)
        : base(true, width, height)
    {
        _image = image;
        _update = update;
        _stretch = stretch;
    }

    /// <summary>Whether the Java image observer repainted on every update.</summary>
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

    public virtual void SetImage(JImage? image)
    {
        _image = image;
        Invalidate();
    }
}
