using System;
using YPool.Client.Awt;

namespace YPool.Client.Toolkit;

/// <summary><c>y.controls.YahooLabel</c>: one or more lines of text ('\n'), aligned left, centre or right.</summary>
public class YahooLabel : YahooComponent
{
    /// <summary>Java <c>yl_a</c> / <c>yl_b</c> / <c>yl_c</c>.</summary>
    public const int AlignCenter = 0;
    public const int AlignLeft = 1;
    public const int AlignRight = 2;

    /// <summary>Java <c>yl_d</c>: padding on every side.</summary>
    public const int Padding = 2;

    private JFontMetrics? _fontMetrics;
    protected string[] Lines = [""];
    private string? _caption;
    private readonly int _fixedWidth;
    private readonly int _textAlign;
    protected JFont LabelFont = DefaultFont;

    /// <summary>Java <c>k</c>: false draws the label greyed (hatched over).</summary>
    protected bool LabelEnabled = true;

    public YahooLabel()
        : this("")
    {
    }

    public YahooLabel(string caption)
        : this(caption, AlignLeft)
    {
    }

    public YahooLabel(string caption, JFontMetrics? fontMetrics)
        : this(caption, AlignLeft, fontMetrics)
    {
    }

    public YahooLabel(string caption, int textAlign)
        : this(caption, textAlign, -1, null)
    {
    }

    public YahooLabel(string caption, int textAlign, JFontMetrics? fontMetrics)
        : this(caption, textAlign, -1, fontMetrics)
    {
    }

    public YahooLabel(string caption, int textAlign, int fixedWidth)
        : this(caption, textAlign, fixedWidth, null)
    {
    }

    public YahooLabel(string caption, int textAlign, int fixedWidth, JFontMetrics? fontMetrics)
        : base(true)
    {
        _textAlign = textAlign;
        _fixedWidth = fixedWidth;
        _fontMetrics = fontMetrics;
        SetCaption(caption);
    }

    /// <summary>
    /// The metrics used for the preferred size. As in Java they are the label's font's, or those passed to the
    /// constructor until the first paint (Java only fetched them once the label was realised).
    /// </summary>
    protected JFontMetrics FontMetrics => _fontMetrics ??= GetFontMetrics(LabelFont);

    public string Caption => _caption ?? "";

    protected virtual void DrawString(YahooGraphics graphics, string text, int x, int y) => graphics.DrawString(text, x, y);

    public string GetFirstLine() => Lines[0];

    public override int GetPreferredHeight() => FontMetrics.Height * Lines.Length + 2 * Padding;

    public override int GetPreferredWidth()
    {
        if (_fixedWidth != -1)
        {
            return _fixedWidth;
        }

        var maxWidth = 0;

        foreach (var line in Lines)
        {
            maxWidth = Math.Max(maxWidth, FontMetrics.StringWidth(line));
        }

        return maxWidth + Padding * 2;
    }

    /// <summary>Java <c>Oo</c>: font by index into the font list.</summary>
    public void SetFont(int fontListIndex, int style, int size)
    {
        LabelFont = new JFont(JFont.FontList[fontListIndex], style, size);
        Invalidate();
    }

    public override void Paint(YahooGraphics g)
    {
        PaintBackground(g);
        g.SetFont(LabelFont);
        g.SetColor(GetForeColor());
        _fontMetrics = GetFontMetrics(LabelFont);
        var metrics = _fontMetrics;
        var y = (GetHeight() - GetPreferredHeight()) / 2 + metrics.Ascent + Padding;

        foreach (var line in Lines)
        {
            var x = _textAlign == AlignCenter ? (GetWidth() - metrics.StringWidth(line)) / 2
                : _textAlign == AlignLeft ? Padding
                : GetWidth() - Padding - metrics.StringWidth(line);
            DrawString(g, line, x, y);
            y += metrics.Height;
        }

        if (!LabelEnabled)
        {
            g.SetColor(GetBackColor());
            YahooButton.DrawHatch(g, Padding, Padding, GetWidth() - 2 * Padding, GetHeight() - 2 * Padding);
        }
    }

    public override void Attach()
    {
        base.Attach();
        _fontMetrics ??= GetFontMetrics(LabelFont);
    }

    /// <summary>Returns true if the caption changed.</summary>
    public bool SetCaption(string caption)
    {
        if (caption == _caption)
        {
            return false;
        }

        _caption = caption;
        Lines = caption.Split('\n');
        Invalidate();

        return true;
    }
}
