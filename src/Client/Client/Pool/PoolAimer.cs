using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Pool;

/// <summary>
/// The table itself: the cloth (a speckled background in the table colour), cushions and
/// pockets (tinted to the colour), the head string, the balls (<see cref="BallSprite"/> overlays), the called-pocket
/// arrow, and the aiming predictor (<see cref="ComputeAim"/>) that fills the <see cref="Aim"/>
/// overlay: the cue ball's path to the first ball it hits (or the rail), the ghost ball there, and the two
/// deflection lines. The mouse and the fingers on it go to the <see cref="TableHands"/>.
/// </summary>
public class PoolAimer : YahooControl, ITimerHandler
{
    private static readonly RgbColor DefaultTableColor = new(45, 109, 43);

    private static readonly RgbColor DefaultTableSurround = new(97, 143, 97);

    private readonly IPoolAreaHandler _table;
    private readonly TableHands _hands;

    /// <summary>The small layout's black bar (left end, right end, centre y).</summary>
    private readonly int _barLeft;
    private readonly int _barRight;
    private readonly int _barY;

    /// <summary>The longest and the shortest deflection line (16.16).</summary>
    private static readonly Fixed LongestPreview = Fixed.FromInt(50);
    private static readonly Fixed ShortestPreview = Fixed.FromInt(12);

    /// <summary>At this distance the deflection lines start to get shorter (16.16).</summary>
    private static readonly Fixed NearBall = Fixed.FromInt(40);

    /// <summary>The predicted shot's speed where it hits: 10 px a tick (16.16). Only where the balls go is drawn, not how fast.</summary>
    private const int ContactSpeed = 10 << 16;

    /// <summary>The called-pocket arrow.</summary>
    public readonly ArrowControl Arrow;

    /// <summary>The arrow is shown (and bobs).</summary>
    private bool _arrowShown;

    /// <summary>The arrow's bob phase.</summary>
    private int _arrowPhase;

    /// <summary>The arrow's position.</summary>
    private int _arrowY;
    private int _arrowX;

    /// <summary>The ball the predicted shot hits first, or -1.</summary>
    private int _index = Aiming.NoBall;

    /// <summary>The cloth colour.</summary>
    private RgbColor _clothColor;

    /// <summary>The head string's colour.</summary>
    private RgbColor _lineColor;

    /// <summary>The background around the table.</summary>
    private RgbColor _surroundColor;

    /// <summary>The small layout's bar colour.</summary>
    private RgbColor _barColor;

    /// <summary>The small layout.</summary>
    private readonly bool _smallWindows;

    public readonly Aim Aim;

    public CueSprite? CueSprite;

    // The cushion and pocket images as drawn (tinted), and the originals (base*).
    private PixelImage _cushionTop;
    private PixelImage _cushionBottom;
    private PixelImage _cushionLeft;
    private PixelImage _cushionRight;
    private PixelImage _pocketTopLeft;
    private PixelImage _pocketBottomLeft;
    private PixelImage _pocketTopMiddle;
    private PixelImage _pocketBottomMiddle;
    private PixelImage _pocketTopRight;
    private PixelImage _pocketBottomRight;
    private readonly PixelImage _baseCushionTop;
    private readonly PixelImage _baseCushionBottom;
    private readonly PixelImage _baseCushionLeft;
    private readonly PixelImage _baseCushionRight;
    private readonly PixelImage _basePocketTopLeft;
    private readonly PixelImage _basePocketBottomLeft;
    private readonly PixelImage _basePocketTopMiddle;
    private readonly PixelImage _basePocketBottomMiddle;
    private readonly PixelImage _basePocketTopRight;
    private readonly PixelImage _basePocketBottomRight;

    /// <summary>The speckled cloth.</summary>
    private PixelImage? _tableBackground;

