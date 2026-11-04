using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Pool;

/// <summary>
/// Java <c>y.po.English</c>: the spin control, a big cue ball on which the player drags the cue-tip mark (within
/// 3/5 of the radius from the centre). Sent to watchers as the offset (16.16).
/// </summary>
public class English : YahooControl, IWireSerializable
{
    // Java e_a, e_b, e_c (white, red, red) and e_p were never used and are left out.

    /// <summary>Java <c>e_d</c>: the ball's radius.</summary>
    private readonly int _radius;

    /// <summary>Java <c>e</c>: how far from the centre the mark may go.</summary>
    private readonly int _reach;

    /// <summary>Java <c>e_f</c>: the ball.</summary>
    private readonly PixelImage _ballImage;

    /// <summary>Java <c>e_g</c>: the centre mark.</summary>
    private readonly PixelImage _centerMark;

    /// <summary>Java <c>h</c>: the cue-tip mark.</summary>
    private readonly PixelImage _aimMark;

    /// <summary>Java <c>i</c> / <c>j</c>: where the ball is drawn.</summary>
    private readonly int _ballX;
    private readonly int _ballY;

    /// <summary>Java <c>k</c>: half the size of a mark.</summary>
    private readonly int _markHalf;

    /// <summary>Java <c>l</c>: the centre (ball coordinates).</summary>
    private readonly YPoint _center;

    /// <summary>Java <c>m</c>: the cue tip (ball coordinates).</summary>
    private YPoint _tipPosition;

    /// <summary>Java <c>e_n</c>: the cue tip received from the shooter (<see cref="Read"/>; shown by <see cref="Update"/>).</summary>
    public YPoint Remote;

    /// <summary>Java <c>e_visible</c>: painted at all.</summary>
    private bool _shown;

    /// <summary>Java <c>e_q</c>: the pool area (set by <see cref="SetArea"/>, otherwise unused).</summary>
    private YahooComponent? _area;

    private bool _active;
    private string _caption;
    private bool _changed;

    /// <summary>Java <c>e_u</c>: the reach circle's colour.</summary>
    private readonly RgbColor _circleColor;

    /// <summary>Java <c>e_v</c>: scratch point.</summary>
    private readonly YPoint _scratch;

    public English()
        : base(50, 100)
    {
        _ballX = 2;
        _ballY = 20;
        _markHalf = 6;
        _shown = false;
        _caption = "";
        _changed = false;

        _circleColor = new RgbColor(97, 141, 38);
        _scratch = new YPoint();

        _radius = 23;
        _reach = _radius * 3 / 5;
        _center = new YPoint(_radius, _radius);
        _tipPosition = new YPoint(_radius, _radius);
        Remote = new YPoint();

        _ballImage = YahooPoolImageList.LoadImages().EnglishBall;
        _centerMark = YahooPoolImageList.LoadImages().EnglishCenterMark;
        _aimMark = YahooPoolImageList.LoadImages().EnglishAimMark;
    }

    /// <summary>Java <c>Db</c>: the offset of the cue tip from the centre, halved (truncated to whole numbers).</summary>
    public YPoint GetOffset()
    {
        var offset = new YPoint(_tipPosition.X - _center.X, _tipPosition.Y - _center.Y);
        var f1 = 0.5F;
        offset.SetCoordinates((int)(offset.X * f1), (int)(offset.Y * f1));

        return offset;
    }

    public override bool OnMouseDown(MouseEvent e)
    {
        int x = e.X, y = e.Y;

        if (e.Modifiers == ModifierKeys.Meta)
        {
            _scratch.SetCoordinates(x - _ballX, y - _ballY);
            _center.Distance(_scratch);
        }

        _scratch.SetCoordinates(x - _ballX, y - _ballY);

        if (_active && _center.Distance(_scratch) <= _reach)
        {
            SetPosition(x - _ballX, y - _ballY);
        }

        Invalidate();

        return true;
    }

    public override bool OnMouseDrag(MouseEvent e)
    {
        int x = e.X, y = e.Y;

        _scratch.SetCoordinates(x - _ballX, y - _ballY);

        if (_active && _center.Distance(_scratch) <= _reach)
        {
            SetPosition(x - _ballX, y - _ballY);
        }

        Invalidate();

        return true;
    }

    public override bool OnMouseUp(MouseEvent e)
    {
        int x = e.X, y = e.Y;

        _scratch.SetCoordinates(x - _ballX, y - _ballY);

        if (_active && _center.Distance(_scratch) <= _reach)
        {
            SetPosition(x - _ballX, y - _ballY);
        }

        Invalidate();

        return true;
    }

    /// <summary>Java <c>getPos</c>: <see cref="GetOffset"/>.</summary>
    public YPoint GetPosition() => GetOffset();

    /// <summary>The cue tip in ball coordinates (for tests).</summary>
    public YPoint Tip => _tipPosition;

    public bool IsActive => _active;

    public bool IsChanged() => _changed;

    /// <summary>Java <c>Ob</c>.</summary>
    public void SetArea(YahooComponent area) => _area = area;

    /// <summary>What <see cref="SetArea"/> set.</summary>
    public YahooComponent? Area => _area;

    public override void Paint(YahooGraphics g)
    {
        if (_shown)
        {
            base.Paint(g);
            g.DrawImage(_ballImage, _ballX, _ballY);
            g.DrawImage(_centerMark, (int)_center.X + _ballX - _markHalf, (int)_center.Y + _ballY - _markHalf);
            g.SetColor(_circleColor);
            g.DrawOval(_ballX + _radius - _reach, _ballY + _radius - _reach, _reach * 2, _reach * 2);
            g.DrawImage(_aimMark, (int)_tipPosition.X + _ballX - _markHalf, (int)_tipPosition.Y + _ballY - _markHalf);
            g.SetColor(RgbColor.Black);
            g.DrawString(_caption, 5, 80);
        }
    }

    public void Read(WireReader input)
    {
        input.ReadInt();
        Remote.X = Fixed.FromRaw(input.ReadInt()).ToFloat();
        Remote.Y = Fixed.FromRaw(input.ReadInt()).ToFloat();
    }

    public void Reset()
    {
        SetPosition((int)_center.X, (int)_center.Y);
        Invalidate();
    }

    public void SetActive(bool active) => _active = active;

    public void SetCaption(string caption) => _caption = caption;

    public void SetChanged(bool changed) => _changed = changed;

    /// <summary>Shows a strike's contact point: (<paramref name="x"/>, <paramref name="y"/>) as <see cref="GetOffset"/> returns it (not in Java).</summary>
    public void ShowOffset(float x, float y)
    {
        _tipPosition.SetCoordinates(_center.X + x * 2, _center.Y + y * 2);
        Invalidate();
    }

    public void SetPosition(int x, int y)
    {
        _tipPosition.SetCoordinates(x, y);
        _changed = true;
    }

    /// <summary>Java <c>setVisible</c>.</summary>
    public void SetVisible(bool visible) => _shown = visible;

    /// <summary>Java <c>update</c>: shows the received cue tip (the point object itself, as in Java).</summary>
    public void Update()
    {
        _tipPosition = Remote;
        Invalidate();
    }

    public void Write(WireWriter output)
    {
        byte byte0 = 8;
        output.WriteInt(byte0);
        output.WriteInt(Fixed.FromFloat(_tipPosition.X).Raw);
        output.WriteInt(Fixed.FromFloat(_tipPosition.Y).Raw);
    }
}
