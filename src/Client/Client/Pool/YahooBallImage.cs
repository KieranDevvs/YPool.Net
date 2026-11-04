using YPool.Client.Drawing;
using YPool.Client.Toolkit;

namespace YPool.Client.Pool;

/// <summary>Java <c>y.po.YahooBallImage</c>: a ball's shadow, drawn under its <see cref="BallSprite"/> while it is on the table.</summary>
public class YahooBallImage : YahooImage
{
    /// <summary>Java <c>ybi_a</c>.</summary>
    private readonly BallSprite _sprite;

    /// <summary>Java <c>ybi_c</c>.</summary>
    private readonly PixelImage _shadow;

    public YahooBallImage(BallSprite sprite)
        : base(null, 20, 21)
    {
        _sprite = sprite;
        _shadow = YahooPoolImageList.LoadImages().Shadow;
    }

    /// <summary>Java <c>dp</c>: puts the shadow at z-order 10 (under the balls).</summary>
    public void SetShadowLayer() => SetZOrder(10);

    public override void Paint(YahooGraphics g)
    {
        if (!_sprite.GetInSlot() && _sprite.Active)
        {
            g.DrawImage(_shadow, 0, 0);
        }
    }
}
