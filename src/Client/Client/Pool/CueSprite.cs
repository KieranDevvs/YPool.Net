using System;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Common.Pool;

namespace YPool.Client.Pool;

/// <summary>
/// The cue as it is drawn: an overlay on the window's container, over the <see cref="PoolAimer"/>. The <see cref="PoolArea"/> lays it where
/// our controls have it, or where the shooter's screen told it is, and a watched cue glides there. The mouse and the
/// keys on it go to the <see cref="TableHands"/>.
/// </summary>
/// <remarks>
/// <see cref="Tip"/> and <see cref="Cue"/> are in the aimer's pixels; the component sits at (the aimer's place + <c>_positionX</c>,
/// the aimer's place + <c>_positionY</c>) in the container.
/// </remarks>
public class CueSprite : YahooComponent
{
    /// <summary>The butt's width.</summary>
    private const int ButtWidth = 8;

    /// <summary>A watched cue glides to where it is now in this many steps.</summary>
    private const int GlideSteps = 10;

    private static readonly RgbColor Color = new(125, 63, 0);

    private readonly PoolAimer _aimer;
    private readonly TableHands _hands;

    /// <summary>The component's offset in the aimer.</summary>
    private int _positionX;
    private int _positionY;

    private readonly Polygon _body = new();

    /// <summary>The (wider) area that grabs the cue.</summary>
    private readonly Polygon _hitArea = new();

    private readonly Polygon _tip = new();

    /// <summary>Where the cue is gliding to: the steps left, how far it goes and turns in each, and where it ends.</summary>
    private int _stepsLeft;
    private readonly YVector _step = new();
    private double _turn;
    private readonly YPoint _lastTip = new();
    private readonly YVector _lastCue = new();

    // Scratch.
    private readonly YVector _scratchVector = new();
    private readonly YVector _perpendicular = new();
    private readonly YVector _x = new();
    private IntBounds _rectangle;

    public CueSprite(PoolAimer aimer, TableHands hands)
        : base(160, 160)
    {
        _aimer = aimer;
        _hands = hands;
        SetTransparent(true);
        Lay(new YPoint(), new YVector(0, 150));
    }

    /// <summary>The tip.</summary>
    public YPoint Tip { get; } = new();

    /// <summary>From the tip to the butt: 150 pixels.</summary>
    public YVector Cue { get; } = new();

    public bool IsVisible { get; private set; }

    /// <summary>It is ours to aim: the mouse finds it. (Somebody else's doesn't get in the way of what lies under it.)</summary>
    public bool IsOurs { get; private set; }

    /// <summary>The aimer's position in the container.</summary>
    public int WorldLeft { get; set; }

    public int WorldTop { get; set; }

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

    public void Hide()
    {
        if (IsVisible)
        {
            IsVisible = false;
            _stepsLeft = 0;
            Invalidate();
        }
    }

    /// <summary>Shows the cue with its tip at <paramref name="tip"/>, at once.</summary>
    /// <param name="tip">Where the tip is.</param>
    /// <param name="cue">From the tip to the butt.</param>
    /// <param name="isOurs">It is ours to aim.</param>
    public void Show(YPoint tip, YVector cue, bool isOurs)
    {
        IsVisible = true;
        IsOurs = isOurs;
        _stepsLeft = 0;
        Lay(tip, cue);
    }

    /// <summary>Lets a watched cue glide to where the shooter's is now (<see cref="Glide"/> moves it).</summary>
    public void GlideTo(YPoint tip, YVector cue)
    {
        tip.CopyTo(_lastTip);
        cue.CopyTo(_lastCue);
        _step.SetCoordinates((tip.X - Tip.X) / GlideSteps, (tip.Y - Tip.Y) / GlideSteps);
        _turn = Cue.AngleFrom(cue) / GlideSteps;
        _stepsLeft = GlideSteps;
    }