    public PoolAimer(IPoolAreaHandler table, TableHands hands, bool smallWindows)
        : base(550, 300 + (smallWindows ? 30 : 0))
    {
        _arrowPhase = 0;
        _arrowY = 0;
        _arrowX = 0;

        _clothColor = DefaultTableColor;
        _lineColor = new RgbColor(99, 142, 38);
        _surroundColor = DefaultTableSurround;
        _barColor = new RgbColor(10, 10, 10);

        var images = YahooPoolImageList.LoadImages();
        _baseCushionTop = images.CushionTop;
        _baseCushionBottom = images.CushionBottom;
        _baseCushionLeft = images.CushionLeft;
        _baseCushionRight = images.CushionRight;
        _basePocketTopLeft = images.PocketTopLeft;
        _basePocketBottomLeft = images.PocketBottomLeft;
        _basePocketTopMiddle = images.PocketTopMiddle;
        _basePocketBottomMiddle = images.PocketBottomMiddle;
        _basePocketTopRight = images.PocketTopRight;
        _basePocketBottomRight = images.PocketBottomRight;

        _cushionTop = _baseCushionTop;
        _cushionBottom = _baseCushionBottom;
        _cushionLeft = _baseCushionLeft;
        _cushionRight = _baseCushionRight;
        _pocketTopLeft = _basePocketTopLeft;
        _pocketBottomLeft = _basePocketBottomLeft;
        _pocketTopMiddle = _basePocketTopMiddle;
        _pocketBottomMiddle = _basePocketBottomMiddle;
        _pocketTopRight = _basePocketTopRight;
        _pocketBottomRight = _basePocketBottomRight;

        _table = table;
        _hands = hands;

        Arrow = new ArrowControl(2, 10, 20);
        Arrow.SetForeColor(RgbColor.Red);
        Add(Arrow, 0, 0, true);
        Arrow.SetTransparent(true);

        _smallWindows = smallWindows;
        _barLeft = 50;
        _barRight = 470;
        _barY = 317;
        Aim = new Aim(550, 300);

        Add(Aim, 0, 0, true);
        RefreshTableArt(_clothColor);
        SetBackColor(_surroundColor);
        Invalidate();
    }

    public override bool OnMouseDown(MouseEvent e) => OnMouse(e);

    public override bool OnMouseDrag(MouseEvent e) => OnMouse(e);

    public override bool OnMouseUp(MouseEvent e) => OnMouse(e);

    public override bool OnMouseTakenAway(MouseEvent e) => OnMouse(e);

    private bool OnMouse(MouseEvent mouse) => _hands.OnTable(mouse, mouse.X, mouse.Y, hitsCue: false);

    public void ClearAim()
    {
        _index = Aiming.NoBall;
        Aim.Clear();
        Aim.Invalidate();
    }

    /// <summary>
    /// Predicts the shot of <paramref name="ball"/> struck by a cue with its tip at <paramref name="tip"/> (from the
    /// ball's centre, 16.16), by the same code as the game (<see cref="PoolEngine.Ahead"/>), and fills the <see cref="Aim"/>.
    /// </summary>
    public void ComputeAim(int ball, Vec tip)
    {
        Aim.Clear();
        ref readonly var table = ref _table.GetPool().Engine.Now;
        var start = table.Balls[ball].Place;
        var sight = _table.GetPool().Engine.Ahead(ball, tip);
        _index = sight.Ball;
        var cueLine = new YLine();
        var deflectionLine = new YLine();
        var targetLine = new YLine();
        YPoint marker;

        if (_index == Aiming.NoBall)
        {
            marker = GuideEnd(start, sight.End);
            cueLine.SetCoordinates(PointOf(start), marker);
        }
        else
        {
            var targetPlace = table.Balls[_index].Place;
            var sent = new Motion(Vectors.Scale(Vectors.Direction(Vectors.Back(tip)), ContactSpeed), default, 0, true);
            var (cueBall, targetBall) = Bounces.Pair(sent, default, Vectors.Less(targetPlace, sight.End), false, false, Fix.One);
            var length = LongestPreview - Fixed.Max(Fixed.FromRaw(Vectors.Length(Vectors.Less(targetPlace, start))) - NearBall, Fixed.Zero) / Fixed.FromInt(4);
            length = Fixed.Max(length, ShortestPreview);
            marker = PointOf(sight.End);
            cueLine.SetCoordinates(PointOf(start), marker);
            deflectionLine.SetCoordinates(marker, PointOf(Along(sight.End, cueBall.Velocity, length)));
            targetLine.SetCoordinates(PointOf(targetPlace), PointOf(Along(targetPlace, targetBall.Velocity, length)));
        }

        Aim.Add(cueLine, deflectionLine, targetLine, marker);
        Aim.Invalidate();
    }

