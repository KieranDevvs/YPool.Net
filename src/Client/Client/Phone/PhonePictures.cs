using System;
using System.Runtime.CompilerServices;
using SkiaSharp;
using YPool.Client.Drawing;

namespace YPool.Client.Phone;

/// <summary>The client's pictures as a page shows them: each is made once.</summary>
internal static class PhonePictures
{
    private static readonly ConditionalWeakTable<PixelImage, string> Made = [];

    public static string? AddressOf(PixelImage? image) => image is null ? null : Made.GetValue(image, Make);

    private static string Make(PixelImage image)
    {
        using var data = image.ToSkia().Encode(SKEncodedImageFormat.Png, 100);

        return $"data:image/png;base64,{Convert.ToBase64String(data.Span)}";
    }
}
