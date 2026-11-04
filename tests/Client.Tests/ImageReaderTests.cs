using Xunit;
using YPool.Client.Toolkit;

namespace YPool.Client.Tests;

/// <summary>
/// <see cref="ImageReader"/> against the original's decoder: the radio-button image string from <c>YahooCheckBox</c>,
/// at 1x (pixels grabbed from the original checkbox's image) and at 2/3 scale (decoded by the original with a
/// scale of 2/3).
/// </summary>
public class ImageReaderTests
{
    /// <summary>The original's 12x12 pixels for <see cref="YahooCheckBox.RadioImageData"/>.</summary>
    private static readonly int[] ExpectedPixels =
    [
        unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFF7F7F7F), unchecked((int)0xFF7F7F7F), unchecked((int)0xFF7F7F7F), unchecked((int)0xFF7F7F7F),
        unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFF7F7F7F), unchecked((int)0xFF7F7F7F),
        unchecked((int)0xFF000000), unchecked((int)0xFF000000), unchecked((int)0xFF000000), unchecked((int)0xFF000000), unchecked((int)0xFF7F7F7F), unchecked((int)0xFF7F7F7F), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF),
        unchecked((int)0x00FFFFFF), unchecked((int)0xFF7F7F7F), unchecked((int)0xFF000000), unchecked((int)0xFF000000), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF),
        unchecked((int)0xFF000000), unchecked((int)0xFF000000), unchecked((int)0xFFFFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFF7F7F7F), unchecked((int)0xFF000000), unchecked((int)0x00FFFFFF),
        unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFFFFFFF), unchecked((int)0x00FFFFFF),
        unchecked((int)0xFF7F7F7F), unchecked((int)0xFF000000), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF),
        unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFFFFFFF), unchecked((int)0xFF7F7F7F), unchecked((int)0xFF000000), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF),
        unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFFFFFFF),
        unchecked((int)0xFF7F7F7F), unchecked((int)0xFF000000), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF),
        unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFFFFFFF), unchecked((int)0xFF7F7F7F), unchecked((int)0xFF000000), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF),
        unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFFFFFFF),
        unchecked((int)0x00FFFFFF), unchecked((int)0xFF7F7F7F), unchecked((int)0xFF000000), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF),
        unchecked((int)0x00FFFFFF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFFFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFF7F7F7F), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFDFDFDF),
        unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFFFFFFF), unchecked((int)0x00FFFFFF),
        unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFFFFFFFF), unchecked((int)0xFFFFFFFF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFDFDFDF),
        unchecked((int)0xFFFFFFFF), unchecked((int)0xFFFFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF),
        unchecked((int)0xFFFFFFFF), unchecked((int)0xFFFFFFFF), unchecked((int)0xFFFFFFFF), unchecked((int)0xFFFFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF),
    ];

    /// <summary>The original's 8x8 pixels for the same string scaled by 2/3.</summary>
    private static readonly int[] ExpectedPixelsTwoThirds =
    [
        unchecked((int)0x00FFFFFF), unchecked((int)0x7FBFBFBF), unchecked((int)0xDF4F4F4F), unchecked((int)0xFF3F3F3F), unchecked((int)0xFF1F1F1F), unchecked((int)0x7FBFBFBF), unchecked((int)0x3FDFDFDF), unchecked((int)0x00FFFFFF),
        unchecked((int)0x7FBFBFBF), unchecked((int)0xFF000000), unchecked((int)0x7F7F7F7F), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFF000000), unchecked((int)0xFF7F7F7F), unchecked((int)0x00FFFFFF),
        unchecked((int)0xDF4F4F4F), unchecked((int)0x7F7F7F7F), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xBFEBEBEB), unchecked((int)0x7FFFFFFF),
        unchecked((int)0xFF3F3F3F), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x7FEFEFEF), unchecked((int)0xFFFFFFFF),
        unchecked((int)0xFF2F2F2F), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x9FEBEBEB), unchecked((int)0xFFFFFFFF),
        unchecked((int)0x7FBFBFBF), unchecked((int)0xFF000000), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFFEFEFEF), unchecked((int)0x00FFFFFF),
        unchecked((int)0x1FEFEFEF), unchecked((int)0xFFEFEFEF), unchecked((int)0xDFEBEBEB), unchecked((int)0x7FEFEFEF), unchecked((int)0xBFE7E7E7), unchecked((int)0xFFEFEFEF), unchecked((int)0x7FFBFBFB), unchecked((int)0x00FFFFFF),
        unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x7FFFFFFF), unchecked((int)0xFFFFFFFF), unchecked((int)0xFFFFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF),
    ];

    [Fact]
    public void LiteralMatchesTheOriginalSource()
    {
        // The original literal, escape for escape (76 chars: size, 5 colours, 3 bit planes of 21 chars).
        Assert.Equal("\u000C\u000C\u0005\uFFFF\uFFFF\uFF00\u0000\uFF7F\u7F7F\u00FF\uFFFF\uFFDF\uDFDF\u000F~<n?{'\u007Fc\u007Fx\u001F~'\u007F\u000C\u000F\u0007p\u0007\u000F\u007F\u007FC\u001F\u000Fwg~S\u007Ft\u001F}g~\u001C\u000F\u0007p\u0007\u000F\u0000\u0000\u0000\u0000\u0000\u0000\u0008\u0000\u0004\u0000\u0001 \u0000\u0008\u0000a0`\u0003\u0000\u0000", YahooCheckBox.RadioImageData);
    }

    [Fact]
    public void DecodesCheckBoxImageLikeTheBaseline()
    {
        var image = ImageReader.GetImage(YahooCheckBox.RadioImageData);
        Assert.Equal((12, 12), (image.Width, image.Height));
        Assert.Equal(ExpectedPixels, image.Pixels);
    }

    [Fact]
    public void DecodesScaledImageLikeTheBaseline()
    {
        var imageData = YahooCheckBox.RadioImageData;
        Assert.Equal((8, 8), (ImageReader.GetWidth(imageData, 2, 3), ImageReader.GetHeight(imageData, 2, 3)));
        Assert.Equal(ExpectedPixelsTwoThirds, ImageReader.GetImagePixels(imageData, 2, 3));
        var image = ImageReader.GetImage(imageData, true);
        Assert.Equal((8, 8), (image.Width, image.Height));
    }

    [Fact]
    public void PlaceholderIsOneTransparentPixel()
    {
        var image = ImageReader.GetImage("X");
        Assert.Equal((1, 1), (image.Width, image.Height));
        Assert.Equal(0x00ffffff, image.GetPixel(0, 0));
    }
}
