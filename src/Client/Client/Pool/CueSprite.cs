using System;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Pool;

/// <summary>
/// Java <c>y.po.CueSprite</c>: the cue. An overlay on the window's container, positioned over the
/// <see cref="PoolAimer"/>. Drag it (left button) to aim; drag with the right button (or shift) to pull it back and
/// release to strike; arrow keys turn it and pull it, space strikes, Esc resets. Also shows the shooter's cue to
/// watchers (<see cref="Read(WireReader)"/>, <see cref="Update"/>, <see cref="ApplyRemoteState"/>).
/// </summary>
/// <remarks>
/// Coordinates: <see cref="RestTip"/>, <see cref="Tip"/> and <see cref="Cue"/> are in the aimer's pixels; the
/// component sits at (world anchor + <c>posX</c>, world anchor + <c>posY</c>) in the container.
/// Actions go to the <see cref="PoolArea"/> as action events through the aimer: <c>"pullCue"</c> (<c>Amount</c> = pull
/// length), <c>"strike"</c> and <c>"releasePowerBar"</c> (which <see cref="PoolArea"/> compares with
/// <c>"releasePowerbar"</c>, so it is never acted on — kept from Java).
/// </remarks>
public class CueSprite : YahooComponent, IWireSerializable
{
    private const double DirectionStepUnit = 0.00025D;
    private const long DirectionRepeatStartMilliseconds = 220L;

    /// <summary>The clock of the arrow-key hold (Java <c>System.currentTimeMillis</c>); a hook for tests.</summary>
    public static Func<long> Clock = () => ClientTime.NowMilliseconds;

    /// <summary>Java <c>cs_a</c>: where the tip rests (next to the ball) when the cue isn't pulled.</summary>
    public YPoint RestTip;

    /// <summary>Java <c>m_ball</c>: the tip.</summary>
    public YPoint Tip;

    /// <summary>Java <c>m_visible</c>.</summary>
    private bool _visible;

    /// <summary>Java <c>m_active</c>.</summary>
    private bool _active;

    /// <summary>Java <c>m_grabed</c>: being dragged to aim.</summary>
    private bool _grabbed;

    /// <summary>Java <c>cs_g</c>: drawn highlighted (never set).</summary>
    private bool _highlighted;

    /// <summary>Java <c>m_pulled</c>.</summary>
    private bool _pulled;

    /// <summary>Java <c>m_pseudoPulled</c> (never set).</summary>
    private bool _pseudoPulled;

    /// <summary>Java <c>j</c>: where the pull started (aimer pixels).</summary>
    private readonly YPoint _pullStart;

    /// <summary>Java <c>m_stroke</c>.</summary>
    private bool _stroke;

    /// <summary>Java <c>power1</c>: how far the cue is pulled.</summary>
    public int PullPower;

    /// <summary>Java <c>power</c>: the pull received from the shooter.</summary>
    public int RemotePower;

    /// <summary>Java <c>cs_o</c> / <c>cs_p</c>: the cue's colour, and its highlighted colour.</summary>
    private readonly RgbColor _color;
    private readonly RgbColor _highlightColor;

    /// <summary>Java <c>m_cue</c>: from the tip to the butt (length 150 once aimed).</summary>
    public YVector Cue;

    /// <summary>Java <c>m_selectedBall</c>: the ball the cue is on.</summary>
    public PoolBall? SelectedBall;

    /// <summary>Java <c>cs_s</c>: what a fresh cue points away from (it points at the ball from there).</summary>
    private readonly YPoint _defaultFrom;

    /// <summary>Java <c>posX</c> / <c>posY</c>: the component's offset in the aimer.</summary>
    private int _positionX;
    private int _positionY;

    /// <summary>Java <c>cs_v</c>: the cue's body as last painted.</summary>
    private Polygon _body;

    /// <summary>Java <c>cs_w</c>: the (wider) area that grabs the cue.</summary>
    private Polygon _hitArea;

    /// <summary>The tip, as last painted.</summary>
    private readonly Polygon _tip = new();

    /// <summary>Java <c>cs_x</c>: a pull (right-button drag) is in progress.</summary>
    private bool _pullDrag;

    /// <summary>Java <c>cs_y</c>.</summary>
    private readonly PoolAimer _aimer;

    private bool _changed;

    /// <summary>Java <c>cueTip</c>: the tip received from the shooter.</summary>
    public YPoint RemoteTip;

    /// <summary>Java <c>cueTipOffset</c>: the cue vector received from the shooter.</summary>
    public YVector RemoteCue;

    /// <summary>Java <c>D</c> / <c>E</c> / <c>F</c> / <c>G</c>: the animation towards the received cue (step, turn per step, steps left, running).</summary>
    private readonly YVector _animationStep;
    private double _animationTurn;
    private int _animationSteps;
    private bool _animating;

    /// <summary>Java <c>cs_H</c>: the pull drag vector.</summary>
    private readonly YVector _pull;

    /// <summary>Java <c>cs_J</c> / <c>K</c>: the aimer's position in the container.</summary>
    public int WorldLeft;
    public int WorldTop;

    private readonly int _iterateEffectCount;
    private readonly int _maxPower;

