using System;
using System.IO;
using System.Runtime.InteropServices;
using SkiaSharp;

namespace YPool.Client.Drawing;

/// <summary>
/// <c>java.awt.Image</c> as the applet used it: an immutable ARGB (non-premultiplied) pixel array, made from a
/// <c>MemoryImageSource</c>-style producer or decoded from a file. <see cref="Pixels"/> is what a
/// <c>PixelGrabber</c> returns.
/// </summary>
public sealed class PixelImage : IDisposable
{
    private readonly int[] _pixels;
    private SKImage? _skia;

    private PixelImage(int width, int height, int[] pixels)
    {
        Width = width;
        Height = height;
        _pixels = pixels;
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>A copy of the pixels, row by row (<c>PixelGrabber.grabPixels</c>).</summary>
    public int[] Pixels => (int[])_pixels.Clone();

    /// <summary>The pixel at (x, y) as ARGB.</summary>
    public int GetPixel(int x, int y) => _pixels[y * Width + x];

    /// <summary><c>createImage(new MemoryImageSource(w, h, pixels, offset, scan))</c>.</summary>
    public static PixelImage FromPixels(int width, int height, int[] pixels, int offset = 0, int scan = -1)
    {
        if (scan < 0)
        {
            scan = width;
        }

        var copy = new int[width * height];

        for (var y = 0; y < height; y++)
        {
            Array.Copy(pixels, offset + y * scan, copy, y * width, width);
        }

        return new PixelImage(width, height, copy);
    }

    /// <summary>Decodes a GIF, PNG or JPEG; null if it isn't an image.</summary>
    public static PixelImage? Decode(byte[] data)
    {
        using var bitmap = SKBitmap.Decode(data);

        if (bitmap is null)
        {
            return null;
        }

        using var argb = bitmap.Copy(SKColorType.Bgra8888) ?? throw new InvalidDataException("cannot convert image");
        var pixels = new int[argb.Width * argb.Height];
        var info = new SKImageInfo(argb.Width, argb.Height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);

        try
        {
            using var source = argb.PeekPixels();
            source.ReadPixels(info, handle.AddrOfPinnedObject(), info.RowBytes, 0, 0);
        }
        finally
        {
            handle.Free();
        }

        return new PixelImage(argb.Width, argb.Height, pixels);
    }

    /// <summary>The Skia image (created once).</summary>
    public SKImage ToSkia()
    {
        if (_skia is not null)
        {
            return _skia;
        }

        // An int ARGB array is B,G,R,A in memory on little-endian machines (all .NET targets we run on).
        var info = new SKImageInfo(Width, Height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        var handle = GCHandle.Alloc(_pixels, GCHandleType.Pinned);

        try
        {
            using var pixmap = new SKPixmap(info, handle.AddrOfPinnedObject(), info.RowBytes);
            // Premultiplied once here: an unpremultiplied image is converted on every draw (about 8× slower).
            var premul = new SKImageInfo(Width, Height, SKColorType.Bgra8888, SKAlphaType.Premul);
            using var bitmap = new SKBitmap(premul);

            if (!pixmap.ReadPixels(bitmap.PeekPixels()))
            {
                throw new InvalidOperationException("cannot convert image");
            }

            bitmap.SetImmutable();
            _skia = SKImage.FromBitmap(bitmap) ?? throw new InvalidOperationException("cannot create image");
        }
        finally
        {
            handle.Free();
        }

        return _skia;
    }

    public void Dispose()
    {
        _skia?.Dispose();
        _skia = null;
    }
}