    /// <summary>The table's 10 ms tick: a watched cue goes a step on.</summary>
    public void Glide()
    {
        if (_stepsLeft == 0)
        {
            return;
        }

        if (--_stepsLeft == 0)
        {
            Lay(_lastTip, _lastCue);
            return;
        }

        Tip.Add(_step);
        Cue.Rotate(_turn);
        UpdatePosition();
    }

    private void Lay(YPoint tip, YVector cue)
    {
        tip.CopyTo(Tip);
        cue.CopyTo(Cue);
        UpdatePosition();
    }

    /// <summary>Moves the component to cover the cue.</summary>
    public void UpdatePosition()
    {
        if (Parent is { } front)
        {
            WorldLeft = _aimer.GetWorldLeft(front);
            WorldTop = _aimer.GetWorldTop(front);
        }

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
        BuildBody();
        BuildTip();
        MarkDirty();
        Invalidate();
    }

    // ---- the mouse and the keys ----

    /// <summary>Only the cue itself (its hit area) is hit, not its bounding box.</summary>
    public override bool Contains(int x, int y) => IsVisible && IsOurs && ContainsPoint(x - WorldLeft - _positionX, y - WorldTop - _positionY);

    /// <summary>(x, y), in the aimer's pixels, is within <paramref name="reach"/> pixels of the line from the tip to the butt.</summary>
    public bool IsNear(int x, int y, int reach)
    {
        if (!IsVisible)
        {
            return false;
        }

        var along = Math.Clamp(((x - Tip.X) * Cue.X + (y - Tip.Y) * Cue.Y) / (Cue.X * Cue.X + Cue.Y * Cue.Y), 0, 1);

        return Tip.Distance(x - Cue.X * along, y - Cue.Y * along) <= reach;
    }

    /// <summary>A press anywhere on the table is one on the game: the keys stay with the cue.</summary>
    public override bool KeepsFocus(YahooComponent pressed) => pressed == this || (_aimer.Parent is PoolArea area && area.Holds(pressed));

    public override bool OnMouseDown(MouseEvent e) => OnMouse(e);

    public override bool OnMouseDrag(MouseEvent e) => OnMouse(e);

    public override bool OnMouseUp(MouseEvent e) => OnMouse(e);

    public override bool OnMouseTakenAway(MouseEvent e) => OnMouse(e);

    private bool OnMouse(MouseEvent mouse) => _hands.OnTable(mouse, mouse.X + _positionX, mouse.Y + _positionY, hitsCue: true);

    public override bool OnKeyPress(KeyEvent e) => _hands.OnKey(e);

    public override bool OnKeyRelease(KeyEvent e) => _hands.OnKey(e);

    public override bool ProcessEvent(UiEvent e)
    {
        if (e is FocusEvent { Gained: false })
        {
            _hands.LoseKeys();
        }

        return base.ProcessEvent(e);
    }

    /// <summary>(x, y) (component coordinates) is inside the hit area (the original's own even-odd test).</summary>
    private bool ContainsPoint(int x, int y)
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

    // ---- the drawing ----

    /// <summary>The white tip.</summary>
    private void BuildTip()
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
    }

    /// <summary>The body, and the area that the mouse finds it by.</summary>
    private void BuildBody()
    {
        Cue.CopyTo(_scratchVector);
        _scratchVector.Rotate(1.571D);
        _scratchVector.CopyTo(_perpendicular);
        _perpendicular.Normalize();
        _perpendicular.Multiply(1.0F);

        _scratchVector.CopyTo(_x);
        _x.Normalize();
        _x.Multiply(ButtWidth / 2);

        // The polygons are rebuilt in place whenever the cue is somewhere else.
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
    }

    public override void Paint(YahooGraphics g)
    {
        if (IsVisible)
        {
            base.Paint(g);
            g.SetColor(Color);
            g.FillPolygon(_body);
            g.SetColor(RgbColor.White);
            g.FillPolygon(_tip);
        }
    }
}
