using YPool.Client.Drawing;
using YPool.Client.Toolkit;

namespace YPool.Client.Pool;

/// <summary>A ball's shadow, drawn under its <see cref="BallSprite"/> while it is on the table.</summary>
public class YahooBallImage : YahooImage
{
    private readonly BallSprite _sprite;

    private readonly PixelImage _shadow;

    public YahooBallImage(BallSprite sprite)
        : base(null, 20, 21)
    {
        _sprite = sprite;
        _shadow = YahooPoolImageList.LoadImages().Shadow;
    }

    /// <summary>Puts the shadow at z-order 10 (under the balls).</summary>
    public void SetShadowLayer() => SetZOrder(10);

    public override void Paint(YahooGraphics g)
    {
        if (!_sprite.GetInSlot() && _sprite.Active)
        {
            g.DrawImage(_shadow, 0, 0);
        }
    }
}