    /// <summary>Java <c>N</c>: the tip's distance from the ball's centre.</summary>
    private readonly int _tipGap;

    /// <summary>Java <c>O</c>: the cue's length.</summary>
    private readonly int _length;

    /// <summary>Java <c>P</c>, <c>Q</c>, <c>R</c>, <c>S</c>: where a cue with no ball lies, and its direction.</summary>
    private readonly int _idleX;
    private readonly int _idleY;
    private readonly int _idleDirectionX;
    private readonly int _idleDirectionY;

    /// <summary>Java <c>T</c>: the butt's width.</summary>
    private readonly int _buttWidth;

    // Java U, V, W, X: scratch.
    private readonly YPoint _scratchPoint;
    private readonly YVector _scratchVector;
    private readonly YVector _perpendicular;
    private readonly YVector _x;

    /// <summary>Java <c>rectangle</c>.</summary>
    private IntBounds _rectangle;

    /// <summary>Java <c>poolArea</c>.</summary>
    private readonly PoolArea? _poolArea;

    private int _heldDirectionKey;
    private ModifierKeys _heldDirectionModifiers;
    private long _heldDirectionStartTime;
    private int _directionTapUnits;
    private int _directionMaxUnits;
    private long _directionAccelerationStartMilliseconds;
    private long _directionAccelerationRampMilliseconds;

    public CueSprite(PoolArea? poolArea, YahooControl aimer, IPoolAreaHandler handler)
        : this(poolArea, aimer, handler, 120, 3)
    {
    }

    public CueSprite(PoolArea? poolArea, YahooControl aimer, IPoolAreaHandler handler, int maxPower, int iterateEffectCount)
        : base(160, 160)
    {
        _poolArea = poolArea;
        RestTip = new YPoint();
        Tip = new YPoint();
        _visible = false;
        _active = false;
        _grabbed = false;
        _highlighted = false;
        _pulled = false;
        _pseudoPulled = false;
        _pullStart = new YPoint();
        _stroke = false;
        PullPower = 0;
        RemotePower = 0;
        Cue = new YVector();
        _defaultFrom = new YPoint();
        _positionX = 0;
        _positionY = 0;
        _body = new Polygon();
        _hitArea = new Polygon();
        _pullDrag = false;
        _changed = true;
        RemoteTip = new YPoint();
        RemoteCue = new YVector();
        _animationStep = new YVector();
        _animating = false;
        _pull = new YVector();

        _iterateEffectCount = iterateEffectCount;
        _maxPower = maxPower;
        _tipGap = 10;
        _length = 150;
        _idleX = 5;
        _idleY = 40;
        _idleDirectionX = 0;
        _idleDirectionY = 1;
        _buttWidth = 8;

        _scratchPoint = new YPoint();
        _scratchVector = new YVector();
        _perpendicular = new YVector();
        _x = new YVector();
        _rectangle = default;

        _heldDirectionKey = 0;
        _heldDirectionModifiers = ModifierKeys.None;
        _heldDirectionStartTime = 0L;
        _directionTapUnits = PoolTableDefaults.CueTapUnits;
        _directionMaxUnits = PoolTableDefaults.CueMaxUnits;
        _directionAccelerationStartMilliseconds = PoolTableDefaults.CueAccelerationDelayMilliseconds;
        _directionAccelerationRampMilliseconds = PoolTableDefaults.CueAccelerationRampMilliseconds;

        _aimer = (PoolAimer)aimer;
        SetTransparent(true);
        _color = new RgbColor(125, 63, 0);
        _highlightColor = new RgbColor(168, 84, 0);
        _defaultFrom.SetCoordinates(275F, 148F);

        ResetPosition();
    }

    /// <summary>Java's <c>java.awt.Rectangle</c> as <c>hk</c> fills it (mutable fields, <c>contains</c> with overflow rules).</summary>
    private struct IntBounds
    {
        public int X;
        public int Y;
        public int Width;
        public int Height;

        /// <summary><c>Rectangle.contains(x, y)</c>.</summary>
        public readonly bool Contains(int pointX, int pointY)
        {
            int width = Width, height = Height;

            if ((width | height) < 0)
            {
                return false;
            }

            int x = X, y = Y;

            if (pointX < x || pointY < y)
            {
                return false;
            }

            width += x;
            height += y;

            return (width < x || width > pointX) && (height < y || height > pointY);
        }
    }

    /// <summary>The direction-control settings (tap units, max units, delay ms, ramp ms) (for tests).</summary>
    public (int Tap, int Max, long Delay, long Ramp) DirectionControl =>
        (_directionTapUnits, _directionMaxUnits, _directionAccelerationStartMilliseconds, _directionAccelerationRampMilliseconds);

    /// <summary>Java <c>beginDrag</c> — not a drag: hands the event to the aimer (in aimer coordinates), which passes it to the pool area.</summary>
    private void ForwardToAimer(UiEvent uiEvent)
    {
        uiEvent.Offset(_positionX, _positionY);
        _aimer.DoEvent(uiEvent);
    }

