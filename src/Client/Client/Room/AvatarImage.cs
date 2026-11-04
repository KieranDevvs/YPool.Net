using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Room;

/// <summary>
/// Java <c>y.ycontrols.AvatarImage</c>: a player's large (180×180) avatar picture in the information frame, cropped
/// to its middle 101 columns with a black frame. Clicking it opens the avatar site.
/// </summary>
/// <remarks>
/// Java's image came from <c>getImage(url)</c> and drew whatever had loaded so far; here the image is null until
/// <see cref="ImageLoaded"/> is called (see <see cref="ClientPlatform.LoadImage"/>). As in Java, the preferred size
/// is the image's size when it was constructed (-1 × -1 for an image that has not loaded yet).
/// </remarks>
public class AvatarImage : YahooImage
{
    /// <summary>Java <c>ai_a</c>: the image (drawn 40 pixels to the left).</summary>
    private PixelImage? _image;

    /// <summary>Java <c>ai_b</c>.</summary>
    private readonly RoomApplet _applet;

    public AvatarImage(PixelImage? image, RoomApplet applet)
        : base(image, image?.Width ?? -1, image?.Height ?? -1)
    {
        _image = image;
        _applet = applet;
    }

    /// <summary>The image finished loading (Java: the image observer's update, which invalidates).</summary>
    public void ImageLoaded(PixelImage image)
    {
        _image = image;
        SetImage(image);
    }

    public override bool OnMouseDown(MouseEvent e)
    {
        int x = e.X, y = e.Y;

        ClientPlatform.OpenUrl?.Invoke($"http://{_applet.AvatarHost}/");

        return base.OnMouseDown(e);
    }

    public override void Paint(YahooGraphics g)
    {
        g.DrawImage(_image, -40, 0);
        g.SetColor(RgbColor.Black);
        g.DrawRectangle(0, 0, 100, 180);
        g.SetColor(GetBackColor());
        g.FillRectangle(-40, 0, 0, 180);
        g.FillRectangle(101, 0, 141, 180);
    }
}
