using System.Collections.Generic;
using System.Linq;
using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary>A set of bundled images (<see cref="ImageAssets"/>), by index.</summary>
public class YahooImageList
{
    public PixelImage[] Image;

    /// <param name="names">The images' names under <c>Assets/Images</c>, e.g. <c>Pool/rb00</c>.</param>
    public YahooImageList(IEnumerable<string> names)
    {
        Image = [.. names.Select(ImageAssets.Load)];
    }

    /// <summary>Releases the images' rendered copies (they are recreated when drawn again).</summary>
    public void Flush()
    {
        foreach (var element in Image)
        {
            element.Dispose();
        }
    }
}