    /// <summary>Java <c>contains</c>: only the cue itself (its hit area) is hit, not its bounding box.</summary>
    public override bool Contains(int x, int y) => HitTest(x - WorldLeft, y - WorldTop, true);

    /// <summary>Java <c>containsPoint</c>: (x, y) (component coordinates) is inside the hit area (Java's own even-odd test).</summary>
    public bool ContainsPoint(int x, int y)
    {
        var xPoints = _hitArea.XPoints;
        var yPoints = _hitArea.YPoints;
        var pointCount = _hitArea.NPoints;

        if (BoundsOf(xPoints, yPoints, pointCount).Contains(x, y))
        {
            var crossings = 0;
            var vertexY = 0;
            int vertex;

            for (vertex = 0; vertex < pointCount && yPoints[vertex] == y; vertex++)
            {
            }

            for (var edge = 0; edge < pointCount; edge++)
            {
                var nextVertex = (vertex + 1) % pointCount;
                var edgeDeltaX = xPoints[nextVertex] - xPoints[vertex];
                var edgeDeltaY = yPoints[nextVertex] - yPoints[vertex];

                if (edgeDeltaY != 0)
                {
                    var offsetX = x - xPoints[vertex];
                    var offsetY = y - yPoints[vertex];

                    if (yPoints[nextVertex] == y && xPoints[nextVertex] >= x)
                    {
                        vertexY = yPoints[vertex];
                    }

                    if (yPoints[vertex] == y && xPoints[vertex] >= x && vertexY > y != yPoints[nextVertex] > y)
                    {
                        crossings--;
                    }

                    var f1 = (float)offsetY / (float)edgeDeltaY;

                    if (f1 >= 0.0D && f1 <= 1.0D && f1 * edgeDeltaX >= offsetX)
                    {
                        crossings++;
                    }
                }

                vertex = nextVertex;
            }

            return crossings % 2 != 0;
        }

        return false;
    }

    /// <summary>Java <c>doChangeDirection</c>: left/right arrow pressed (a pulled cue is reset instead).</summary>
    public void DoChangeDirection(KeyEvent? uiEvent, int key)
    {
        if (!IsActive() || key != Keys.Left && key != Keys.Right)
        {
            return;
        }

        if (IsPulled())
        {
            DoResetCue();
            ResetDirectionalHold();

            return;
        }

        StartDirectionalHold(uiEvent, key);
    }

    /// <summary>Java <c>doChangePower</c>: down arrow pulls the cue 2 pixels, up pushes it back.</summary>
    public void DoChangePower(KeyEvent? uiEvent, int key)
    {
        if (!IsActive() || SelectedBall is null || !IsVisible())
        {
            return;
        }

        var f1 = RestTip.Distance(Tip);

        if (key == Keys.Down && f1 + 1.0F < _maxPower)
        {
            SetPulled(true);
            PullCue(f1 + 2.0F);
        }

        if (key == Keys.Up && IsPulled())
        {
            if (f1 - 2.0F <= 0.0F)
            {
                Tip.SetCoordinates(RestTip.X, RestTip.Y);
                SetPulled(false);
            }
            else
            {
                PullCue(f1 - 2.0F);
            }
        }

        Invalidate();
    }

    public void DoResetCue()
    {
        if (!IsActive() || SelectedBall is null || !IsVisible())
        {
            return;
        }

        ResetDirectionalHold();
        Tip.SetCoordinates(RestTip.X, RestTip.Y);
        SetPulled(false);
        Invalidate();
    }

    public void DoStrike(KeyEvent? uiEvent, int key)
    {
        if (IsPulled() && RestTip.Distance(Tip) > 0.0F)
        {
            SetStroke(true);
            SetPulled(false);
            Strike();
        }
    }

    /// <summary>Java <c>el</c>: the table's 10 ms tick: animates towards a received cue and repeats a held arrow key.</summary>
    public void Animate(long time)
    {
        if (_animating)
        {
            Tip.Add(_animationStep);
            Cue.Rotate(_animationTurn);
            _animationSteps--;

            if (_animationSteps == 0)
            {
                _animating = false;
            }

            UpdatePosition();
        }

        if (_heldDirectionKey == Keys.Left || _heldDirectionKey == Keys.Right)
        {
            ApplyDirectionalHoldStep(false);
        }
    }

    public override bool OnKeyPress(KeyEvent e)
    {
        var key = e.Key;

        if (!IsActive())
        {
            return false;
        }

        if (key == Keys.Left || key == Keys.Right)
        {
            DoChangeDirection(e, key);
        }

        if (key == Keys.Up || key == Keys.Down)
        {
            DoChangePower(e, key);
        }

        if (key == ' ')
        {
            DoStrike(e, key);
        }

        if (key == Keys.Escape)
        {
            DoResetCue();
        }

        return true;
    }

    public override bool OnKeyRelease(KeyEvent e)
    {
        var key = e.Key;

        if (key == Keys.Left || key == Keys.Right)
        {
            ResetDirectionalHold();
        }

        _aimer.RequestUpdate();

        return true;
    }

