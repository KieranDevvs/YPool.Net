using YPool.Client.Drawing;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// Java <c>_cls166</c>: one entry of an <see cref="AvatarList"/>: a component on a cell that swaps its colours
/// when selected, and selects itself when clicked.
/// </summary>
public class AvatarListEntry : YahooControl
{
    /// <summary>Java <c>a166</c>.</summary>
    private readonly AvatarList _owner;

    // Java b166 … g166: the unselected colours (fore, back, face, dark, light, shadow).
    private RgbColor? _fore;
    private RgbColor? _back;
    private RgbColor? _face;
    private RgbColor? _dark;
    private RgbColor? _light;
    private RgbColor? _shadow;

    /// <summary>Java <c>h</c>.</summary>
    private bool _selected;

    public AvatarListEntry(AvatarList owner, YahooComponent content)
        : base(0)
    {
        _owner = owner;
        Add(content, 1, 1, 0, 0);
    }

    public bool IsSelected => _selected;

    public override bool OnMouseDown(MouseEvent e)
    {
        _owner.Select(this);
        return true;
    }

    /// <summary>Java <c>Sy</c>: applies the colours, swapped (fore/back, face/shadow, dark/light) when selected.</summary>
    public void ApplyColors()
    {
        if (_fore is not null && _back is not null && _face is not null && _dark is not null && _light is not null && _shadow is not null)
        {
            if (_selected)
            {
                SetColors(_back, _fore, _shadow, _light, _dark, _face);
            }
            else
            {
                SetColors(_fore, _back, _face, _dark, _light, _shadow);
            }

            Invalidate();
        }
    }

    /// <summary>Java <c>Ty</c>.</summary>
    public void SetSelected(bool selected)
    {
        _selected = selected;
        ApplyColors();
    }

    /// <summary>Java <c>Uy</c>: the unselected colours (ignored unless all are given).</summary>
    public void SetEntryColors(RgbColor? fore, RgbColor? back, RgbColor? face, RgbColor? dark, RgbColor? light, RgbColor? shadow)
    {
        if (fore is not null && back is not null && face is not null && dark is not null && light is not null && shadow is not null)
        {
            _fore = fore;
            _back = back;
            _face = face;
            _dark = dark;
            _light = light;
            _shadow = shadow;
            ApplyColors();
        }
    }
}