    /// <summary>
    /// Where the line of a shot that hits no ball ends: where the ball meets something, on to the next whole pixel along the line, as
    /// the original drew it, unless that is very near.
    /// </summary>
    private static YPoint GuideEnd(Vec start, Vec end)
    {
        var line = Vectors.Less(end, start);
        var length = Fixed.FromRaw(Vectors.Length(line));

        return PointOf(length < Fixed.FromInt(6) ? end : Along(start, line, Fixed.FromInt(length.ToInt() + 1)));
    }

    /// <summary>The point <paramref name="length"/> from <paramref name="start"/> the way <paramref name="direction"/> goes.</summary>
    private static Vec Along(Vec start, Vec direction, Fixed length) => Vectors.Add(start, Vectors.Scale(Vectors.Direction(direction), length.Raw));

    private static YPoint PointOf(Vec place) => new(Fixed.FromRaw(place.X).ToFloat(), Fixed.FromRaw(place.Y).ToFloat());

    /// <summary>Takes off the balls of a state that another replaced.</summary>
    public void RemoveBalls(BallSprite[] sprites)
    {
        foreach (var sprite in sprites)
        {
            Children.Remove(sprite);
            Children.Remove(sprite.Shadow);
        }
    }

    /// <summary>Adds the balls and their shadows (as overlays), then puts the aim and the arrow back on top.</summary>
    public void AddBalls(BallSprite[] sprites)
    {
        foreach (var sprite in sprites)
        {
            Add(sprite, sprite.Left1, sprite.Top1, true);
            Add(sprite.Shadow, sprite.Left1, sprite.Top1, true);
            sprite.SetLayer(20);
        }

        // Keep the guide overlay above the balls so the old-style path preview stays visible.
        Children.Remove(Aim);
        Children.Remove(Arrow);
        Children.Add(Aim);
        Children.Add(Arrow);
    }

    /// <summary>The ball the predicted shot hits first, or -1.</summary>
    public int GetIndex() => _index;

    public AimMarkerStyle GhostStyle
    {
        get => Aim.MarkerStyle;
        set
        {
            Aim.MarkerStyle = value;
            Aim.Invalidate();
        }
    }

    /// <summary>Bobs the called-pocket arrow.</summary>
    public void HandleTimer(long elapsedMs)
    {
        if (_arrowShown)
        {
            if (_arrowPhase == 1)
            {
                Arrow.SetLocation(_arrowX, _arrowY);
            }
            else
            {
                Arrow.SetLocation(_arrowX, _arrowY - 10);
            }

            Arrow.Invalidate();
            _arrowPhase = 1 - _arrowPhase;
        }
    }

    /// <summary>Hides the called-pocket arrow.</summary>
    public void HideArrow()
    {
        _arrowShown = false;
        Arrow.SetVisible(false);
    }

    public override void Layout()
    {
        base.Layout();

        CueSprite?.UpdatePosition();
    }

    /// <summary>Shows the called-pocket arrow over <paramref name="pocket"/>.</summary>
    public void ShowArrow(int pocket)
    {
        _arrowY = Pockets.CentreY[pocket] - 20;
        _arrowX = Pockets.CentreX[pocket] - 5;
        Arrow.SetLocation(_arrowX, _arrowY);
        Arrow.SetVisible(true);
        _arrowShown = true;
    }