    public override bool OnMouseDown(MouseEvent e)
    {
        int x = e.X, y = e.Y;

        if (!IsActive())
        {
            ForwardToAimer(e);
            return true;
        }

        RequestFocus(true);
        var flag = e.Modifiers != ModifierKeys.Meta && e.Modifiers != ModifierKeys.Shift ? HandleGrab(e, x, y) : HandleBeginPull(e, x, y);

        return flag;
    }

    public override bool OnMouseDrag(MouseEvent e)
    {
        int x = e.X, y = e.Y;

        if (!IsActive())
        {
            ForwardToAimer(e);
            return true;
        }

        return _pullDrag ? ReleasePowerBar(e, x, y) : HandleAimDrag(e, x, y);
    }

    public override bool OnMouseMove(MouseEvent e)
    {
        int x = e.X, y = e.Y;

        var flag = false;

        if (HitTest(x, y, false))
        {
            flag = true;
        }

        return flag;
    }

    public override bool OnMouseUp(MouseEvent e)
    {
        int x = e.X, y = e.Y;

        if (!IsActive())
        {
            ForwardToAimer(e);
            return true;
        }

        var flag = _pullDrag ? HandleEndPull(e, x, y) : HandleRelease(e, x, y);

        return flag;
    }

    /// <summary>Java <c>Fk</c>: left press: grab the cue to aim (a pulled cue is reset first).</summary>
    public bool HandleGrab(MouseEvent uiEvent, int x, int y)
    {
        if (!IsGrabbed())
        {
            if (IsPulled())
            {
                DoResetCue();
            }

            if (SelectedBall is not null && !SelectedBall.InSlot)
            {
                SetGrabbed(true);
            }
        }

        return true;
    }

    /// <summary>
    /// Java <c>getPos</c>: the tip, whole pixels; with <paramref name="take"/> clamped to the maximum pull and the cue
    /// reset (the strike consumes it).
    /// </summary>
    public YPoint GetPosition(bool take)
    {
        var x = Tip.X;

        var y = Tip.Y;

        if (take && SelectedBall is not null)
        {
            var deltaX = x - RestTip.X;
            var deltaY = y - RestTip.Y;
            var distance = (float)Math.Sqrt(deltaX * deltaX + deltaY * deltaY);

            if (distance > _maxPower && distance > 0.0F)
            {
                var scale = _maxPower / distance;
                x = RestTip.X + deltaX * scale;
                y = RestTip.Y + deltaY * scale;
            }
        }

        _scratchPoint.SetCoordinates((int)x, (int)y);

        if (take)
        {
            Tip.SetCoordinates(RestTip.X, RestTip.Y);
            SetGrabbed(false);
            PullPower = 0;
        }

        return _scratchPoint;
    }

    public PoolBall? GetSelectedBall() => SelectedBall;

    /// <summary>Java <c>Gk</c>: left drag: aim at the pointer.</summary>
    public bool HandleAimDrag(MouseEvent uiEvent, int x, int y)
    {
        var flag = false;

        if (IsGrabbed())
        {
            AimAt(x, y, true);
            ForwardToAimer(uiEvent);
            flag = true;
        }

        return flag;
    }

    /// <summary>Java <c>hk</c>: the bounds of the first <paramref name="count"/> points (into the reused rectangle).</summary>
    private IntBounds BoundsOf(int[] xPoints, int[] yPoints, int count)
    {
        var minimumX = int.MaxValue;
        var minimumY = int.MaxValue;
        var maximumX = int.MinValue;
        var maximumY = int.MinValue;

        for (var index = 0; index < count; index++)
        {
            var pointX = xPoints[index];
            minimumX = Math.Min(minimumX, pointX);
            maximumX = Math.Max(maximumX, pointX);
            var pointY = yPoints[index];
            minimumY = Math.Min(minimumY, pointY);
            maximumY = Math.Max(maximumY, pointY);
        }

        _rectangle.X = minimumX;
        _rectangle.Y = minimumY;
        _rectangle.Width = maximumX - minimumX;
        _rectangle.Height = maximumY - minimumY;

        return _rectangle;
    }

    /// <summary>Java <c>Hk</c>: left release.</summary>
    public bool HandleRelease(MouseEvent uiEvent, int x, int y)
    {
        SetGrabbed(false);
        return true;
    }

    /// <summary>Java <c>ik</c>: (x, y) is on the cue; <paramref name="aimerCoordinates"/>: the point is in aimer pixels.</summary>
    public bool HitTest(int x, int y, bool aimerCoordinates)
    {
        if (aimerCoordinates)
        {
            x -= _positionX;
            y -= _positionY;
        }

        return ContainsPoint(x, y);
    }

    /// <summary>Java <c>Ik</c>: right (or shift) press: start pulling.</summary>
    public bool HandleBeginPull(MouseEvent uiEvent, int x, int y)
    {
        if (SelectedBall is not null && !SelectedBall.InSlot)
        {
            SetPulled(true);
            _pullStart.SetCoordinates(x + _positionX, y + _positionY);
            _stroke = false;
        }

        _pullDrag = true;

        return true;
    }

    public bool IsActive() => _active;

    public bool IsChanged() => _changed;

    /// <summary>Java <c>isGrabed</c>.</summary>
    public bool IsGrabbed() => _grabbed;

