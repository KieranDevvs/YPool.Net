using System;
using System.Collections.Generic;
using YPool.Client.Awt;
using YPool.Client.Toolkit;
using YPool.Common.Java;
using YPool.Common.Pool;

namespace YPool.Client.Pool;

/// <summary>
/// Java <c>y.po.PoolAimer</c>: the table itself: the cloth (a speckled background in the table colour), cushions and
/// pockets (tinted to the colour), the head string, the balls (<see cref="BallSprite"/> overlays), the called-pocket
/// arrow, and the aiming predictor (<see cref="ComputeAim(PoolBall, YVector)"/>) that fills the <see cref="Aim"/>
/// overlay: the cue ball's path to the first ball it hits (or the rail), the ghost ball there, and the two
/// deflection lines. Mouse events go up to the <see cref="PoolArea"/> in this control's coordinates.
/// </summary>
public class PoolAimer : YahooControl, ITimerHandler
{
    /// <summary>Java <c>DEFAULT_TABLE_COLOR</c>.</summary>
    private static readonly JColor DefaultTableColor = new(45, 109, 43);

    /// <summary>Java <c>DEFAULT_TABLE_SURROUND</c>.</summary>
    private static readonly JColor DefaultTableSurround = new(97, 143, 97);

    /// <summary>Java <c>cloneBall</c>: a copy of <paramref name="ball"/> for the predictor (no handler).</summary>
    public static PoolBall CloneBall(PoolBall ball)
    {
        var poolBall = new PoolBall();

        poolBall.SetCoordinates(ball.X, ball.Y);
        poolBall.Index = ball.Index;
        poolBall.Radius = ball.Radius;
        poolBall.X0 = ball.X0;
        poolBall.Y0 = ball.Y0;
        poolBall.Pool = ball.Pool;
        poolBall.PocketIndex = ball.PocketIndex;

        poolBall.Velocity.SetFrom(ball.Velocity);
        poolBall.Roll.SetFrom(ball.Roll);
        poolBall.SpinState.SetFrom(ball.SpinState);
        poolBall.SpinState.SetSpin(ball.SpinState.AbsSpin);

        poolBall.Sliding = ball.Sliding;
        poolBall.NearCushion = ball.NearCushion;
        poolBall.OpeningBreak = ball.OpeningBreak;
        poolBall.BallCollided = ball.BallCollided;

        // Java poolBall.setPreviewMode(true): empty in Java.
        return poolBall;
    }

    /// <summary>Java <c>table</c>.</summary>
    private readonly IPoolAreaHandler _table;

    /// <summary>Java <c>aimBallInitPoint</c> (property <c>AIM_BALL_INIT_POINT</c>; unused).</summary>
    public object? AimBallInitialPoint;

    /// <summary>Java <c>playAreaBalls</c>: where ball centres can be (16.16).</summary>
    private readonly YRectangle _playAreaBalls;

    /// <summary>Java <c>playAreaAim</c> / <c>playArea</c> (unused).</summary>
    public YRectangle? PlayAreaAim;
    public YRectangle? PlayArea;

    /// <summary>Java <c>pa_o</c> / <c>pa_p</c> / <c>pa_q</c>: the small layout's black bar (left end, right end, centre y).</summary>
    private readonly int _barLeft;
    private readonly int _barRight;
    private readonly int _barY;

    /// <summary>Java <c>pa_r</c>: the longest deflection line (16.16).</summary>
    private readonly int _previewLength;

    /// <summary>Java <c>arrow</c>: the called-pocket arrow.</summary>
    public readonly ArrowControl Arrow;

    /// <summary>Java <c>arrowChanged</c>: the arrow is shown (and bobs).</summary>
    private bool _arrowShown;

    /// <summary>Java <c>pa_v</c>: the arrow's bob phase.</summary>
    private int _arrowPhase;

    /// <summary>Java <c>pa_w</c> / <c>pa_x</c>: the arrow's position.</summary>
    private int _arrowY;
    private int _arrowX;

    /// <summary>Java <c>ballColided</c>: the predicted shot hits a ball.</summary>
    private bool _ballCollided;

    /// <summary>Java <c>firstColl</c>: where the cue ball's centre is at the first contact (16.16).</summary>
    private readonly YIPoint _firstContact;

    /// <summary>Java <c>index</c>: the ball hit first.</summary>
    private int _index;

