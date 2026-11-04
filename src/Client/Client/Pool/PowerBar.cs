using YPool.Client.Drawing;
using YPool.Client.Toolkit;

namespace YPool.Client.Pool;

/// <summary>Java <c>y.po.PowerBar</c>: the shot power gauge (green, yellow, orange, red as the cue is pulled).</summary>
public class PowerBar : YahooComponent
{
    /// <summary>Java <c>pb_a</c>.</summary>
    private readonly IPoolAreaHandler _handler;

    /// <summary>Java <c>pb_b</c>: the tick spacing.</summary>
    private readonly int _step;

    /// <summary>Java <c>pb_c</c>: the gauge height.</summary>
    private readonly int _barHeight;

    /// <summary>Java <c>pb_d</c>: the gauge width.</summary>
    private readonly int _barWidth;

    /// <summary>Java <c>e</c> / <c>pb_f</c>: the gauge's position.</summary>
    private readonly int _barX;
    private readonly int _barY;

    /// <summary>Java <c>pb_g</c>: the filled height.</summary>
    private int _level;

    /// <summary>Java <c>h</c>: the power that fills the gauge.</summary>
    private readonly int _maxPower;

    // Java i, j, k, l, m.
    private readonly RgbColor _frameColor;
    private readonly RgbColor _green;
    private readonly RgbColor _yellow;
    private readonly RgbColor _orange;
    private readonly RgbColor _red;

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

        g.SetColor(RgbColor.Black);
        g.DrawString(_handler.LookupString(0x6650136c), 5, 210);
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
