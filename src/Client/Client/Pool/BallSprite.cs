using System;
using YPool.Client.Awt;
using YPool.Client.Toolkit;
using YPool.Common.Pool;

namespace YPool.Client.Pool;

/// <summary>
/// Java <c>y.po.BallSprite</c>: a ball on the table: its coloured base, the highlight image that shows how it has
/// rolled (picked by <see cref="RollOffset"/>), its number while the ball to hit is shown, and, for the cue ball, the
/// blue spot. An overlay on the <see cref="PoolAimer"/>, with its <see cref="YahooBallImage"/> shadow under it.
/// </summary>
public class BallSprite : YahooImage
{
    /// <summary>The cue ball's spot.</summary>
    private static readonly JColor SpotColor = new(110, 156, 233);

    /// <summary>Java static <c>C</c>: pocketed balls are hidden (set from <see cref="IPoolAreaHandler.IsSmallWindows"/>).</summary>
    public static bool HideInSlot;

    /// <summary>Where <see cref="RollOffset"/> starts (Java <c>Math.random()</c>); a hook for tests.</summary>
    public static Func<double> Random = System.Random.Shared.NextDouble;

    /// <summary>Java <c>radius</c>, in pixels.</summary>
    public int Radius;

    /// <summary>Java <c>active</c>: painted.</summary>
    public bool Active;

    /// <summary>Java <c>poolBall</c>.</summary>
    public PoolBall Ball;

    /// <summary>Java <c>bs_d</c>: not a stripe.</summary>
    public bool Solid;

    /// <summary>Java <c>e</c>: the highlight's offset from the centre, which moves as the ball rolls.</summary>
    public YPoint RollOffset;

    /// <summary>Java <c>bs_f</c>: the highlight drawn last.</summary>
    private JImage? _highlight;

    /// <summary>Java <c>bs_g</c>: the coloured base.</summary>
    public JImage? BaseImage;

    /// <summary>Java <c>inSlot</c>.</summary>
    public bool InSlot;

    /// <summary>Java <c>k</c>: the cue ball's blue spot is on the visible side (flips when the spot rolls over).</summary>
    public bool SpotVisible;

    public bool IsWhite;
    public bool IsBlack;

    /// <summary>Java <c>image</c>.</summary>
    public JImage? WhiteImage;

    /// <summary>Java <c>bs_o</c>: the shadow.</summary>
    private readonly YahooComponent _shadow;

    /// <summary>Java <c>bs_p</c>: the number is shown.</summary>
    public bool NumberVisible;

    /// <summary>Java <c>color</c>: the colour name (<see cref="PoolLayout.Color"/>).</summary>
    public string Color;

    /// <summary>Java <c>bs_r</c>: the highlight moved since the ball was placed.</summary>
    public bool Rolled;

    // Java bs_s, bs_t, bs_u: scratch vectors.
    private readonly YVector _wrapOffset;
    private YVector _rollDelta;
    private readonly YVector _spinOffset;

    /// <summary>Java <c>bs_v</c> (unused).</summary>
    public string Text;

    /// <summary>Java <c>bs_x</c>: the highlights for this kind of ball (<see cref="YahooPoolImageList.SolidRoll"/> or <see cref="YahooPoolImageList.StripeRoll"/>).</summary>
    private readonly JImage?[] _rollImages;

    /// <summary>Java <c>bs_y</c>: the number.</summary>
    private readonly JImage? _numberImage;

    /// <summary>Java <c>bs_y</c>.</summary>
    public JImage? NumberImage => _numberImage;

    /// <summary>Java <c>bs_A</c>: pixels of offset per highlight step.</summary>
    private readonly int _rollStep;