    /// <summary>Java <c>pa_C</c>: the cloth colour.</summary>
    private JColor _clothColor;

    /// <summary>Java <c>pa_D</c>: the head string's colour.</summary>
    private JColor _lineColor;

    /// <summary>Java <c>pa_S</c>: the background around the table.</summary>
    private JColor _surroundColor;

    /// <summary>Java <c>pa_T</c>: the small layout's bar colour.</summary>
    private JColor _barColor;

    /// <summary>Java <c>pa_F</c>: the small layout.</summary>
    private readonly bool _smallWindows;

    /// <summary>Java <c>aim</c>.</summary>
    public readonly Aim Aim;

    /// <summary>Java <c>cueSprite</c>.</summary>
    public CueSprite? CueSprite;

    // Java pa_I..pa_Q, R: the cushion and pocket images as drawn (tinted), and the originals (base*).
    private JImage _cushionTop;
    private JImage _cushionBottom;
    private JImage _cushionLeft;
    private JImage _cushionRight;
    private JImage _pocketTopLeft;
    private JImage _pocketBottomLeft;
    private JImage _pocketTopMiddle;
    private JImage _pocketBottomMiddle;
    private JImage _pocketTopRight;
    private JImage _pocketBottomRight;
    private readonly JImage _baseCushionTop;
    private readonly JImage _baseCushionBottom;
    private readonly JImage _baseCushionLeft;
    private readonly JImage _baseCushionRight;
    private readonly JImage _basePocketTopLeft;
    private readonly JImage _basePocketBottomLeft;
    private readonly JImage _basePocketTopMiddle;
    private readonly JImage _basePocketBottomMiddle;
    private readonly JImage _basePocketTopRight;
    private readonly JImage _basePocketBottomRight;

    /// <summary>Java <c>tableBackground</c>: the speckled cloth.</summary>
    private JImage? _tableBackground;

    /// <summary>Java <c>firstColl1</c>.</summary>
    private readonly YIPoint _firstContactResult;

    /// <summary>Java <c>colBalls</c> (only cleared).</summary>
    private readonly List<PoolBall> _collidedBalls;

    /// <summary>Java <c>maxAimCount</c> (unused).</summary>
    public int MaxAimCount = 3;

    public PoolAimer(IPoolAreaHandler table, bool smallWindows)
        : base(550, 300 + (smallWindows ? 30 : 0))
    {
        _collidedBalls = [];
        _arrowPhase = 0;
        _arrowY = 0;
        _arrowX = 0;
        _ballCollided = false;
        _firstContact = new YIPoint(0, 0);
        _index = 0;

        _clothColor = DefaultTableColor;
        _lineColor = new JColor(99, 142, 38);
        _surroundColor = DefaultTableSurround;
        _barColor = new JColor(10, 10, 10);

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

        _firstContactResult = new YIPoint();
        _table = table;

        Arrow = new ArrowControl(2, 10, 20);
        Arrow.SetForeColor(JColor.Red);
        Add(Arrow, 0, 0, true);
        Arrow.SetTransparent(true);

        _smallWindows = smallWindows;
        AimBallInitialPoint = _table.GetProperty("AIM_BALL_INIT_POINT");
        _playAreaBalls = (YRectangle)_table.GetProperty("PLAY_AREA_BALLS")!;
        PlayAreaAim = _table.GetProperty("PLAY_AREA_AIM") as YRectangle;
        PlayArea = _table.GetProperty("PLAY_AREA") as YRectangle;

        if (PlayAreaAim is null)
        {
            PlayAreaAim = _playAreaBalls;
        }

        if (PlayArea is null)
        {
            PlayArea = PlayAreaAim;
        }

        _barLeft = 50;
        _barRight = 470;
        _barY = 317;
        _previewLength = PoolMath.IntToFixed(50);
        Aim = new Aim(550, 300, _previewLength, table);

        Add(Aim, 0, 0, true);
        RefreshTableArt(_clothColor);
        SetBackColor(_surroundColor);
        Invalidate();
    }

    public override bool OnActionEvent(JEvent e, object? arg) => false;

    public override bool OnMouseDown(JEvent e, int x, int y)
    {
        RequestFocus(true);
        GetParent()!.DoEvent(e);

        return true;
    }

    public override bool OnMouseDrag(JEvent e, int x, int y)
    {
        GetParent()!.DoEvent(e);
        return true;
    }

