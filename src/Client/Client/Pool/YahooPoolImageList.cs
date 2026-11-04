using System.Linq;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Common.Pool;

namespace YPool.Client.Pool;

/// <summary>
/// The pool table's built-in bitmaps (cushions, pockets, ball highlights,
/// numbers, the english ball, the ghost ball...), loaded once from <c>Assets/Images/Pool</c>, plus the per-colour ball
/// bases made from the red ball by <see cref="BlackProducer"/> and <see cref="ColoredBallProducer"/>.
/// </summary>
public class YahooPoolImageList : YahooImageList
{
    /// <summary>The images, by index: <c>Assets/Images/Pool/&lt;name&gt;.png</c>.</summary>
    public static readonly string[] Names =
    [
        "rb-1-1", "rb-1-2", "rb-1-3", "rb-1-4", "rb-10", "rb-11", "rb-12", "rb-13",
        "rb-14", "rb-2-1", "rb-2-2", "rb-2-3", "rb-20", "rb-21", "rb-22", "rb-23",
        "rb-3-1", "rb-3-2", "rb-30", "rb-31", "rb-32", "rb-4-1", "rb-40", "rb-41",
        "rb-50", "rb0-1", "rb0-2", "rb0-3", "rb0-4", "rb0-5", "rb00", "rb01",
        "rb02", "rb03", "rb04", "rb05", "rb1-1", "rb1-2", "rb1-3", "rb1-4",
        "rb10", "rb11", "rb12", "rb13", "rb14", "rb2-1", "rb2-2", "rb2-3",
        "rb20", "rb21", "rb22", "rb23", "rb3-1", "rb3-2", "rb30", "rb31",
        "rb32", "rb4-1", "rb40", "rb41", "rb50", "rbs-1-1", "rbs-1-2", "rbs-1-3",
        "rbs-1-4", "rbs-10", "rbs-11", "rbs-12", "rbs-13", "rbs-14", "rbs-2-1", "rbs-2-2",
        "rbs-2-3", "rbs-20", "rbs-21", "rbs-22", "rbs-23", "rbs-3-1", "rbs-3-2", "rbs-30",
        "rbs-31", "rbs-32", "rbs-4-1", "rbs-40", "rbs-41", "rbs-50", "rbs0-1", "rbs0-2",
        "rbs0-3", "rbs0-4", "rbs0-5", "rbs00", "rbs01", "rbs02", "rbs03", "rbs04",
        "rbs05", "rbs1-1", "rbs1-2", "rbs1-3", "rbs1-4", "rbs10", "rbs11", "rbs12",
        "rbs13", "rbs14", "rbs2-1", "rbs2-2", "rbs2-3", "rbs20", "rbs21", "rbs22",
        "rbs23", "rbs3-1", "rbs3-2", "rbs30", "rbs31", "rbs32", "rbs4-1", "rbs40",
        "rbs41", "rbs50", "whiteball", "tcdown", "tpdownmiddle", "tpdownright", "tcleft", "tcright",
        "tpdownleft", "tpupleft", "tcup", "tpupmiddle", "tpupright", "shadow", "english", "englishaim",
        "englishaimcenter", "fantom", "red", "typerb", "typerbs", "n1", "n2", "n3",
        "n4", "n5", "n6", "n7", "n8", "n9",
    ];

    /// <summary>For each of the 61 highlight images, its slot in <see cref="SolidRoll"/> /
    /// <see cref="StripeRoll"/> (<c>x * 10 + 50 + y</c> for the offset (x, y) the name encodes).</summary>
    public static readonly int[] RollSlots =
    [
        39, 38, 37, 36, 40, 41, 42, 43, 44, 29, 28, 27, 30, 31, 32, 33, 19, 18, 20, 21, 22, 9, 10, 11, 0,
        49, 48, 47, 46, 45, 50, 51, 52, 53, 54, 55, 59, 58, 57, 56, 60, 61, 62, 63, 64, 69, 68, 67, 70, 71, 72,
        73, 79, 78, 80, 81, 82, 89, 90, 91, 100,
    ];

    private static YahooPoolImageList? _imageList;

    /// <summary>The top cushion, one pixel wide (tiled).</summary>
    public PixelImage CushionTop = null!;

    /// <summary>The bottom cushion.</summary>
    public PixelImage CushionBottom = null!;

    /// <summary>The left cushion, one pixel high (tiled).</summary>
    public PixelImage CushionLeft = null!;

    /// <summary>The right cushion.</summary>
    public PixelImage CushionRight = null!;

    /// <summary>The top-left pocket.</summary>
    public PixelImage PocketTopLeft = null!;

    /// <summary>The bottom-left pocket.</summary>
    public PixelImage PocketBottomLeft = null!;

    /// <summary>The top middle pocket.</summary>
    public PixelImage PocketTopMiddle = null!;

    /// <summary>The bottom middle pocket.</summary>
    public PixelImage PocketBottomMiddle = null!;

    /// <summary>The top-right pocket.</summary>
    public PixelImage PocketTopRight = null!;

    /// <summary>The bottom-right pocket.</summary>
    public PixelImage PocketBottomRight = null!;

    /// <summary>The ghost ball of the aimer.</summary>
    public PixelImage GhostBall = null!;

    /// <summary>A ball's shadow.</summary>
    public PixelImage Shadow = null!;

    /// <summary>The solids group icon.</summary>
    public PixelImage SolidsIcon = null!;

    /// <summary>The stripes group icon.</summary>
    public PixelImage StripesIcon = null!;

    /// <summary>The big cue ball of the english control.</summary>
    public PixelImage EnglishBall = null!;

    /// <summary>The english control's centre mark.</summary>
    public PixelImage EnglishCenterMark = null!;

    /// <summary>The english control's cue-tip mark.</summary>
    public PixelImage EnglishAimMark = null!;

    public PixelImage WhiteBall = null!;

    /// <summary>The highlight of a solid ball for each roll offset (101 slots, 61 used).</summary>
    public PixelImage?[] SolidRoll = null!;

    /// <summary>The same for striped balls.</summary>
    public PixelImage?[] StripeRoll = null!;

    /// <summary>The numbers 1–9 (index = number).</summary>
    public PixelImage?[] Numbers = null!;

    /// <summary>The base of a ball of each colour (index into <see cref="PoolLayout.Color"/>).</summary>
    public PixelImage[] BallBases = null!;

    /// <summary>The red ball every coloured base is made from.</summary>
    public PixelImage RedBall = null!;

    /// <summary>The shared image list, made on first use (not synchronized: the client is single-threaded).</summary>
    public static YahooPoolImageList LoadImages()
    {
        _imageList ??= new YahooPoolImageList();
        return _imageList;
    }

    public YahooPoolImageList()
        : base(Names.Select(name => $"Pool/{name}"))
    {
        Assign();
    }

    /// <summary>Runs <paramref name="producer"/> on <paramref name="image"/>.</summary>
    public PixelImage Produce(PixelImage image, IBallProducer producer)
    {
        producer.SetSource(image);
        var image1 = producer.Produce();

        return image1;
    }

    /// <summary>Names the decoded images and makes the ball bases.</summary>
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
