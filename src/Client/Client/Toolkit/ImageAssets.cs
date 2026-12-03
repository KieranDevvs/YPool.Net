using System.IO;
using System.Runtime.InteropServices;
using SkiaSharp;
using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary>
/// The client's bundled images: PNG files under <c>Assets/Images</c>, embedded in the assembly. They are decoded
/// exactly as stored, colour and alpha not premultiplied, so a fully transparent pixel keeps its colour.
/// </summary>
public static class ImageAssets
{
    /// <summary>The image <paramref name="name"/>: its path under <c>Assets/Images</c> without the extension, e.g. <c>Pool/rb00</c>.</summary>
    public static PixelImage Load(string name)
    {
        var resource = $"YPool.Client.Assets.Images.{name.Replace('/', '.')}.png";
        using var stream = typeof(ImageAssets).Assembly.GetManifestResourceStream(resource)
            ?? throw new FileNotFoundException($"missing embedded image {resource}");
        using var codec = SKCodec.Create(stream) ?? throw new InvalidDataException($"bad image {resource}");
        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        var pixels = new int[info.Width * info.Height];
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);

        try
        {
            var result = codec.GetPixels(info, handle.AddrOfPinnedObject());

            if (result != SKCodecResult.Success)
            {
                throw new InvalidDataException($"cannot decode {resource}: {result}");
            }
        }
        finally
        {
            handle.Free();
        }

        return PixelImage.FromPixels(info.Width, info.Height, pixels);
    }
}
