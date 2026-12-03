using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Pool;

/// <summary>The shot power gauge (green, yellow, orange, red as the cue is pulled).</summary>
public class PowerBar : YahooComponent
{
    private readonly IPoolAreaHandler _handler;

    /// <summary>The tick spacing.</summary>
    private readonly int _step;

    /// <summary>The gauge height.</summary>
    private readonly int _barHeight;

    /// <summary>The gauge width.</summary>
    private readonly int _barWidth;

    /// <summary>The gauge's position.</summary>
    private readonly int _barX;
    private readonly int _barY;

    /// <summary>The filled height.</summary>
    private int _level;

    /// <summary>The power that fills the gauge.</summary>
    private readonly int _maxPower;

    // The frame colour and the gauge's colours.
    private readonly RgbColor _frameColor;
    private readonly RgbColor _green;
    private readonly RgbColor _yellow;
    private readonly RgbColor _orange;
    private readonly RgbColor _red;

    /// <summary>The caption's font: the labels' (as "English" over the bar has).</summary>
    public static Font CaptionFont => DefaultFont;

    public PowerBar(IPoolAreaHandler handler)
        : base(50, 220)
    {
        _step = 20;
        _barHeight = 160;
        _barWidth = 20;
        _barX = 7;
        _barY = 30;
        _level = 0;

        _frameColor = new RgbColor(0, 51, 0);
        _green = new RgbColor(119, 162, 79);
        _yellow = new RgbColor(205, 234, 75);
        _orange = new RgbColor(198, 151, 44);
        _red = new RgbColor(191, 69, 50);

        _handler = handler;
        _maxPower = 120;
    }

    /// <summary>A finger on the bar pulls the cue (null: the bar only shows the pull).</summary>
    public TouchCueGestures? Touch { get; set; }

    /// <summary>The filled height in pixels (for tests).</summary>
    public int Level => _level;

    public override void Paint(YahooGraphics g)
    {
        base.Paint(g);
        g.SetColor(_frameColor);
        g.DrawRectangle(_barX, _barY, _barWidth, _barHeight);

        for (var tick = 0; tick < 9; tick++)
        {
            g.DrawLine(24 + _barX, tick * _step + _barY, 34 + _barX, tick * _step + _barY);
        }

        if (_level > 0)
        {
            g.SetColor(_green);
            g.FillRectangle(_barX + 1, _barY + _barHeight - _level, _barWidth - 1, _level);

            if (_level > _step)
            {
                g.SetColor(_yellow);
                g.FillRectangle(_barX + 1, _barY + _barHeight - _level, _barWidth - 1, _level - _step);
            }

            if (_level > _step * 3)
            {
                g.SetColor(_orange);
                g.FillRectangle(_barX + 1, _barY + _barHeight - _level, _barWidth - 1, _level - _step * 3);
            }

            if (_level > _step * 6)
            {
                g.SetColor(_red);
                g.FillRectangle(_barX + 1, _barY + _barHeight - _level, _barWidth - 1, _level - _step * 6);
            }
        }

        // The caption's font is its own: the graphics are shared by everything painted in the same pass, so without
        // it the caption took whichever font was set last, the labels' when the whole table repainted and the
        // graphics' own (a size smaller) when only the bar did, as pulling the cue does.
        g.SetColor(RgbColor.Black);
        g.SetFont(CaptionFont);
        g.DrawString(_handler.LookupString(TextId.Power), 5, 210);
    }

    public override bool OnMouseDown(MouseEvent e) => e.IsTouch && Touch?.PowerBarDown(e.Y) == true;

    public override bool OnMouseDrag(MouseEvent e)
    {
        if (!e.IsTouch || Touch is null)
        {
            return false;
        }

        Touch.PowerBarDrag(e.Y);

        return true;
    }

    public override bool OnMouseUp(MouseEvent e)
    {
        if (!e.IsTouch || Touch is null)
        {
            return false;
        }

        Touch.PowerBarUp();

        return true;
    }

    public void Reset()
    {
        _level = 0;
        Invalidate();
    }

    public void SetPower(int power)
    {
        if (power < 0)
        {
            power = 0;
        }

        if (power > _maxPower)
        {
            power = _maxPower;
        }

        _level = power * _barHeight / _maxPower;
        Invalidate();
    }
}
