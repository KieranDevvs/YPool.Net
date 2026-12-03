using YPool.Client.Drawing;
using YPool.Client.Toolkit;

namespace YPool.Client.Pool;

/// <summary>
/// An image (a player's group, or the ball to hit) with an optional second image drawn
/// over it (the ball's number).
/// </summary>
public class BallImage : YahooImage
{
    private PixelImage? _overlayImage;

    private int _overlayX;
    private int _overlayY;

    /// <summary>Passes a null image to the base constructor, which dereferences the image and throws (kept; unused).</summary>
    public BallImage()
        : base(null!)
    {
    }

    public BallImage(PixelImage? image, int width, int height)
        : base(image, width, height)
    {
    }

    public override void Paint(YahooGraphics g)
    {
        base.Paint(g);

        if (_overlayImage is not null)
        {
            g.DrawImage(_overlayImage, _overlayX, _overlayY);
        }
    }

    public override void SetImage(PixelImage? image)
    {
        _overlayImage = null;
        base.SetImage(image);
    }

    /// <summary>Draws <paramref name="image"/> at (x, y) over the image.</summary>
    public void SetOverlayImage(PixelImage? image, int x, int y)
    {
        _overlayImage = image;
        _overlayX = x;
        _overlayY = y;
        Invalidate();
    }
}
