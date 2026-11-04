using Xunit;
using YPool.Client.Pool;
using YPool.Client.Room;
using YPool.Client.Toolkit;

namespace YPool.Client.Tests;

/// <summary>The bundled images (<see cref="ImageAssets"/>): they load.</summary>
public class ImageAssetsTests
{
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