    public override void Paint(YahooGraphics g)
    {
        base.Paint(g);
        // The original drew the cushions as 1700 one-pixel image strips each paint (cheap for its blitter, not for Skia):
        // they are composed once into one image (identical pixels) until the table colour changes.
        g.DrawImage(TableArt(), -TableArtMargin, -TableArtMargin);
    }

    /// <summary>The composed static layer's margin (the cushions and pockets start at −1).</summary>
    private const int TableArtMargin = 8;

    private PixelImage? _tableArt;

    /// <summary><see cref="PaintTableArt"/> drawn at 1× into a transparent image (with a margin all round).</summary>
    private PixelImage TableArt()
    {
        if (_tableArt is not null)
        {
            return _tableArt;
        }

        var width = Width + 2 * TableArtMargin;
        var height = Height + 2 * TableArtMargin;
        var info = new SkiaSharp.SKImageInfo(width, height, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Premul);

        using (var surface = SkiaSharp.SKSurface.Create(info))
        {
            surface.Canvas.Clear(SkiaSharp.SKColors.Transparent);

            using (var graphics = new Graphics(surface.Canvas, new RenderSettings { Scale = 1 }, width, height))
            {
                PaintTableArt(new YahooGraphics { Graphics = graphics, Left = TableArtMargin, Top = TableArtMargin });
            }

            var pixels = new int[width * height];
            var read = new SkiaSharp.SKImageInfo(width, height, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Unpremul);
            var handle = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);

            try
            {
                surface.ReadPixels(read, handle.AddrOfPinnedObject(), read.RowBytes, 0, 0);
            }
            finally
            {
                handle.Free();
            }

            _tableArt = PixelImage.FromPixels(width, height, pixels);
        }