    public override bool OnMouseUp(JEvent e, int x, int y)
    {
        GetParent()!.DoEvent(e);
        return true;
    }

    private static float Clamp(float value, float min, float max)
    {
        if (value < min)
        {
            return min;
        }

        if (value > max)
        {
            return max;
        }

        return value;
    }

    /// <summary>Java <c>extendToBounds</c>: where the ray from <paramref name="start"/> leaves the ball area.</summary>
    private YPoint ExtendToBounds(YPoint start, YVector direction)
    {
        var directionX = direction.X;
        var directionY = direction.Y;
        var minT = float.MaxValue;
        var end = new YPoint(start.X, start.Y);
        var left = PoolMath.FixedToFloat(_playAreaBalls.Left);
        var top = PoolMath.FixedToFloat(_playAreaBalls.Top);
        var right = left + PoolMath.FixedToFloat(_playAreaBalls.Width);
        var bottom = top + PoolMath.FixedToFloat(_playAreaBalls.Height);

        if (directionX > 0.0001F)
        {
            minT = Math.Min(minT, (right - start.X) / directionX);
        }
        else if (directionX < -0.0001F)
        {
            minT = Math.Min(minT, (left - start.X) / directionX);
        }

        if (directionY > 0.0001F)
        {
            minT = Math.Min(minT, (bottom - start.Y) / directionY);
        }
        else if (directionY < -0.0001F)
        {
            minT = Math.Min(minT, (top - start.Y) / directionY);
        }

        if (minT == float.MaxValue || minT < 0.0F)
        {
            minT = 0.0F;
        }

        end.SetCoordinates(start.X + directionX * minT, start.Y + directionY * minT);
        end.X = Clamp(end.X, left, right);
        end.Y = Clamp(end.Y, top, bottom);

        return end;
    }

    public void ClearAim()
    {
        Aim.Clear();
        Aim.Invalidate();
    }

    /// <summary>Java <c>computeAim(PoolBall)</c>: predicts the shot along the ball's own velocity.</summary>
    public void ComputeAim(PoolBall? selectedBall) =>
        ComputeAim(selectedBall, selectedBall?.Velocity.ToFloatVector());

