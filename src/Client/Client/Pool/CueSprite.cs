using System;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Pool;

/// <summary>
/// The cue. An overlay on the window's container, positioned over the
/// <see cref="PoolAimer"/>. Drag it (left button) to aim; drag with the right button (or shift) to pull it back and
/// release to strike; arrow keys turn it and pull it, space strikes, Esc resets. Also shows the shooter's cue to
/// watchers (<see cref="Read(IWireReader)"/>, <see cref="Update"/>, <see cref="ApplyRemoteState"/>).
/// </summary>
/// <remarks>
/// Coordinates: <see cref="RestTip"/>, <see cref="Tip"/> and <see cref="Cue"/> are in the aimer's pixels; the
/// component sits at (world anchor + <c>_positionX</c>, world anchor + <c>_positionY</c>) in the container.
/// Actions go to the <see cref="PoolArea"/> as action events through the aimer: <see cref="PullCueAction"/>
/// (<c>Amount</c> = pull length), <see cref="StrikeAction"/> and <see cref="ReleasePowerBarAction"/>.
/// </remarks>
public class CueSprite : YahooComponent, IWireSerializable
{
    /// <summary>The cue was pulled back (the event's <c>Amount</c> is the pull length).</summary>
    public const string PullCueAction = "pullCue";

    /// <summary>The cue struck.</summary>
    public const string StrikeAction = "strike";

    /// <summary>The cue went back to rest without striking: the power bar empties.</summary>
    public const string ReleasePowerBarAction = "releasePowerBar";

    private const double DirectionStepUnit = 0.00025D;
    private const long DirectionRepeatStartMilliseconds = 220L;

    /// <summary>The clock of the arrow-key hold; a hook for tests.</summary>
    public static Func<long> Clock = () => ClientTime.NowMilliseconds;

    /// <summary>Where the tip rests (next to the ball) when the cue isn't pulled.</summary>
    public YPoint RestTip;

    /// <summary>The tip.</summary>
    public YPoint Tip;

    private bool _visible;

    private bool _active;

    /// <summary>Being dragged to aim.</summary>
    private bool _grabbed;

    /// <summary>Drawn highlighted (never set).</summary>
    private bool _highlighted;

    private bool _pulled;

    /// <summary>Never set.</summary>
    private bool _pseudoPulled;

    /// <summary>Where the pull started (aimer pixels).</summary>
    private readonly YPoint _pullStart;

    private bool _stroke;

    /// <summary>How far the cue is pulled.</summary>
    public int PullPower;

    /// <summary>The pull received from the shooter.</summary>
    public int RemotePower;

    /// <summary>The cue's colour, and its highlighted colour.</summary>
    private readonly RgbColor _color;
    private readonly RgbColor _highlightColor;

    /// <summary>From the tip to the butt (length 150 once aimed).</summary>
    public YVector Cue;

    /// <summary>The ball the cue is on.</summary>
    public PoolBall? SelectedBall;

    /// <summary>What a fresh cue points away from (it points at the ball from there).</summary>
    private readonly YPoint _defaultFrom;

    /// <summary>The component's offset in the aimer.</summary>
    private int _positionX;
    private int _positionY;

    /// <summary>The cue's body as last painted.</summary>
    private Polygon _body;

    /// <summary>The (wider) area that grabs the cue.</summary>
    private Polygon _hitArea;

    /// <summary>The tip, as last painted.</summary>
    private readonly Polygon _tip = new();

    /// <summary>A pull (right-button drag) is in progress.</summary>
    private bool _pullDrag;

    private readonly PoolAimer _aimer;

    private bool _changed;

    /// <summary>The tip received from the shooter.</summary>
    public YPoint RemoteTip;

    /// <summary>The cue vector received from the shooter.</summary>
    public YVector RemoteCue;

    /// <summary>The animation towards the received cue (step, turn per step, steps left, running).</summary>
    private readonly YVector _animationStep;
    private double _animationTurn;
    private int _animationSteps;
    private bool _animating;

    /// <summary>The pull drag vector.</summary>
    private readonly YVector _pull;

    /// <summary>The aimer's position in the container.</summary>
    public int WorldLeft;
    public int WorldTop;

    private readonly int _iterateEffectCount;
    private readonly int _maxPower;

    /// <summary>The tip's distance from the ball's centre.</summary>
    private readonly int _tipGap;

    /// <summary>The cue's length.</summary>
    private readonly int _length;

    /// <summary>Where a cue with no ball lies, and its direction.</summary>
    private readonly int _idleX;
    private readonly int _idleY;
    private readonly int _idleDirectionX;
    private readonly int _idleDirectionY;

