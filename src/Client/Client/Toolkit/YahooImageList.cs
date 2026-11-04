using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary>A set of images decoded with <see cref="ImageReader"/>.</summary>
public class YahooImageList
{
    public PixelImage[] Image;

    public YahooImageList(string[] data)
    {
        Image = new PixelImage[data.Length];

        for (var i = 0; i < data.Length; i++)
        {
            Image[i] = ImageReader.GetImage(data[i]);
        }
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