    /// <summary>
    /// Java <c>computeAim(PoolBall, YVector)</c>: predicts the shot of <paramref name="selectedBall"/> struck along
    /// <c>-cueVector</c> (the cue points back from the ball): steps a copy of the ball until it would touch another
    /// ball (or leaves the ball area), and fills the <see cref="Aim"/>.
    /// </summary>
    public void ComputeAim(PoolBall? selectedBall, YVector? cueVector)
    {
        Aim.Clear();
        _collidedBalls.Clear();
        _ballCollided = false;
        _index = -1;
        _firstContact.SetCoordinates(0, 0);

        if (selectedBall is null || selectedBall.InSlot || cueVector is null)
        {
            Aim.Invalidate();
            return;
        }

        var startPoint = new YIPoint(selectedBall.X, selectedBall.Y);
        var startFloatPoint = startPoint.ToFloatPoint();
        var forwardVector = new YVector(-cueVector.X, -cueVector.Y);

        if (forwardVector.Abs() <= 0.0001F)
        {
            Aim.Invalidate();
            return;
        }

        var railFallback = ExtendToBounds(startFloatPoint, forwardVector);
        var cueBall = CloneBall(selectedBall);
        cueBall.Velocity.Set(PoolMath.FloatToFixed(cueVector.X), PoolMath.FloatToFixed(cueVector.Y));
        cueBall.Velocity.Negate();
        cueBall.Velocity.Normalize();
        cueBall.Velocity.Multiply(PoolMath.IntToFixed(20));

        if (cueBall.Velocity.Abs() == 0)
        {
            Aim.Invalidate();
            return;
        }

        var guideTimeToRail = PoolMath.One;
        var boundaryStep = cueBall.Velocity.Copy();
        var probe = new YIVector();
        boundaryStep.Normalize();

        for (var distance = 2; distance < 600; distance++)
        {
            probe.SetFrom(boundaryStep);
            probe.Multiply(PoolMath.IntToFixed(distance));

            if (_playAreaBalls.ContainsPoint(cueBall.X + probe.X, cueBall.Y + probe.Y))
            {
                continue;
            }

            guideTimeToRail = PoolMath.Divide(probe.Abs(), cueBall.Velocity.Abs());

            break;
        }

        var bestCollisionTime = PoolMath.One;
        var savedPosition = new YIPoint(cueBall.X, cueBall.Y);
        var savedVelocity = cueBall.Velocity.Copy();
        PoolBall? collisionBall = null;
        var balls = _table.GetBallInPlayArea();
        cueBall.Sliding = true;
        cueBall.Roll.Set(0, 0);
        cueBall.Uncollide();

        for (var tick = 0; tick < 600 && _playAreaBalls.ContainsPoint(cueBall.X, cueBall.Y); cueBall.NextPosition(), tick++)
        {
            for (var i = 0; i < balls.Count; i++)
            {
                var current = balls[i];

                if (current is null || current.Index == selectedBall.Index || current.InSlot)
                {
                    continue;
                }

                var currentBall = current;
                var timeToBall = cueBall.TimeToBall(currentBall);

                if (timeToBall < bestCollisionTime && timeToBall > 0)
                {
                    bestCollisionTime = timeToBall;
                    collisionBall = currentBall;
                }
            }

            if (bestCollisionTime < PoolMath.One)
            {
                _firstContact.SetCoordinates(cueBall.X, cueBall.Y);
                cueBall.Velocity.Multiply(bestCollisionTime);
                _firstContact.Add(cueBall.Velocity);

                if (_playAreaBalls.ContainsPoint(_firstContact.X, _firstContact.Y))
                {
                    _ballCollided = true;
                    _index = collisionBall!.Index;
                }

                break;
            }

            cueBall.Add(cueBall.Velocity);
        }

        cueBall.SetCoordinates(savedPosition);
        cueBall.Velocity.SetFrom(savedVelocity);

        var cueLine = new YLine();
        var deflectionLine = new YLine();
        var targetLine = new YLine();
        YPoint marker;

        if (!_ballCollided || collisionBall is null)
        {
            cueBall.Velocity.Multiply(guideTimeToRail);
            cueBall.Add(cueBall.Velocity);
            var cueEndPoint = new YIPoint(cueBall.X, cueBall.Y).ToFloatPoint();

            if (cueEndPoint.Distance(startFloatPoint) < 6F)
            {
                cueEndPoint = railFallback;
            }

            cueLine.SetCoordinates(startFloatPoint, cueEndPoint);
            marker = cueEndPoint;
        }
        else
        {
            var previewCollisionBall = CloneBall(collisionBall);
            cueBall.SetCoordinates(_firstContact);
            var collisionPoint = cueBall.ToFloatPoint();
            cueLine.SetCoordinates(startFloatPoint, collisionPoint);
            cueBall.Velocity.Normalize();
            cueBall.Velocity.Multiply(0xa0000);
            var incomingVelocity = cueBall.Velocity.Copy();
            cueBall.ResolveBallCollision(previewCollisionBall, previewCollisionBall.Velocity);
            previewCollisionBall.ResolveBallCollision(cueBall, incomingVelocity.Copy());

            var shotDistance = savedPosition.Distance(previewCollisionBall.X, previewCollisionBall.Y);
            var previewLength = _previewLength;

            if (shotDistance > PoolMath.IntToFixed(40))
            {
                previewLength -= PoolMath.Divide(shotDistance - PoolMath.IntToFixed(40), PoolMath.IntToFixed(4));
                var minPreviewLength = PoolMath.IntToFixed(12);

                if (previewLength < minPreviewLength)
                {
                    previewLength = minPreviewLength;
                }
            }

            var cuePreview = cueBall.Velocity.Copy();
            var cuePreviewEnd = new YIPoint(cueBall.X, cueBall.Y);

            if (cuePreview.Abs() != 0)
            {
                cuePreview.Normalize();
                cuePreview.Multiply(previewLength);
                cuePreviewEnd.Add(cuePreview);
            }

            deflectionLine.SetCoordinates(cueBall.ToFloatPoint(), cuePreviewEnd.ToFloatPoint());

            var objectPreview = previewCollisionBall.Velocity.Copy();
            var objectPreviewEnd = new YIPoint(previewCollisionBall.X, previewCollisionBall.Y);

            if (objectPreview.Abs() != 0)
            {
                objectPreview.Normalize();
                objectPreview.Multiply(previewLength);
                objectPreviewEnd.Add(objectPreview);
            }

            targetLine.SetCoordinates(previewCollisionBall.ToFloatPoint(), objectPreviewEnd.ToFloatPoint());
            previewCollisionBall.Stop();
            marker = collisionPoint;
        }

        Aim.Add(cueLine, deflectionLine, targetLine, marker);
        Aim.Invalidate();
    }

