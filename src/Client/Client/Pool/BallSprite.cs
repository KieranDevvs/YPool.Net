using System;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Pool;

/// <summary>
/// A ball on the table: its coloured base, the highlight image that shows how it has
/// rolled (picked by <see cref="RollOffset"/>), its number while the ball to hit is shown, and, for the cue ball, the
/// blue spot. An overlay on the <see cref="PoolAimer"/>, with its <see cref="YahooBallImage"/> shadow under it.
/// </summary>
public class BallSprite : YahooImage
{
    /// <summary>The cue ball's spot.</summary>
    private static readonly RgbColor SpotColor = new(110, 156, 233);

    /// <summary>Pocketed balls are hidden (set from <see cref="IPoolAreaHandler.IsSmallWindows"/>).</summary>
    public static bool HideInSlot;

    /// <summary>Where <see cref="RollOffset"/> starts; a hook for tests.</summary>
    public static Func<double> Random = System.Random.Shared.NextDouble;

    /// <summary>The ball's radius, in pixels.</summary>
    public int Radius;

    /// <summary>The ball is painted (<see cref="Show"/>).</summary>
    public bool Active { get; private set; }

    public PoolBall Ball;

    /// <summary>Not a stripe.</summary>
    public bool Solid;

    /// <summary>The highlight's offset from the centre, which moves as the ball rolls.</summary>
    public YPoint RollOffset;

    /// <summary>The highlight drawn last.</summary>
    private PixelImage? _highlight;

    /// <summary>The coloured base.</summary>
    public PixelImage? BaseImage;

    /// <summary>The cue ball's blue spot is on the visible side (flips when the spot rolls over).</summary>
    public bool SpotVisible;

    public bool IsWhite;
    public bool IsBlack;

    public PixelImage? WhiteImage;

    /// <summary>The shadow.</summary>
    private readonly YahooComponent _shadow;

    /// <summary>The number is shown.</summary>
    public bool NumberVisible;

    /// <summary>The colour name (<see cref="PoolLayout.Color"/>).</summary>
    public string Color;

    /// <summary>The highlight moved since the ball was placed.</summary>
    public bool Rolled;

    // Scratch vectors.
    private readonly YVector _wrapOffset;
    private YVector _rollDelta;
    private readonly YVector _spinOffset;

    /// <summary>Unused.</summary>
    public string Text;

    /// <summary>The highlights for this kind of ball (<see cref="YahooPoolImageList.SolidRoll"/> or <see cref="YahooPoolImageList.StripeRoll"/>).</summary>
    private readonly PixelImage?[] _rollImages;

    /// <summary>The number.</summary>
    private readonly PixelImage? _numberImage;

    public PixelImage? NumberImage => _numberImage;

    /// <summary>Pixels of offset per highlight step.</summary>
    private readonly int _rollStep;

    public BallSprite(PoolBall ball)
        : base(null, 20, 20)
    {
        SpotVisible = true;
        IsWhite = false;
        IsBlack = false;
        NumberVisible = false;

        _wrapOffset = new YVector();
        _rollDelta = new YVector();
        _spinOffset = new YVector();
        Text = "";
        _rollStep = 2;

        Ball = ball;
        _shadow = new YahooBallImage(this);
        Radius = (int)ball.Radius.ToFloat();

        SetCenter((int)ball.X.ToFloat(), (int)ball.Y.ToFloat());
        SetOverlay(true);
        SetTransparent(true);

        Solid = !ball.IsStripe;

        var colorIndex = 0;

        for (var bitMask = ball.ColourBit; bitMask != 1;)
        {
            bitMask >>= 1;
            colorIndex++;
        }

        Color = PoolLayout.Color[colorIndex];

        if (Color == "white")
        {
            IsWhite = true;
            WhiteImage = YahooPoolImageList.LoadImages().WhiteBall;
        }
        else if (Color == "black")
        {
            IsBlack = true;
        }

        RollOffset = new YPoint((float)((Random() - 0.5D) * Radius), (float)((Random() - 0.5D) * Radius));

        if (Solid)
        {
            _rollImages = YahooPoolImageList.LoadImages().SolidRoll;
        }
        else
        {
            _rollImages = YahooPoolImageList.LoadImages().StripeRoll;
        }

        if (IsWhite)
        {
            _highlight = WhiteImage;
        }
        else
        {
            _highlight = _rollImages[RollIndex()];
            BaseImage = YahooPoolImageList.LoadImages().BallBases[colorIndex];
        }

        _shadow = new YahooBallImage(this);
        _numberImage = YahooPoolImageList.LoadImages().Numbers[Ball.Index];
    }

    /// <summary>The z-order of the ball (20 normally, 40 while dragged); the shadow goes to 10.</summary>
    public void SetLayer(int z)
    {
        SetZOrder(z);
        ((YahooBallImage)_shadow).SetShadowLayer();
    }

    /// <summary>Shows the number (9-ball: the ball to hit), the highlight moved aside.</summary>
    public void ShowNumber()
    {
        RollOffset.SetCoordinates(5F, 5F);
        NumberVisible = true;
    }

    /// <summary>The middle of the ball as it is drawn.</summary>
    public int CentreX => Left + Radius;

    public int CentreY => Top + Radius;

    /// <summary>The square of how far (x, y) is from the ball's middle, in pixels.</summary>
    public int DistanceSquared(int x, int y) => (CentreX - x) * (CentreX - x) + (CentreY - y) * (CentreY - y);

