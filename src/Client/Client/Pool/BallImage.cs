using YPool.Client.Drawing;
using YPool.Client.Toolkit;

namespace YPool.Client.Pool;

/// <summary>
/// Java <c>y.po.BallImage</c>: an image (a player's group, or the ball to hit) with an optional second image drawn
/// over it (the ball's number).
/// </summary>
public class BallImage : YahooImage
{
    /// <summary>Java <c>bi_a</c>.</summary>
    private PixelImage? _overlayImage;

    /// <summary>Java <c>bi_b</c> / <c>bi_c</c>.</summary>
    private int _overlayX;
    private int _overlayY;

    /// <summary>Java <c>BallImage()</c>: calls <c>super(null)</c>, which dereferences the image and throws (kept; unused).</summary>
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

    /// <summary>Java <c>xl</c>: draws <paramref name="image"/> at (x, y) over the image.</summary>
    public void SetOverlayImage(PixelImage? image, int x, int y)
    {
        _overlayImage = image;
        _overlayX = x;
        _overlayY = y;
        Invalidate();
    }
}
