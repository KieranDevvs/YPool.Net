using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Common.Pool;

namespace YPool.Client.Pool;

/// <summary>
/// Java <c>y.po.YahooPoolImageList</c>: the pool table's built-in bitmaps (cushions, pockets, ball highlights,
/// numbers, the english ball, the ghost ball...), decoded once from string literals, plus the per-colour ball
/// bases made from the red ball by <see cref="BlackProducer"/> and <see cref="ColoredBallProducer"/>.
/// </summary>
public partial class YahooPoolImageList : YahooImageList
{
    /// <summary>Java <c>d</c>: for each of the 61 highlight images, its slot in <see cref="SolidRoll"/> /
    /// <see cref="StripeRoll"/> (<c>x * 10 + 50 + y</c> for the offset (x, y) the name encodes).</summary>
    public static readonly int[] RollSlots =
    [
        39, 38, 37, 36, 40, 41, 42, 43, 44, 29, 28, 27, 30, 31, 32, 33, 19, 18, 20, 21, 22, 9, 10, 11, 0,
        49, 48, 47, 46, 45, 50, 51, 52, 53, 54, 55, 59, 58, 57, 56, 60, 61, 62, 63, 64, 69, 68, 67, 70, 71, 72,
        73, 79, 78, 80, 81, 82, 89, 90, 91, 100,
    ];

    /// <summary>Java <c>imageList</c>.</summary>
    private static YahooPoolImageList? _imageList;

    /// <summary>Java <c>g</c> (<c>tcup</c>): the top cushion, one pixel wide (tiled).</summary>
    public PixelImage CushionTop = null!;

    /// <summary>Java <c>h</c> (<c>tcdown</c>): the bottom cushion.</summary>
    public PixelImage CushionBottom = null!;

    /// <summary>Java <c>i</c> (<c>tcleft</c>): the left cushion, one pixel high (tiled).</summary>
    public PixelImage CushionLeft = null!;

    /// <summary>Java <c>j</c> (<c>tcright</c>): the right cushion.</summary>
    public PixelImage CushionRight = null!;

    /// <summary>Java <c>k</c> (<c>tpupleft</c>): the top-left pocket.</summary>
    public PixelImage PocketTopLeft = null!;

    /// <summary>Java <c>l</c> (<c>tpdownleft</c>): the bottom-left pocket.</summary>
    public PixelImage PocketBottomLeft = null!;

    /// <summary>Java <c>m</c> (<c>tpupmiddle</c>): the top middle pocket.</summary>
    public PixelImage PocketTopMiddle = null!;

    /// <summary>Java <c>n</c> (<c>tpdownmiddle</c>): the bottom middle pocket.</summary>
    public PixelImage PocketBottomMiddle = null!;

    /// <summary>Java <c>o</c> (<c>tpupright</c>): the top-right pocket.</summary>
    public PixelImage PocketTopRight = null!;

    /// <summary>Java <c>p</c> (<c>tpdownright</c>): the bottom-right pocket.</summary>
    public PixelImage PocketBottomRight = null!;

    /// <summary>Java <c>q</c> (<c>fantom</c>): the ghost ball of the aimer.</summary>
    public PixelImage GhostBall = null!;

    /// <summary>Java <c>r</c> (<c>shadow</c>): a ball's shadow.</summary>
    public PixelImage Shadow = null!;

    /// <summary>Java <c>s</c> (<c>typerb</c>): the solids group icon.</summary>
    public PixelImage SolidsIcon = null!;

    /// <summary>Java <c>t</c> (<c>typerbs</c>): the stripes group icon.</summary>
    public PixelImage StripesIcon = null!;

    /// <summary>Java <c>u</c> (<c>english</c>): the big cue ball of the english control.</summary>
    public PixelImage EnglishBall = null!;

    /// <summary>Java <c>v</c> (<c>englishaimcenter</c>): the english control's centre mark.</summary>
    public PixelImage EnglishCenterMark = null!;

    /// <summary>Java <c>w</c> (<c>englishaim</c>): the english control's cue-tip mark.</summary>
    public PixelImage EnglishAimMark = null!;

    /// <summary>Java <c>whiteBall</c>.</summary>
    public PixelImage WhiteBall = null!;

    /// <summary>Java <c>y</c>: the highlight of a solid ball for each roll offset (101 slots, 61 used).</summary>
    public PixelImage?[] SolidRoll = null!;

    /// <summary>Java <c>z</c>: the same for striped balls.</summary>
    public PixelImage?[] StripeRoll = null!;

    /// <summary>Java <c>A</c>: the numbers 1–9 (index = number).</summary>
    public PixelImage?[] Numbers = null!;

    /// <summary>Java <c>B</c>: the base of a ball of each colour (index into <see cref="PoolLayout.Color"/>).</summary>
    public PixelImage[] BallBases = null!;

    /// <summary>Java <c>C</c> (<c>red</c>): the red ball every coloured base is made from.</summary>
    public PixelImage RedBall = null!;

    /// <summary>Java <c>loadImages</c> (synchronized in Java; the client is single-threaded).</summary>
    public static YahooPoolImageList LoadImages()
    {
        _imageList ??= new YahooPoolImageList();
        return _imageList;
    }

    public YahooPoolImageList()
        : base(Data)
    {
        Assign();
    }

    /// <summary>Java <c>kf</c>: runs <paramref name="producer"/> on <paramref name="image"/>.</summary>
    public PixelImage Produce(PixelImage image, IBallProducer producer)
    {
        producer.SetSource(image);
        var image1 = producer.Produce();

        return image1;
    }

    /// <summary>Java <c>mf</c>: names the decoded images and makes the ball bases.</summary>
    private void Assign()
    {
        CushionTop = Image[130];
        CushionBottom = Image[123];
        CushionLeft = Image[126];
        CushionRight = Image[127];

        PocketTopLeft = Image[129];
        PocketBottomLeft = Image[128];
        PocketTopMiddle = Image[131];
        PocketBottomMiddle = Image[124];
        PocketTopRight = Image[132];
        PocketBottomRight = Image[125];

        GhostBall = Image[137];
        Shadow = Image[133];
        SolidsIcon = Image[139];
        StripesIcon = Image[140];

        EnglishBall = Image[134];
        EnglishAimMark = Image[135];
        EnglishCenterMark = Image[136];

        WhiteBall = Image[122];
        RedBall = Image[138];

        StripeRoll = new PixelImage?[101];
        SolidRoll = new PixelImage?[101];
        Numbers = new PixelImage?[50];
        BallBases = new PixelImage[PoolLayout.Color.Length];

        for (var slot = 0; slot < RollSlots.Length; slot++)
        {
            SolidRoll[RollSlots[slot]] = Image[slot];
            StripeRoll[RollSlots[slot]] = Image[61 + slot];
        }

        for (var number = 1; number < 10; number++)
        {
            Numbers[number] = Image[140 + number];
        }

        var colorCount = PoolLayout.Color.Length;

        for (var colorIndex = 0; colorIndex < colorCount; colorIndex++)
        {
            var colorName = PoolLayout.Color[colorIndex];
            var hueDegrees = PoolLayout.Ta[colorIndex];
            var image = RedBall;

            if (colorName == "black")
            {
                var producer = new BlackProducer();
                image = Produce(RedBall, producer);
            }
            else if (colorName != "white" && colorName != "red")
            {
                var producer = new ColoredBallProducer(hueDegrees / 180F);
                image = Produce(RedBall, producer);
            }

            BallBases[colorIndex] = image;
        }
    }
}