    /// <summary>The butt's width.</summary>
    private readonly int _buttWidth;

    // Scratch.
    private readonly YPoint _scratchPoint;
    private readonly YVector _scratchVector;
    private readonly YVector _perpendicular;
    private readonly YVector _x;

    private IntBounds _rectangle;

    private readonly PoolArea? _poolArea;

    private KeyCode _heldDirectionKey;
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

        _heldDirectionKey = KeyCode.None;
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

    /// <summary>A rectangle as <c>BoundsOf</c> fills it (mutable fields, <c>Contains</c> with the original's overflow rules).</summary>
    private struct IntBounds
    {
        public int X;
        public int Y;
        public int Width;
        public int Height;

        /// <summary>(x, y) is inside; a negative size contains nothing, and an edge that overflows past <c>int.MaxValue</c> is treated as unbounded.</summary>
        public readonly bool Contains(int pointX, int pointY)
        {
            var width = Width;
            var height = Height;

            if ((width | height) < 0)
            {
                return false;
            }

            var x = X;
            var y = Y;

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

    /// <summary>Not a drag: hands the event to the aimer (in aimer coordinates), which passes it to the pool area.</summary>
    private void ForwardToAimer(UiEvent uiEvent)
    {
        uiEvent.Offset(_positionX, _positionY);
        _aimer.DoEvent(uiEvent);
    }

    /// <summary>Only the cue itself (its hit area) is hit, not its bounding box.</summary>
    public override bool Contains(int x, int y) => HitTest(x - WorldLeft, y - WorldTop, true);

    /// <summary>(x, y) (component coordinates) is inside the hit area (the original's own even-odd test).</summary>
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

    /// <summary>Left/right arrow pressed (a pulled cue is reset instead).</summary>
    public void DoChangeDirection(KeyEvent? uiEvent, KeyCode key)
    {
        if (!IsActive || key != KeyCode.Left && key != KeyCode.Right)
        {
            return;
        }

        if (IsPulled)
        {
            DoResetCue();
            ResetDirectionalHold();

            return;
        }

        StartDirectionalHold(uiEvent, key);
    }

    /// <summary>Down arrow pulls the cue 2 pixels, up pushes it back.</summary>
    public void DoChangePower(KeyEvent? uiEvent, KeyCode key)
    {
        if (!IsActive || SelectedBall is null || !IsVisible)
        {
            return;
        }

        var f1 = RestTip.Distance(Tip);

        if (key == KeyCode.Down && f1 + 1.0F < _maxPower)
        {
            SetPulled(true);
            PullCue(f1 + 2.0F);
        }

        if (key == KeyCode.Up && IsPulled)
        {
            if (f1 - 2.0F <= 0.0F)
            {
                ReturnToRest();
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
        if (!IsActive || SelectedBall is null || !IsVisible)
        {
            return;
        }

        ResetDirectionalHold();
        ReturnToRest();
        SetPulled(false);
        Invalidate();
    }

    /// <summary>
    /// Puts the tip back at rest with no power, and empties the power bar (<see cref="ReleasePowerBarAction"/>). (The
    /// original never emptied it: the pool area waited for "releasePowerbar", so the bar kept the last pull.)
    /// </summary>
    private void ReturnToRest()
    {
        Tip.SetCoordinates(RestTip.X, RestTip.Y);
        PullPower = 0;
        _changed = true;
        ForwardToAimer(new ActionEvent(this, ReleasePowerBarAction));
    }

    public void DoStrike(KeyEvent? uiEvent, KeyCode key)
    {
        if (IsPulled && RestTip.Distance(Tip) > 0.0F)
        {
            SetStroke(true);
            SetPulled(false);
            Strike();
        }
    }

    /// <summary>The table's 10 ms tick: animates towards a received cue and repeats a held arrow key.</summary>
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

        if (_heldDirectionKey == KeyCode.Left || _heldDirectionKey == KeyCode.Right)
        {
            ApplyDirectionalHoldStep(false);
        }
    }

    public override bool OnKeyPress(KeyEvent e)
    {
        var key = e.Key;

        if (!IsActive)
        {
            return false;
        }

        if (key == KeyCode.Left || key == KeyCode.Right)
        {
            DoChangeDirection(e, key);
        }

        if (key == KeyCode.Up || key == KeyCode.Down)
        {
            DoChangePower(e, key);
        }

        if (key == KeyCode.Space)
        {
            DoStrike(e, key);
        }

        if (key == KeyCode.Escape)
        {
            DoResetCue();
        }

        return true;
    }

    public override bool OnKeyRelease(KeyEvent e)
    {
        var key = e.Key;

        if (key == KeyCode.Left || key == KeyCode.Right)
        {
            ResetDirectionalHold();
        }

        _aimer.RequestUpdate();

        return true;
    }

    public override bool OnMouseDown(MouseEvent e)
    {
        var x = e.X;
        var y = e.Y;

        // A finger on the cue: the table's touch gestures (see TouchCueGestures) decide what it does.
        if (!IsActive || e.IsTouch)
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
        var x = e.X;
        var y = e.Y;

        // A finger on the cue: the table's touch gestures (see TouchCueGestures) decide what it does.
        if (!IsActive || e.IsTouch)
        {
            ForwardToAimer(e);
            return true;
        }

        return _pullDrag ? ReleasePowerBar(e, x, y) : HandleAimDrag(e, x, y);
    }

    public override bool OnMouseMove(MouseEvent e)
    {
        var x = e.X;
        var y = e.Y;

        var flag = false;

        if (HitTest(x, y, false))
        {
            flag = true;
        }

        return flag;
    }

    public override bool OnMouseUp(MouseEvent e)
    {
        var x = e.X;
        var y = e.Y;

        // A finger on the cue: the table's touch gestures (see TouchCueGestures) decide what it does.
        if (!IsActive || e.IsTouch)
        {
            ForwardToAimer(e);
            return true;
        }

        var flag = _pullDrag ? HandleEndPull(e, x, y) : HandleRelease(e, x, y);

        return flag;
    }

    /// <summary>Left press: grab the cue to aim (a pulled cue is reset first).</summary>
    public bool HandleGrab(MouseEvent uiEvent, int x, int y)
    {
        if (!IsGrabbed)
        {
            if (IsPulled)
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
    /// The tip, whole pixels; with <paramref name="take"/> clamped to the maximum pull and the cue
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

    /// <summary>Left drag: aim at the pointer.</summary>
    public bool HandleAimDrag(MouseEvent uiEvent, int x, int y)
    {
        var flag = false;

        if (IsGrabbed)
        {
            AimAt(x, y, true);
            ForwardToAimer(uiEvent);
            flag = true;
        }

        return flag;
    }

    /// <summary>The bounds of the first <paramref name="count"/> points (into the reused rectangle).</summary>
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

    /// <summary>Left release.</summary>
    public bool HandleRelease(MouseEvent uiEvent, int x, int y)
    {
        SetGrabbed(false);
        return true;
    }

    /// <summary>(x, y) is on the cue; <paramref name="aimerCoordinates"/>: the point is in aimer pixels.</summary>
    public bool HitTest(int x, int y, bool aimerCoordinates)
    {
        if (aimerCoordinates)
        {
            x -= _positionX;
            y -= _positionY;
        }

        return ContainsPoint(x, y);
    }

    /// <summary>Right (or shift) press: start pulling.</summary>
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

    /// <summary>How far the tip is pulled back from its rest (the shot's power), in pixels.</summary>
    public float PullDistance => RestTip.Distance(Tip);

    /// <summary>The furthest the tip can be pulled back.</summary>
    public int MaxPower => _maxPower;

    /// <summary>
    /// A finger starts pulling the cue back from (x, y) (aimer pixels): as <see cref="HandleBeginPull"/>, without the
    /// right button.
    /// </summary>
    public void BeginPullAt(float x, float y)
    {
        if (SelectedBall is not null && !SelectedBall.InSlot)
        {
            SetPulled(true);
            _pullStart.SetCoordinates(x, y);
            _stroke = false;
        }
    }

    /// <summary>
    /// The pulling finger is at (x, y) (aimer pixels): pulled by how far it moved back along the cue, scaled by
    /// <paramref name="gain"/> (back to rest when it moved forwards), as <see cref="ReleasePowerBar"/>.
    /// </summary>
    public void PullTowards(float x, float y, float gain)
    {
        if (!IsPulled)
        {
            return;
        }

        _scratchPoint.SetCoordinates(x, y);
        _pull.SetCoordinates(_pullStart, _scratchPoint);

        if (Cue.Angle(_pull) < Math.PI / 2)
        {
            PullCue(Math.Min(_pull.Projection(Cue) * gain, _maxPower));
        }
        else
        {
            ReturnToRest();
            UpdatePosition();
        }

        Invalidate();
    }

    public bool IsActive => _active;

    public bool IsChanged => _changed;

    public bool IsGrabbed => _grabbed;

    public bool IsPulled => _pulled;

    public bool IsVisible => _visible;

    /// <summary>Right release: strike if pulled past the ball's radius, else cancel.</summary>
    public bool HandleEndPull(MouseEvent uiEvent, int x, int y)
    {
        _pullDrag = false;
        var flag = false;

        if (IsActive && IsPulled)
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

    /// <summary>The white tip.</summary>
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

    /// <summary>The body (and, as a side effect, the hit area).</summary>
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

    /// <summary>Pulls the tip back <paramref name="distance"/> pixels and tells the pool area (<see cref="PullCueAction"/>).</summary>
    public void PullCue(float distance)
    {
        Cue.CopyTo(_scratchVector);
        _scratchVector.Normalize();
        _scratchVector.Multiply(distance);
        Tip.SetCoordinates(RestTip.X + _scratchVector.X, RestTip.Y + _scratchVector.Y);
        PullPower = (int)distance;
        _changed = true;
        var uiEvent = new ActionEvent(this, PullCueAction)
        {
            Amount = (int)distance,
        };
        UpdatePosition();
        ForwardToAimer(uiEvent);
    }

    /// <summary>The shooter's cue (applied by <see cref="Update"/>).</summary>
    public void Read(IWireReader input)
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

    public void Read(YPoint cueTip, YVector cueTipOffset, int power)
    {
        RemoteTip.SetCoordinates(cueTip.X, cueTip.Y);
        RemoteCue.SetCoordinates(cueTipOffset.X, cueTipOffset.Y);
        RemotePower = power;
    }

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

    /// <summary>Shows the received cue at once.</summary>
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

    /// <summary>The pull drag: pull by the drag's projection on the cue (or back to rest when dragged forwards).</summary>
    public bool ReleasePowerBar(MouseEvent uiEvent, int x, int y)
    {
        var flag = false;

        if (IsPulled)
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
                ReturnToRest();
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

    /// <summary>The arrow-key turning speeds (clamped).</summary>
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

    public void SetGrabbed(bool grabbed)
    {
        _grabbed = grabbed;
        Invalidate();
    }

    /// <summary>Does nothing (the power bar shows the pull).</summary>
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

    /// <summary>Aim from the point (x, y) (component coordinates when <paramref name="local"/>).</summary>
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

    /// <summary>Tells the pool area to strike (<see cref="StrikeAction"/>).</summary>
    public void Strike()
    {
        if (IsPulled)
        {
            SetStroke(true);
            SetPulled(false);
            SetActive(false);
        }

        ForwardToAimer(new ActionEvent(this, StrikeAction));
    }

    public void AimAt(int x, int y, bool local) => AimAt((float)x, (float)y, local);

    /// <summary>Aim so the shot goes towards <paramref name="target"/> (ignored within 11 pixels of the ball). Overwrites <paramref name="target"/>.</summary>
    public void AimTowards(YPoint target)
    {
        if (!IsActive || SelectedBall is null)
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

    /// <summary>Animates (over <c>iterateEffectCount</c> ticks) to the received cue.</summary>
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

    /// <summary>Lays the cue on the side of <paramref name="target"/>, its tip next to the ball.</summary>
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

    /// <summary>Visible, on a ball and active.</summary>
    public bool IsAiming => IsVisible && SelectedBall is not null && IsActive;

    /// <summary>A fresh cue: on the ball, pointing at it from (275, 148); or idle at the side with no ball.</summary>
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

    public void Write(IWireWriter output)
    {
        byte byte0 = 20;
        output.WriteInt(byte0);
        output.WriteInt(Fixed.FromFloat(Tip.X).Raw);
        output.WriteInt(Fixed.FromFloat(Tip.Y).Raw);
        output.WriteInt(Fixed.FromFloat(Cue.X).Raw);
        output.WriteInt(Fixed.FromFloat(Cue.Y).Raw);
        output.WriteInt(PullPower > 120 ? 120 : PullPower);
    }

    /// <summary>Moves the component to cover the cue and recomputes the aim.</summary>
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

        if (SelectedBall is not null && IsActive)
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

    private void StartDirectionalHold(KeyEvent? uiEvent, KeyCode key)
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
        _heldDirectionKey = KeyCode.None;
        _heldDirectionModifiers = ModifierKeys.None;
        _heldDirectionStartTime = 0L;
    }

    private void ApplyDirectionalHoldStep(bool initialStep)
    {
        if (_heldDirectionKey != KeyCode.Left && _heldDirectionKey != KeyCode.Right)
        {
            return;
        }

        var now = Clock();

        if (!initialStep && now - _heldDirectionStartTime < DirectionRepeatStartMilliseconds)
        {
            return;
        }

        var step = ComputeDirectionalStep(now, initialStep);

        if (_heldDirectionKey == KeyCode.Left)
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