    public bool IsPulled() => _pulled;

    public bool IsVisible() => _visible;

    /// <summary>Java <c>Kk</c>: right release: strike if pulled past the ball's radius, else cancel.</summary>
    public bool HandleEndPull(MouseEvent uiEvent, int x, int y)
    {
        _pullDrag = false;
        var flag = false;

        if (IsActive() && IsPulled())
        {
            if (SelectedBall!.Distance(Tip.Copy()) > SelectedBall.Radius)
            {
                Strike();
            }
            else
            {
                SetPulled(false);
            }

            flag = true;
        }

        if (flag)
        {
            return true;
        }

        ForwardToAimer(uiEvent);

        return false;
    }

    /// <summary>Java <c>mk</c>: the white tip.</summary>
    private Polygon TipPolygon()
    {
        Cue.CopyTo(_scratchVector);
        _scratchVector.Rotate(1.571D);
        _scratchVector.CopyTo(_perpendicular);
        _perpendicular.Normalize();
        _perpendicular.Multiply(1.0F);

        _scratchVector.CopyTo(_x);
        _x.Normalize();
        _x.Multiply(1.0F);

        Cue.CopyTo(_scratchVector);
        _scratchVector.Normalize();
        _scratchVector.Multiply(4F);

        var polygon = _tip;
        polygon.Reset();
        polygon.AddPoint((int)(Tip.X + _perpendicular.X - _positionX), (int)(Tip.Y + _perpendicular.Y - _positionY));
        polygon.AddPoint((int)(Tip.X - _perpendicular.X - _positionX), (int)(Tip.Y - _perpendicular.Y - _positionY));
        polygon.AddPoint((int)(Tip.X + _scratchVector.X - _x.X - _positionX), (int)(Tip.Y + _scratchVector.Y - _x.Y - _positionY));
        polygon.AddPoint((int)(Tip.X + _scratchVector.X + _x.X - _positionX), (int)(Tip.Y + _scratchVector.Y + _x.Y - _positionY));

        return polygon;
    }

    /// <summary>Java <c>nk</c>: the body (and, as a side effect, the hit area).</summary>
    private Polygon BodyPolygon()
    {
        Cue.CopyTo(_scratchVector);
        _scratchVector.Rotate(1.571D);
        _scratchVector.CopyTo(_perpendicular);
        _perpendicular.Normalize();
        _perpendicular.Multiply(1.0F);

        _scratchVector.CopyTo(_x);
        _x.Normalize();
        _x.Multiply(_buttWidth / 2);

        // The polygons are rebuilt in place on every paint (they're only read after being rebuilt).
        var polygon = _body;
        polygon.Reset();
        polygon.AddPoint((int)(Tip.X + _perpendicular.X - _positionX), (int)(Tip.Y + _perpendicular.Y - _positionY));
        polygon.AddPoint((int)(Tip.X - _perpendicular.X - _positionX), (int)(Tip.Y - _perpendicular.Y - _positionY));
        polygon.AddPoint((int)(Tip.X + Cue.X - _x.X - _positionX), (int)(Tip.Y + Cue.Y - _x.Y - _positionY));
        polygon.AddPoint((int)(Tip.X + Cue.X + _x.X - _positionX), (int)(Tip.Y + Cue.Y + _x.Y - _positionY));

        _hitArea.Reset();
        _hitArea.AddPoint((int)(Tip.X + _perpendicular.X * 3F - _positionX), (int)(Tip.Y + _perpendicular.Y * 3F - _positionY));
        _hitArea.AddPoint((int)(Tip.X - _perpendicular.X * 3F - _positionX), (int)(Tip.Y - _perpendicular.Y * 3F - _positionY));
        _hitArea.AddPoint((int)(Tip.X + Cue.X - _x.X * 2.0F - _positionX), (int)(Tip.Y + Cue.Y - _x.Y * 2.0F - _positionY));
        _hitArea.AddPoint((int)(Tip.X + Cue.X + _x.X * 2.0F - _positionX), (int)(Tip.Y + Cue.Y + _x.Y * 2.0F - _positionY));

        return polygon;
    }

    public override void Paint(YahooGraphics g)
    {
        if (_visible)
        {
            base.Paint(g);
            BodyPolygon();

            if (_highlighted)
            {
                g.SetColor(_highlightColor);
            }
            else
            {
                g.SetColor(_color);
            }

            g.FillPolygon(_body);
            var polygon = TipPolygon();
            g.SetColor(RgbColor.White);

            if (_highlighted)
            {
                g.DrawPolygon(_body);
            }

            g.FillPolygon(polygon);
        }
    }

    /// <summary>Java <c>pullCue</c>: pulls the tip back <paramref name="distance"/> pixels and tells the pool area (<c>"pullCue"</c>).</summary>
    public void PullCue(float distance)
    {
        Cue.CopyTo(_scratchVector);
        _scratchVector.Normalize();
        _scratchVector.Multiply(distance);
        Tip.SetCoordinates(RestTip.X + _scratchVector.X, RestTip.Y + _scratchVector.Y);
        PullPower = (int)distance;
        _changed = true;
        var uiEvent = new ActionEvent(this, "pullCue")
        {
            Amount = (int)distance,
        };
        UpdatePosition();
        ForwardToAimer(uiEvent);
    }

