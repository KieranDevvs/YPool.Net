using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Pool;

/// <summary>Java <c>y.po.ColorChannelSlider</c>: a 0–255 slider for one colour channel (not used by the Java table).</summary>
public class ColorChannelSlider : YahooComponent
{
    private const int TrackLeft = 8;
    private const int TrackTop = 8;
    private const int TrackWidth = 130;
    private const int TrackHeight = 8;
    private const int KnobWidth = 8;

    private readonly IColorChannelSliderOwner? _owner;
    private readonly char _channel;
    private readonly RgbColor _accent;
    private int _value;

    public ColorChannelSlider(IColorChannelSliderOwner? owner, char channel, RgbColor accent)
        : base(true, 150, 24)
    {
        _owner = owner;
        _channel = channel;
        _accent = accent;
    }

    public override bool OnMouseDown(MouseEvent e)
    {
        var x = e.X;

        UpdateValue(x);

        return true;
    }

    public override bool OnMouseDrag(MouseEvent e)
    {
        var x = e.X;

        UpdateValue(x);

        return true;
    }

    public int Value
    {
        get => _value;
        set
        {
            var clamped = Clamp(value);

            if (_value != clamped)
            {
                _value = clamped;
                Invalidate();
            }
        }
    }

    public override void Paint(YahooGraphics g)
    {
        base.Paint(g);
        g.SetColor(new RgbColor(45, 45, 45));
        g.FillRectangle(TrackLeft, TrackTop, TrackWidth, TrackHeight);
        g.SetColor(new RgbColor(210, 210, 210));
        g.DrawRectangle(TrackLeft, TrackTop, TrackWidth, TrackHeight);
        var fillWidth = ValueToOffset(_value);

        if (fillWidth > 0)
        {
            g.SetColor(_accent);
            g.FillRectangle(TrackLeft + 1, TrackTop + 1, fillWidth, TrackHeight - 1);
        }

        var knobLeft = TrackLeft + ValueToOffset(_value) - KnobWidth / 2;

        if (knobLeft < TrackLeft)
        {
            knobLeft = TrackLeft;
        }

        if (knobLeft > TrackLeft + TrackWidth - KnobWidth)
        {
            knobLeft = TrackLeft + TrackWidth - KnobWidth;
        }

        g.SetColor(RgbColor.White);
        g.FillRectangle(knobLeft, TrackTop - 3, KnobWidth, TrackHeight + 6);
        g.SetColor(RgbColor.Black);
        g.DrawRectangle(knobLeft, TrackTop - 3, KnobWidth, TrackHeight + 6);
    }

    private static int Clamp(int value)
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

    private void NotifyOwner() => _owner?.HandleTableColorSliderChange(_channel, _value);

    private void UpdateValue(int x)
    {
        var relative = x - TrackLeft;

        if (relative < 0)
        {
            relative = 0;
        }

        if (relative > TrackWidth)
        {
            relative = TrackWidth;
        }

        var updated = (relative * 255 + TrackWidth / 2) / TrackWidth;

        if (updated != _value)
        {
            _value = updated;
            Invalidate();
            NotifyOwner();
        }
    }

    private static int ValueToOffset(int value) => value * TrackWidth / 255;
}
