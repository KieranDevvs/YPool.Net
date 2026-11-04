using YPool.Client.Drawing;

namespace YPool.Client.Pool;

/// <summary>Java <c>y.po.BallProducer</c>: makes a ball image from a source image.</summary>
public interface IBallProducer
{
    /// <summary>Java <c>Wm</c>: the produced image.</summary>
    PixelImage Produce();

    /// <summary>Java <c>Xm</c>: the source image.</summary>
    void SetSource(PixelImage image);
}