    /// <summary>Java <c>read(DataInput)</c>: the shooter's cue (applied by <see cref="Update"/>).</summary>
    public void Read(WireReader input)
    {
        input.ReadInt();
        var f1 = Fixed.FromRaw(input.ReadInt()).ToFloat();
        var f2 = Fixed.FromRaw(input.ReadInt()).ToFloat();
        var f3 = Fixed.FromRaw(input.ReadInt()).ToFloat();
        var f4 = Fixed.FromRaw(input.ReadInt()).ToFloat();
        RemoteTip.SetCoordinates(f1, f2);
        RemoteCue.SetCoordinates(f3, f4);
        RemotePower = input.ReadInt();
    }

    /// <summary>Java <c>read(YPoint, YVector, int)</c>.</summary>
    public void Read(YPoint cueTip, YVector cueTipOffset, int power)
    {
        RemoteTip.SetCoordinates(cueTip.X, cueTip.Y);
        RemoteCue.SetCoordinates(cueTipOffset.X, cueTipOffset.Y);
        RemotePower = power;
    }

    /// <summary>Java <c>rebuildRemoteCueFromSelectedBall</c>.</summary>
    private bool RebuildRemoteCueFromSelectedBall()
    {
        var source = RemoteCue;

        if (SelectedBall is null || SelectedBall.InSlot)
        {
            return false;
        }

        if (source.X == 0.0F && source.Y == 0.0F)
        {
            return false;
        }

        source.CopyTo(_scratchVector);
        _scratchVector.Normalize();
        RestTip.SetCoordinates(SelectedBall.FloatX + _scratchVector.X * _tipGap, SelectedBall.FloatY + _scratchVector.Y * _tipGap);
        RemoteTip.SetCoordinates(RestTip.X + _scratchVector.X * PullPower, RestTip.Y + _scratchVector.Y * PullPower);

        return true;
    }

    /// <summary>Java <c>applyRemoteState</c>: shows the received cue at once.</summary>
    public void ApplyRemoteState()
    {
        PullPower = RemotePower;
        Cue.SetCoordinates(RemoteCue.X, RemoteCue.Y);

        if (RebuildRemoteCueFromSelectedBall())
        {
            Tip.SetCoordinates(RemoteTip.X, RemoteTip.Y);
        }
        else
        {
            Tip.SetCoordinates(RemoteTip.X, RemoteTip.Y);
            RestTip.SetCoordinates(Tip.X, Tip.Y);
        }

        _animating = false;
        UpdatePosition();
    }

    /// <summary>Java <c>releasePowerBar</c>: the pull drag: pull by the drag's projection on the cue (or back to rest when dragged forwards).</summary>
    public bool ReleasePowerBar(MouseEvent uiEvent, int x, int y)
    {
        var flag = false;

        if (IsPulled())
        {
            _scratchPoint.SetCoordinates(x + _positionX, y + _positionY);
            _pull.SetCoordinates(_pullStart, _scratchPoint);
            var f1 = _pull.Projection(Cue);
            var flag1 = Cue.Angle(_pull) < 1.5707963267948966D;

            if (flag1)
            {
                if (f1 < _maxPower)
                {
                    PullCue(f1);
                }
                else
                {
                    PullCue(_maxPower);
                }
            }
            else
            {
                Tip.SetCoordinates(RestTip.X, RestTip.Y);
                ForwardToAimer(new ActionEvent(this, "releasePowerBar"));
            }

            Invalidate();
            flag = true;
        }

        return flag;
    }

    public void Rotate(double angle)
    {
        Cue.Rotate(angle);
        Tip.CopyTo(_scratchPoint);
        _scratchPoint.Add(Cue);
        PlaceTowards(_scratchPoint);
    }

    public void SetActive(bool active)
    {
        _active = active;

        if (!active)
        {
            ResetDirectionalHold();
        }
    }

    public void SetChanged(bool changed) => _changed = changed;

    /// <summary>Java <c>setDirectionControl</c>: the arrow-key turning speeds (clamped).</summary>
    public void SetDirectionControl(int tapUnits, int maxUnits, int accelerationStartMilliseconds, int accelerationRampMilliseconds)
    {
        if (tapUnits < 1)
        {
            tapUnits = 1;
        }

        if (tapUnits > 40)
        {
            tapUnits = 40;
        }

        if (maxUnits < tapUnits)
        {
            maxUnits = tapUnits;
        }

        if (maxUnits > 140)
        {
            maxUnits = 140;
        }

        if (accelerationStartMilliseconds < 0)
        {
            accelerationStartMilliseconds = 0;
        }

        if (accelerationStartMilliseconds > 3000)
        {
            accelerationStartMilliseconds = 3000;
        }

        if (accelerationRampMilliseconds < 100)
        {
            accelerationRampMilliseconds = 100;
        }

        if (accelerationRampMilliseconds > 5000)
        {
            accelerationRampMilliseconds = 5000;
        }

        _directionTapUnits = tapUnits;
        _directionMaxUnits = maxUnits;
        _directionAccelerationStartMilliseconds = accelerationStartMilliseconds;
        _directionAccelerationRampMilliseconds = accelerationRampMilliseconds;
    }