    /// <summary>Side spin turns the highlight.</summary>
    public void ApplySpin(Fixed spin)
    {
        _spinOffset.SetCoordinates(RollOffset.X, RollOffset.Y);
        _spinOffset.Rotate(-1F * spin.ToFloat());
        RollOffset.SetCoordinates(_spinOffset.X, _spinOffset.Y);
    }

    public override bool OnMouseDown(MouseEvent e) => false;

    public override bool OnMouseDrag(MouseEvent e) => false;

    public override bool OnMouseMove(MouseEvent e) => false;

    public override bool OnMouseUp(MouseEvent e) => false;

    /// <summary>The ball turned as it is drawn: it rolled by <paramref name="roll"/>, with <paramref name="spin"/>.</summary>
    public void Turn(YVector? roll, Fixed spin)
    {
        if (roll is not null && roll.Abs() != 0.0F)
        {
            Roll(roll);
            Rolled = true;
        }

        if (spin != Fixed.Zero)
        {
            ApplySpin(spin);
            Rolled = true;
        }
    }

    /// <summary>Draws the ball where <paramref name="ball"/> has it, or not at all. Potted balls are left out if <see cref="HideInSlot"/>.</summary>
    public void Show(DrawnBall ball)
    {
        var isShown = ball.Where == Whereabouts.OnTable || (ball.Where == Whereabouts.OnRail && !HideInSlot);

        if (isShown)
        {
            var x = (int)Fixed.FromRaw(ball.Centre.X).ToFloat();
            var y = (int)Fixed.FromRaw(ball.Centre.Y).ToFloat();

            if (x != CentreX || y != CentreY)
            {
                SetCenter(x, y);
            }
        }

        if (isShown != Active)
        {
            Active = isShown;
            Invalidate();
        }
    }

    public int Index => Ball.Index;

    public bool GetInSlot() => Ball.InSlot;

    public int Left1 => Left;

    public int Top1 => Top;

    public bool IsMoving => Ball.IsMoving;

    /// <summary>The highlight for <see cref="RollOffset"/> (offset steps clamped to a diamond of radius 5).</summary>
    public int RollIndex()
    {
        var stepX = (int)(RollOffset.X / _rollStep);
        var stepY = (int)(RollOffset.Y / _rollStep);

        if (Math.Abs(stepX) > 5 - Math.Abs(stepY))
        {
            if (stepX < 0)
            {
                stepX = Math.Abs(stepY) - 5;
            }
            else
            {
                stepX = 5 - Math.Abs(stepY);
            }
        }

        return stepX * 10 + 50 + stepY;
    }

    public override void Paint(YahooGraphics g)
    {
        if (Active)
        {
            base.Paint(g);

            if (!IsWhite)
            {
                var highlightIndex = RollIndex();
                _highlight = _rollImages[highlightIndex];
                g.DrawImage(BaseImage, 0, 0);
            }

            g.DrawImage(_highlight, 0, 0);

            if (NumberVisible && _numberImage is not null)
            {
                g.DrawImage(_numberImage, 5, 3);
            }

            if (IsWhite && SpotVisible)
            {
                g.SetColor(SpotColor);
                var rollDistance = RollOffset.Abs();

                if (rollDistance < Radius - 4)
                {
                    g.FillOval((int)(Radius + RollOffset.X - 2.0F), (int)(Radius + RollOffset.Y - 2.0F), 4, 4);
                }
                else if (rollDistance < Radius - 3)
                {
                    g.FillOval((int)(Radius + RollOffset.X - 2.0F), (int)(Radius + RollOffset.Y - 2.0F), 3, 3);
                }
                else if (rollDistance < Radius - 2)
                {
                    g.FillOval((int)(Radius + RollOffset.X) - 1, (int)(Radius + RollOffset.Y) - 1, 2, 2);
                }
                else
                {
                    g.FillOval((int)(Radius + RollOffset.X), (int)(Radius + RollOffset.Y), 1, 1);
                }

                if (!Solid)
                {
                    g.SetColor(RgbColor.White);
                    g.DrawLine(0, Radius, Radius * 2, Radius);
                }
            }
        }
    }

    /// <summary>The shadow.</summary>
    public YahooComponent Shadow => _shadow;

    public void HideNumber() => NumberVisible = false;

    public void SetCenter(int x, int y)
    {
        SetLocation(x - Radius, y - Radius);
        _shadow.SetLocation(x - Radius, y - Radius);
    }

    /// <summary>The highlight rolls with the ball; past the edge it comes back on the other side.</summary>
    public void Roll(YVector roll)
    {
        _rollDelta = roll.CopyTo(_rollDelta);
        var f1 = RollOffset.Angle(_rollDelta);
        var f2 = 1.0F - f1 / Radius * f1 / Radius;
        _rollDelta.Multiply(f2);
        RollOffset.Add(_rollDelta);
        var f3 = RollOffset.Abs() - Radius;

        if (f3 > 0.0F)
        {
            _wrapOffset.SetCoordinates(RollOffset.X, RollOffset.Y);
            _wrapOffset.Shorten(f3);
            _wrapOffset.Negate();
            _wrapOffset.Shorten(f3);
            RollOffset.SetCoordinates(_wrapOffset.X, _wrapOffset.Y);

            if (IsWhite)
            {
                SpotVisible = !SpotVisible;
            }
        }
    }
}