        return _tableArt;
    }

    /// <summary>What is painted after the base paint: the cloth, cushions, pockets, head string and (small windows) bars.</summary>
    private void PaintTableArt(YahooGraphics graphics)
    {
        if (_tableBackground is not null)
        {
            graphics.DrawImage(_tableBackground, 0, 0);
        }
        else
        {
            graphics.SetColor(_clothColor);
            graphics.FillRectangle(0, 0, 550, 300);
        }

        for (var x = 0; x < 550; x++)
        {
            graphics.DrawImage(_cushionTop, x, -1);
            graphics.DrawImage(_cushionBottom, x, 257);
        }

        for (var y = 0; y < 300; y++)
        {
            graphics.DrawImage(_cushionLeft, -1, y);
            graphics.DrawImage(_cushionRight, 509, y);
        }

        graphics.DrawImage(_pocketTopLeft, -1, -1);
        graphics.DrawImage(_pocketBottomLeft, -1, 241);
        graphics.DrawImage(_pocketTopMiddle, 239, -1);
        graphics.DrawImage(_pocketBottomMiddle, 239, 259);
        graphics.DrawImage(_pocketTopRight, 493, -1);
        graphics.DrawImage(_pocketBottomRight, 495, 241);
        graphics.SetColor(_lineColor);
        graphics.DrawLine(153, 36, 153, 262);

        if (_smallWindows)
        {
            graphics.SetColor(_barColor);
            graphics.FillOval(_barLeft - 10, _barY - 14, 25, 25);
            graphics.FillOval(_barRight - 10, _barY - 14, 25, 25);
            graphics.FillRectangle(_barLeft, _barY - 14, 420, 25);
        }
    }

    public override void Attach()
    {
        base.Attach();
        SetBackColor(_surroundColor);
    }

    /// <summary>Puts the cue over the table and everything beside it, and under any question that is open.</summary>
    /// <param name="cueSprite">The cue.</param>
    /// <param name="front">What the questions open over, which the table is somewhere on.</param>
    public void SetCueSprite(CueSprite cueSprite, YahooControl front)
    {
        CueSprite = cueSprite;
        front.Add(cueSprite, 1, 1, true);
        var question = front.Children.FindIndex(child => child is YahooCustomDialog);

        if (question >= 0 && question < front.Children.IndexOf(cueSprite))
        {
            front.Children.Remove(cueSprite);
            front.Children.Insert(question, cueSprite);
        }
    }

    /// <summary>Recolours the cloth, the cushions and pockets, the head string and the surround.</summary>
    public void SetTableColor(RgbColor? color)
    {
        if (color is null)
        {
            return;
        }

        var renderColor = AdjustClothColor(color);
        _clothColor = renderColor;
        _lineColor = SameColor(color, DefaultTableColor) ? new RgbColor(99, 142, 38) : RgbColor.Blend(renderColor, RgbColor.White, 0.08F);
        _surroundColor = SameColor(color, DefaultTableColor) ? DefaultTableSurround : RgbColor.Blend(renderColor, RgbColor.White, 0.22F);
        _barColor = new RgbColor(10, 10, 10);
        RefreshTableArt(renderColor);
        SetBackColor(_surroundColor);
        Invalidate();
    }

    /// <summary>The cloth colour as drawn (for tests).</summary>
    public RgbColor ClothColor => _clothColor;

    internal static RgbColor AdjustClothColor(RgbColor color)
    {
        if (SameColor(color, DefaultTableColor))
        {
            return color;
        }

        var hsb = RgbColor.RgbToHsb(color.RedChannel, color.GreenChannel, color.BlueChannel);
        var saturation = hsb[1];
        var brightness = hsb[2];
        brightness *= 0.6F + (1.0F - saturation) * 0.16F;

        if (brightness < 0.0F)
        {
            brightness = 0.0F;
        }

        if (brightness > 1.0F)
        {
            brightness = 1.0F;
        }

        var rgb = RgbColor.HsbToRgb(hsb[0], saturation, brightness);

        return new RgbColor(rgb & 0xffffff);
    }

    private void RefreshTableArt(RgbColor color)
    {
        _tableArt?.Dispose();
        _tableArt = null;
        _tableBackground = CreateTableBackground(color);

        if (SameColor(color, DefaultTableColor))
        {
            _cushionTop = _baseCushionTop;
            _cushionBottom = _baseCushionBottom;
            _cushionLeft = _baseCushionLeft;
            _cushionRight = _baseCushionRight;
            _pocketTopLeft = _basePocketTopLeft;
            _pocketBottomLeft = _basePocketBottomLeft;
            _pocketTopMiddle = _basePocketTopMiddle;
            _pocketBottomMiddle = _basePocketBottomMiddle;
            _pocketTopRight = _basePocketTopRight;
            _pocketBottomRight = _basePocketBottomRight;

            return;
        }

        _cushionTop = TintTableImage(_baseCushionTop, color);
        _cushionBottom = TintTableImage(_baseCushionBottom, color);
        _cushionLeft = TintTableImage(_baseCushionLeft, color);
        _cushionRight = TintTableImage(_baseCushionRight, color);
        _pocketTopLeft = TintTableImage(_basePocketTopLeft, color);
        _pocketBottomLeft = TintTableImage(_basePocketBottomLeft, color);
        _pocketTopMiddle = TintTableImage(_basePocketTopMiddle, color);
        _pocketBottomMiddle = TintTableImage(_basePocketBottomMiddle, color);
        _pocketTopRight = TintTableImage(_basePocketTopRight, color);
        _pocketBottomRight = TintTableImage(_basePocketBottomRight, color);
    }

    /// <summary>The cloth, 1 in 6 pixels a shade lighter or darker (seeded by the colour).</summary>
    public static PixelImage CreateTableBackground(RgbColor color)
    {
        var width = 550;
        var height = 300;
        var pixels = new int[width * height];
        var random = new Lcg48Random(color.Rgb ^ 0x51f15eL);
        var backgroundBase = DeriveBackgroundBaseColor(color);
        var baseRed = backgroundBase.RedChannel;
        var baseGreen = backgroundBase.GreenChannel;
        var baseBlue = backgroundBase.BlueChannel;

        for (var index = 0; index < pixels.Length; index++)
        {
            var delta = 0;

            if (random.NextInt(6) == 0)
            {
                delta = random.NextInt(3) - 1;
            }

            var red = ClampChannel(baseRed + delta);
            var green = ClampChannel(baseGreen + delta);
            var blue = ClampChannel(baseBlue + delta);
            pixels[index] = unchecked((int)0xff000000) | red << 16 | green << 8 | blue;
        }

        return PixelImage.FromPixels(width, height, pixels, 0, width);
    }

    private static RgbColor DeriveBackgroundBaseColor(RgbColor color)
    {
        if (SameColor(color, DefaultTableColor))
        {
            return color;
        }

        var source = RgbColor.RgbToHsb(DefaultTableColor.RedChannel, DefaultTableColor.GreenChannel, DefaultTableColor.BlueChannel);
        var target = RgbColor.RgbToHsb(color.RedChannel, color.GreenChannel, color.BlueChannel);
        var rgb = RecolorTablePixel(target, 0xff, source[1], source[2]);

        return new RgbColor(rgb & 0xffffff);
    }

    /// <summary>Recolours the green pixels of a cushion or pocket image.</summary>
    public static PixelImage TintTableImage(PixelImage image, RgbColor color)
    {
        var width = image.Width;
        var height = image.Height;
        var source = image.Pixels;

        if (width < 1 || height < 1)
        {
            return image;
        }

        var pixels = new int[source.Length];
        var hsb = new float[3];
        // The target colour is the same for every pixel: converted once, not twice per tinted pixel.
        var target = RgbColor.RgbToHsb(color.RedChannel, color.GreenChannel, color.BlueChannel);

        for (var index = 0; index < source.Length; index++)
        {
            var pixel = source[index];
            var alpha = (int)((uint)pixel >> 24);

            if (alpha == 0)
            {
                pixels[index] = pixel;
                continue;
            }

            var red = pixel >> 16 & 0xff;
            var green = pixel >> 8 & 0xff;
            var blue = pixel & 0xff;
            RgbColor.RgbToHsb(red, green, blue, hsb);

            if (ShouldTintTablePixel(red, green, blue, hsb[0], hsb[1], hsb[2]))
            {
                pixels[index] = RecolorTablePixel(target, alpha, hsb[1], hsb[2]);
            }
            else
            {
                pixels[index] = pixel;
            }
        }

        return PixelImage.FromPixels(width, height, pixels, 0, width);
    }

    private static bool ShouldTintTablePixel(int red, int green, int blue, float hue, float saturation, float brightness)
    {
        if (brightness < 0.015F || saturation < 0.08F)
        {
            return false;
        }

        if (green > red + 4 && green > blue + 2)
        {
            return true;
        }

        return hue >= 0.12F && hue <= 0.48F && green >= red - 6 && green >= blue - 10;
    }

    /// <summary>A source pixel (its saturation and brightness) recoloured towards <paramref name="target"/> (HSB).</summary>
    private static int RecolorTablePixel(float[] target, int alpha, float sourceSaturation, float sourceBrightness)
    {
        var hue = target[0];
        var saturation = target[1] * (0.6F + sourceSaturation * 0.4F);

        if (saturation > 1.0F)
        {
            saturation = 1.0F;
        }

        var brightness = sourceBrightness * (0.68F + target[2] * 0.26F);

        if (brightness > 1.0F)
        {
            brightness = 1.0F;
        }

        var rgb = RgbColor.HsbToRgb(hue, saturation, brightness);

        return alpha << 24 | rgb & 0xffffff;
    }

    private static int ClampChannel(int value)
    {
        if (value < 0)
        {
            return 0;
        }

        if (value > 255)
        {
            return 255;
        }

        return value;
    }

    private static bool SameColor(RgbColor? color, RgbColor? color1) =>
        color is not null && color1 is not null && color.RedChannel == color1.RedChannel && color.GreenChannel == color1.GreenChannel && color.BlueChannel == color1.BlueChannel;
}