    /// <summary>Java <c>fs</c>: adds the balls and their shadows (as overlays), then puts the aim and the arrow back on top.</summary>
    public void AddBalls(BallSprite[] sprites)
    {
        foreach (var sprite in sprites)
        {
            Add(sprite, sprite.GetLeft1(), sprite.GetTop1(), true);
            Add(sprite.GetShadow(), sprite.GetLeft1(), sprite.GetTop1(), true);
            sprite.SetLayer(20);
        }

        // Keep the guide overlay above the balls so the old-style path preview stays visible.
        Children.Remove(Aim);
        Children.Remove(Arrow);
        Children.Add(Aim);
        Children.Add(Arrow);
    }

    /// <summary>Java <c>getFirstColl</c>: the first contact point of the predicted shot, or (0, 0) if it hits no ball.</summary>
    public YIPoint GetFirstContact()
    {
        if (_ballCollided)
        {
            _firstContactResult.SetCoordinates(_firstContact.X, _firstContact.Y);
            return _firstContactResult;
        }

        _firstContactResult.SetCoordinates(0, 0);

        return _firstContactResult;
    }

    /// <summary>Java <c>getIndex</c>: the ball the predicted shot hits first, or -1.</summary>
    public int GetIndex()
    {
        if (_ballCollided)
        {
            return _index;
        }

        return -1;
    }

    public int GetGhostStyle() => Aim.GetMarkerStyle();

    /// <summary>Java <c>handleTimer</c> (every 200 ms): bobs the called-pocket arrow.</summary>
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

    /// <summary>Java <c>ls</c>: hides the called-pocket arrow.</summary>
    public void HideArrow()
    {
        _arrowShown = false;
        Arrow.SetVisible(false);
    }

    public override void Layout()
    {
        base.Layout();

        if (CueSprite is not null)
        {
            CueSprite.WorldLeft = GetWorldLeft(GetContainer());
            CueSprite.WorldTop = GetWorldTop(GetContainer());
            CueSprite.UpdatePosition();
        }
    }

    /// <summary>Java <c>ms</c>.</summary>
    public void RepaintAim() => Aim.Invalidate();

    public void SetGhostStyle(int style)
    {
        Aim.SetMarkerStyle(style);
        Aim.Invalidate();
    }

    /// <summary>Java <c>os</c>: shows the called-pocket arrow over the pocket at (x, y).</summary>
    public void ShowArrow(int x, int y)
    {
        _arrowY = y - 20;
        _arrowX = x - 5;
        Arrow.SetLocation(_arrowX, _arrowY);
        Arrow.SetVisible(true);
        _arrowShown = true;
    }

    public override void Paint(YahooGraphics g)
    {
        base.Paint(g);
        // Java drew the cushions as 1700 one-pixel image strips each paint (cheap for its blitter, not for Skia):
        // they are composed once into one image (identical pixels) until the table colour changes.
        g.DrawImage(TableArt(), -TableArtMargin, -TableArtMargin);
    }

    /// <summary>The composed static layer's margin (the cushions and pockets start at −1).</summary>
    private const int TableArtMargin = 8;

    private JImage? _tableArt;

    /// <summary><see cref="PaintTableArt"/> drawn at 1× into a transparent image (with a margin all round).</summary>
    private JImage TableArt()
    {
        if (_tableArt is not null)
        {
            return _tableArt;
        }

        int width = Width + 2 * TableArtMargin, height = Height + 2 * TableArtMargin;
        var info = new SkiaSharp.SKImageInfo(width, height, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Premul);

        using (var surface = SkiaSharp.SKSurface.Create(info))
        {
            surface.Canvas.Clear(SkiaSharp.SKColors.Transparent);

            using (var graphics = new JGraphics(surface.Canvas, new RenderSettings { Scale = 1 }, width, height))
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

            _tableArt = JImage.FromPixels(width, height, pixels);
        }

        return _tableArt;
    }