    public BallSprite(PoolBall ball)
        : base(null, 20, 20)
    {
        Active = false;
        InSlot = false;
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
        Radius = (int)PoolMath.FixedToFloat(ball.Radius);

        SyncPosition();
        SetOverlay(true);
        SetTransparent(true);

        InSlot = ball.InSlot;
        Solid = !ball.IsStripe;

        var colorIndex = 0;

        for (var bitMask = ball.GetBitMask(); bitMask != 1;)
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

    /// <summary>Java <c>ae</c>: the z-order of the ball (20 normally, 40 while dragged); the shadow goes to 10.</summary>
    public void SetLayer(int z)
    {
        SetZOrder(z);
        ((YahooBallImage)_shadow).SetShadowLayer();
    }

    /// <summary>Java <c>be</c>: shows the number (9-ball: the ball to hit), the highlight moved aside.</summary>
    public void ShowNumber()
    {
        RollOffset.SetCoordinates(5F, 5F);
        NumberVisible = true;
    }

    public bool ContainsPoint(int x, int y)
    {
        var deltaX = GetLeft1() + Radius - x;
        var deltaY = GetTop1() + Radius - y;
        var distanceSquared = deltaX * deltaX + deltaY * deltaY;

        return distanceSquared < Radius * Radius;
    }

    /// <summary>Java <c>ee</c>: side spin turns the highlight.</summary>
    public void ApplySpin(Vel spin)
    {
        _spinOffset.SetCoordinates(RollOffset.X, RollOffset.Y);
        _spinOffset.Rotate(-1F * PoolMath.FixedToFloat(spin.Spin));
        RollOffset.SetCoordinates(_spinOffset.X, _spinOffset.Y);
    }

    public override bool OnMouseDown(JEvent e, int x, int y) => false;

    public override bool OnMouseDrag(JEvent e, int x, int y) => false;

    public override bool OnMouseMove(JEvent e, int x, int y) => false;

    public override bool OnMouseUp(JEvent e, int x, int y) => false;

    /// <summary>Java <c>fe</c>: the ball moved to (x, y) (16.16), rolling by <paramref name="roll"/> with <paramref name="spin"/>.</summary>
    public void MoveTo(int x, int y, YVector? roll, Vel? spin)
    {
        ExactX = PoolMath.FixedToFloat(x);
        ExactY = PoolMath.FixedToFloat(y);
        x = (int)ExactX;
        y = (int)ExactY;
        SetCenter(x, y);

        if (roll is not null && roll.Abs() != 0.0F)
        {
            Roll(roll);
            Rolled = true;
        }

        if (spin is not null && spin.AbsSpin > 0)
        {
            ApplySpin(spin);
            Rolled = true;
        }
    }

    public int GetIndex() => Ball.Index;

    public bool GetInSlot() => Ball.InSlot;

    public int GetLeft1() => Left;

    public int GetTop1() => Top;

    public bool IsMoving() => Ball.IsMoving();

    /// <summary>Java <c>Ld</c>: the ball was put back on the table at (x, y) (16.16).</summary>
    public void PlaceAt(int x, int y, YVector? roll, Vel? spin)
    {
        MoveTo(x, y, roll, spin);
        SetInSlot(false);
        SetActive(true);
    }

    /// <summary>Java <c>Od</c>: the highlight for <see cref="RollOffset"/> (offset steps clamped to a diamond of radius 5).</summary>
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
                    g.SetColor(JColor.White);
                    g.DrawLine(0, Radius, Radius * 2, Radius);
                }
            }
        }
    }

    /// <summary>Java <c>Pd</c>: the shadow.</summary>
    public YahooComponent GetShadow() => _shadow;

    /// <summary>Java <c>Sd</c>.</summary>
    public void HideNumber() => NumberVisible = false;

    public void SetActive(bool active)
    {
        if (InSlot && HideInSlot)
        {
            Active = false;
        }
        else
        {
            Active = active;
        }
    }

    public void SetCenter(int x, int y)
    {
        SetLocation(x - Radius, y - Radius);
        _shadow.SetLocation(x - Radius, y - Radius);
    }

    public void SetInSlot(bool inSlot) => InSlot = inSlot;

    /// <summary>Java <c>Td</c>: the ball fell into a pocket at (x, y) (16.16).</summary>
    public void DropInto(int x, int y)
    {
        ExactX = PoolMath.FixedToFloat(x);
        ExactY = PoolMath.FixedToFloat(y);
        x = (int)ExactX;
        y = (int)ExactY;
        SetCenter(x, y);
        SetActive(false);
        SetInSlot(true);
    }

    // ---- motion smoothing (not in Java): drawing between the last two engine steps ----

    /// <summary>The ball's centre from the latest engine position (before Java's truncation to pixels).</summary>
    public float ExactX { get; private set; }

    public float ExactY { get; private set; }

    private float _previousX, _previousY;       // the centre at the end of the previous engine step
    private float _trackedX, _trackedY; // the centre at the end of the step last tracked
    private long _moveStep = -1;        // the engine step that last moved the ball (-1: a jump, or never)
    private bool _tracked;              // an engine position has been tracked
    private bool _smoothed;             // drawn between steps (and not yet put back on its engine position)

    /// <summary>
    /// Records an engine position for smoothing: <paramref name="step"/> is the engine step that set it;
    /// <paramref name="jump"/> for positions that aren't motion (placed, pocketed).
    /// </summary>
    public void TrackStep(long step, bool jump)
    {
        if (jump || !_tracked)
        {
            _previousX = ExactX;
            _previousY = ExactY;
        }
        else
        {
            _previousX = _trackedX;
            _previousY = _trackedY;
        }

        _trackedX = ExactX;
        _trackedY = ExactY;
        _tracked = true;
        _moveStep = jump ? -1 : step;
    }

    /// <summary>The latest engine step moved this ball (and how far, in pixels).</summary>
    public float MovedInStep(long step) =>
        _moveStep == step ? MathF.Sqrt((ExactX - _previousX) * (ExactX - _previousX) + (ExactY - _previousY) * (ExactY - _previousY)) : 0;

    /// <summary>
    /// Places the ball <paramref name="alpha"/> (0–1) of the way from its previous engine position to its latest,
    /// if the latest engine step moved it; a ball drawn between steps that has since stopped goes back to its
    /// engine position (what Java draws). Other placements (ball in hand) are left alone.
    /// </summary>
    public void Smooth(long currentStep, float alpha)
    {
        if (_moveStep == currentStep && Active && alpha < 1)
        {
            var x = (int)(_previousX + (ExactX - _previousX) * alpha);
            var y = (int)(_previousY + (ExactY - _previousY) * alpha);

            if (x - Radius != Left || y - Radius != Top)
            {
                SetCenter(x, y);
            }

            _smoothed = true;
        }
        else if (_smoothed)
        {
            _smoothed = false;

            if (_moveStep >= 0)
            {
                SetCenter((int)ExactX, (int)ExactY);
            }
        }
    }

    /// <summary>Java <c>Wd</c>: back to the ball's position.</summary>
    public void SyncPosition() => SetCenter((int)PoolMath.FixedToFloat(Ball.X), (int)PoolMath.FixedToFloat(Ball.Y));

    /// <summary>Java <c>Xd</c>: the highlight rolls with the ball; past the edge it comes back on the other side.</summary>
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