    public void SetCue(float x, float y)
    {
        Cue.SetCoordinates(x, y);
        Tip.CopyTo(_scratchPoint);
        _scratchPoint.Add(Cue);
        PlaceTowards(_scratchPoint);
    }

    public void SetCue(YVector cue) => SetCue(cue.X, cue.Y);

    /// <summary>Java <c>setGrabed</c>.</summary>
    public void SetGrabbed(bool grabbed)
    {
        _grabbed = grabbed;
        Invalidate();
    }

    /// <summary>Java <c>setPower</c> (empty in Java).</summary>
    public void SetPower(int power)
    {
    }

    public void SetPulled(bool pulled) => _pulled = pulled;

    public void SetSelectedBall(PoolBall? ball)
    {
        SelectedBall = ball;
        SetGrabbed(false);
    }

    public void SetStroke(bool stroke) => _stroke = stroke;

    public void SetVisible(bool visible)
    {
        _visible = visible;
        Invalidate();
    }

    /// <summary>Java <c>sk</c>: aim from the point (x, y) (component coordinates when <paramref name="local"/>).</summary>
    public void AimAt(float x, float y, bool local)
    {
        if (local)
        {
            x += _positionX;
            y += _positionY;
        }

        _scratchPoint.SetCoordinates(x, y);
        PlaceTowards(_scratchPoint);
    }

    /// <summary>Java <c>strike</c>: tells the pool area to strike (<c>"strike"</c>).</summary>
    public void Strike()
    {
        if (IsPulled())
        {
            SetStroke(true);
            SetPulled(false);
            SetActive(false);
        }

        ForwardToAimer(new ActionEvent(this, "strike"));
    }

    /// <summary>Java <c>tk</c>.</summary>
    public void AimAt(int x, int y, bool local) => AimAt((float)x, (float)y, local);

    /// <summary>Java <c>Tk</c>: aim so the shot goes towards <paramref name="target"/> (ignored within 11 pixels of the ball). Overwrites <paramref name="target"/>.</summary>
    public void AimTowards(YPoint target)
    {
        if (!IsActive() || SelectedBall is null)
        {
            return;
        }

        if (target.Distance(SelectedBall.FloatX, SelectedBall.FloatY) < 11F)
        {
            return;
        }

        _scratchVector.SetCoordinates(SelectedBall.FloatX - target.X, SelectedBall.FloatY - target.Y);
        target.SetCoordinates(SelectedBall.FloatX, SelectedBall.FloatY);
        target.Add(_scratchVector);
        PlaceTowards(target);
    }

    /// <summary>Java <c>toString</c>.</summary>
    public override string ToString()
    {
        var text = "CueSprite\n";
        text = $"{text}m_visible={(_visible ? "true" : "false")}\n";
        text = $"{text}m_active={(_active ? "true" : "false")}\n";
        text = $"{text}m_grabed={(_grabbed ? "true" : "false")}\n";
        text = $"{text}m_pulled={(_pulled ? "true" : "false")}\n";
        text = $"{text}m_pseudoPulled={(_pseudoPulled ? "true" : "false")}\n";
        text = $"{text}m_stroke={(_stroke ? "true" : "false")}\n";
        text = $"{text}m_cue={Cue}\n";
        text = $"{text}m_selectedBall={SelectedBall?.ToString() ?? "null"}\n";

        return text;
    }

    /// <summary>Java <c>update</c>: animates (over <c>iterateEffectCount</c> ticks) to the received cue.</summary>
    public void Update()
    {
        RebuildRemoteCueFromSelectedBall();
        PullPower = RemotePower;
        _animationStep.SetCoordinates((RemoteTip.X - Tip.X) / _iterateEffectCount, (RemoteTip.Y - Tip.Y) / _iterateEffectCount);
        var angleDifference = Cue.AngleFrom(RemoteCue);
        _animationTurn = angleDifference / _iterateEffectCount;
        _animationSteps = _iterateEffectCount;
        _animating = true;
    }

    /// <summary>Java <c>Vk</c>: lays the cue on the side of <paramref name="target"/>, its tip next to the ball.</summary>
    public void PlaceTowards(YPoint target)
    {
        if (SelectedBall is not null)
        {
            Cue.SetCoordinates(target.X - SelectedBall.FloatX, target.Y - SelectedBall.FloatY);

            if (Cue.X == 0.0F && Cue.Y == 0.0F)
            {
                return;
            }

            Cue.CopyTo(_scratchVector);
            _scratchVector.Normalize();
            _scratchVector.Multiply(_tipGap);
            Tip.SetCoordinates(SelectedBall.FloatX + _scratchVector.X, SelectedBall.FloatY + _scratchVector.Y);
            Cue.Normalize();
            Cue.Multiply(_length);
        }

        RestTip.SetCoordinates(Tip.X, Tip.Y);
        UpdatePosition();
    }

