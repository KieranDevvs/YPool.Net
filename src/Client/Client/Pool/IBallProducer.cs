using YPool.Client.Drawing;

namespace YPool.Client.Pool;

/// <summary>Makes a ball image from a source image.</summary>
public interface IBallProducer
{
    /// <summary>The produced image.</summary>
    PixelImage Produce();

    /// <summary>The source image.</summary>
    void SetSource(PixelImage image);
}
