using Xunit;
using YPool.Client.Pool;
using YPool.Client.Room;
using YPool.Client.Toolkit;

namespace YPool.Client.Tests;

/// <summary>
/// The bundled images (<see cref="ImageAssets"/>): they load exactly, and the radio button gives the pixels the
/// original's checkbox image had (grabbed from the original), transparent white included.
/// </summary>
public class ImageAssetsTests
{
    /// <summary>The original's 12x12 pixels for the radio button (<c>Toolkit/radio.png</c>).</summary>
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

    [Fact]
    public void TheRadioButtonLoadsToTheBaselinePixels()
    {
        var image = ImageAssets.Load("Toolkit/radio");

        Assert.Equal((12, 12), (image.Width, image.Height));
        Assert.Equal(ExpectedPixels, image.Pixels);
    }

    [Fact]
    public void EveryImageListLoads()
    {
        var pool = new YahooPoolImageList();
        var avatars = new AvatarImageList();

        Assert.Equal(YahooPoolImageList.Names.Length, pool.Image.Length);
        Assert.Equal(AvatarImageList.Count, avatars.Image.Length);
        Assert.All(avatars.Image, avatar => Assert.Equal((34, 23), (avatar.Width, avatar.Height)));
    }

    [Theory]
    [InlineData("Room/status-0")]
    [InlineData("Room/status-1")]
    [InlineData("Room/status-2")]
    [InlineData("Room/status-3")]
    [InlineData("Room/robot")]
    [InlineData("Room/voice")]
    [InlineData("Room/voice-button")]
    public void TheRoomImagesLoad(string name) => Assert.Contains(ImageAssets.Load(name).Pixels, pixel => pixel != 0);

    [Fact]
    public void AMissingImageIsAnError() => Assert.Throws<System.IO.FileNotFoundException>(() => ImageAssets.Load("Pool/no-such-image"));
}