    /// <summary>Java's paint after <c>super.paint</c>: the cloth, cushions, pockets, head string and (small windows) bars.</summary>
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

    /// <summary>Java <c>setCueSprite</c>: puts the cue on the container (as an overlay).</summary>
    public void SetCueSprite(CueSprite cueSprite)
    {
        GetContainer()!.Add(cueSprite, 1, 1, true);
        CueSprite = cueSprite;
    }

    /// <summary>Java <c>setTableColor</c>: recolours the cloth, the cushions and pockets, the head string and the surround.</summary>
    public void SetTableColor(JColor? color)
    {
        if (color is null)
        {
            return;
        }

        var renderColor = AdjustClothColor(color);
        _clothColor = renderColor;
        _lineColor = SameColor(color, DefaultTableColor) ? new JColor(99, 142, 38) : Blend(renderColor, JColor.White, 0.08F);
        _surroundColor = SameColor(color, DefaultTableColor) ? DefaultTableSurround : Blend(renderColor, JColor.White, 0.22F);
        _barColor = new JColor(10, 10, 10);
        RefreshTableArt(renderColor);
        SetBackColor(_surroundColor);
        Invalidate();
    }

    /// <summary>The cloth colour as drawn (for tests).</summary>
    public JColor ClothColor => _clothColor;

    private static JColor AdjustClothColor(JColor color)
    {
        if (SameColor(color, DefaultTableColor))
        {
            return color;
        }

        var hsb = JColor.RgbToHsb(color.RedChannel, color.GreenChannel, color.BlueChannel);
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

        var rgb = JColor.HsbToRgb(hsb[0], saturation, brightness);

        return new JColor(rgb & 0xffffff);
    }

    private void RefreshTableArt(JColor color)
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

    /// <summary>Java <c>createTableBackground</c>: the cloth, 1 in 6 pixels a shade lighter or darker (seeded by the colour).</summary>
    public static JImage CreateTableBackground(JColor color)
    {
        var width = 550;
        var height = 300;
        var pixels = new int[width * height];
        var random = new JavaRandom(color.Rgb ^ 0x51f15eL);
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

        return JImage.FromPixels(width, height, pixels, 0, width);
    }

    private static JColor DeriveBackgroundBaseColor(JColor color)
    {
        if (SameColor(color, DefaultTableColor))
        {
            return color;
        }

        var source = JColor.RgbToHsb(DefaultTableColor.RedChannel, DefaultTableColor.GreenChannel, DefaultTableColor.BlueChannel);
        var target = JColor.RgbToHsb(color.RedChannel, color.GreenChannel, color.BlueChannel);
        var rgb = RecolorTablePixel(target, 0xff, source[1], source[2]);

        return new JColor(rgb & 0xffffff);
    }

    /// <summary>Java <c>tintTableImage</c>: recolours the green pixels of a cushion or pocket image.</summary>
    public static JImage TintTableImage(JImage image, JColor color)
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
        var target = JColor.RgbToHsb(color.RedChannel, color.GreenChannel, color.BlueChannel);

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
            JColor.RgbToHsb(red, green, blue, hsb);

            if (ShouldTintTablePixel(red, green, blue, hsb[0], hsb[1], hsb[2]))
            {
                pixels[index] = RecolorTablePixel(target, alpha, hsb[1], hsb[2]);
            }
            else
            {
                pixels[index] = pixel;
            }
        }

        return JImage.FromPixels(width, height, pixels, 0, width);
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

        var rgb = JColor.HsbToRgb(hue, saturation, brightness);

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

    private static bool SameColor(JColor? color, JColor? color1) =>
        color is not null && color1 is not null && color.RedChannel == color1.RedChannel && color.GreenChannel == color1.GreenChannel && color.BlueChannel == color1.BlueChannel;

    private static JColor Blend(JColor color, JColor color1, float value)
    {
        var amount = value;

        if (amount < 0.0F)
        {
            amount = 0.0F;
        }

        if (amount > 1.0F)
        {
            amount = 1.0F;
        }

        var red = (int)(color.RedChannel * (1.0F - amount) + color1.RedChannel * amount);
        var green = (int)(color.GreenChannel * (1.0F - amount) + color1.GreenChannel * amount);
        var blue = (int)(color.BlueChannel * (1.0F - amount) + color1.BlueChannel * amount);

        return new JColor(red, green, blue);
    }
}