    /// <summary>Java <c>wk</c>: visible, on a ball and active.</summary>
    public bool IsAiming() => IsVisible() && SelectedBall is not null && IsActive();

    /// <summary>Java <c>Wk</c>: a fresh cue: on the ball, pointing at it from (275, 148); or idle at the side with no ball.</summary>
    public void ResetPosition()
    {
        if (SelectedBall is not null && !SelectedBall.InSlot)
        {
            Cue.SetCoordinates(SelectedBall.FloatX - _defaultFrom.X, SelectedBall.FloatY - _defaultFrom.Y);
            Cue.CopyTo(_scratchVector);
            _scratchVector.Normalize();
            _scratchVector.Multiply(_tipGap);
            Tip.SetCoordinates(SelectedBall.FloatX + _scratchVector.X, SelectedBall.FloatY + _scratchVector.Y);
            Cue.Normalize();
            Cue.Multiply(_length);
        }
        else
        {
            Tip.SetCoordinates(_idleX, _idleY);
            Cue.SetCoordinates(_idleDirectionX, _idleDirectionY);
            Cue.Multiply(_length);
        }

        RestTip.SetCoordinates(Tip.X, Tip.Y);
        UpdatePosition();
    }

    public void Write(WireWriter output)
    {
        byte byte0 = 20;
        output.WriteInt(byte0);
        output.WriteInt(Fixed.FromFloat(Tip.X).Raw);
        output.WriteInt(Fixed.FromFloat(Tip.Y).Raw);
        output.WriteInt(Fixed.FromFloat(Cue.X).Raw);
        output.WriteInt(Fixed.FromFloat(Cue.Y).Raw);
        output.WriteInt(PullPower > 120 ? 120 : PullPower);
    }

    /// <summary>Java <c>Xk</c>: moves the component to cover the cue and recomputes the aim.</summary>
    public void UpdatePosition()
    {
        SyncWorldAnchor();
        var left = (int)Tip.X - 5;
        var top = (int)Tip.Y - 5;

        if (Cue.X < 0.0F)
        {
            left = (int)(left + Cue.X);
        }

        if (Cue.Y < 0.0F)
        {
            top = (int)(top + Cue.Y);
        }

        _positionX = left;
        _positionY = top;
        SetLocation(WorldLeft + _positionX, WorldTop + _positionY);

        if (SelectedBall is not null && IsActive())
        {
            _aimer.ComputeAim(SelectedBall, Cue);
        }
        else
        {
            _aimer.ClearAim();
        }

        _changed = true;
        MarkDirty();
        Invalidate();
    }

    private void SyncWorldAnchor()
    {
        if (_poolArea is null || _poolArea.PoolAimer is null || _poolArea.GetContainer() is null)
        {
            return;
        }

        WorldLeft = _poolArea.PoolAimer.GetWorldLeft(_poolArea.GetContainer());
        WorldTop = _poolArea.PoolAimer.GetWorldTop(_poolArea.GetContainer());
    }

    private void StartDirectionalHold(KeyEvent? uiEvent, int key)
    {
        var now = Clock();
        var newHold = _heldDirectionKey != key;
        _heldDirectionKey = key;
        _heldDirectionModifiers = uiEvent is not null ? uiEvent.Modifiers : ModifierKeys.None;

        if (newHold || _heldDirectionStartTime == 0L)
        {
            _heldDirectionStartTime = now;
            ApplyDirectionalHoldStep(true);
        }
    }

    private void ResetDirectionalHold()
    {
        _heldDirectionKey = 0;
        _heldDirectionModifiers = ModifierKeys.None;
        _heldDirectionStartTime = 0L;
    }

    private void ApplyDirectionalHoldStep(bool initialStep)
    {
        if (_heldDirectionKey != Keys.Left && _heldDirectionKey != Keys.Right)
        {
            return;
        }

        var now = Clock();

        if (!initialStep && now - _heldDirectionStartTime < DirectionRepeatStartMilliseconds)
        {
            return;
        }

        var step = ComputeDirectionalStep(now, initialStep);

        if (_heldDirectionKey == Keys.Left)
        {
            step *= -1D;
        }

        if ((_heldDirectionModifiers & ModifierKeys.Shift) != 0)
        {
            step *= 20D;
        }

        Rotate(step);
    }

    private double ComputeDirectionalStep(long now, bool initialStep)
    {
        if (initialStep || _heldDirectionStartTime == 0L)
        {
            return DirectionStepUnit * _directionTapUnits;
        }

        var heldMilliseconds = now - _heldDirectionStartTime;

        if (heldMilliseconds <= _directionAccelerationStartMilliseconds)
        {
            return DirectionStepUnit * _directionTapUnits;
        }

        var progress = (double)(heldMilliseconds - _directionAccelerationStartMilliseconds) / (double)_directionAccelerationRampMilliseconds;

        if (progress < 0.0D)
        {
            progress = 0.0D;
        }

        if (progress > 1.0D)
        {
            progress = 1.0D;
        }

        var tapStep = DirectionStepUnit * _directionTapUnits;
        var maxStep = DirectionStepUnit * _directionMaxUnits;

        return tapStep + (maxStep - tapStep) * progress;
    }
}
