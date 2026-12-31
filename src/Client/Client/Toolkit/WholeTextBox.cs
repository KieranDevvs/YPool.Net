using System;
using System.Collections.Generic;
using System.Linq;
using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary>A small box over a window, with a text on as many lines as it needs.</summary>
public sealed class WholeTextBox : YahooComponent
{
    private const int LongestLine = 400;
    private const int Margin = 4;

    private readonly FontMetrics _metrics = FontMetrics.For(DefaultFont);
    private readonly List<string> _lines = [];

    /// <param name="text">The text.</param>
    /// <param name="windowWidth">The box is no wider than this.</param>
    public WholeTextBox(string text, int windowWidth)
        : base(true)
    {
        Text = text;
        HitTestDisabled = true;
        SetBackColor(new RgbColor(0xffffe1));
        SetForeColor(RgbColor.Black);
        Wrap(text, Math.Max(1, Math.Min(LongestLine, windowWidth - (2 * Margin))));
    }

    public string Text { get; }

    public override int GetPreferredWidth() => _lines.Max(_metrics.StringWidth) + (2 * Margin);

    public override int GetPreferredHeight() => (_lines.Count * _metrics.Height) + (2 * Margin);

    /// <summary>Breaks the text between words, or in one that is too long for a line of its own.</summary>
    private void Wrap(string text, int width)
    {
        var start = 0;

        while (start < text.Length)
        {
            var end = start + 1;

            while (end < text.Length && _metrics.StringWidth(text[start..(end + 1)]) <= width)
            {
                end++;
            }

            var space = end < text.Length ? text.LastIndexOf(' ', end, end - start) : -1;
            var next = space > start ? space + 1 : end;
            _lines.Add(text[start..(space > start ? space : end)]);
            start = next;
        }
    }

    public override void Paint(YahooGraphics g)
    {
        PaintBackground(g);
        g.SetColor(RgbColor.Black);
        g.DrawRectangle(0, 0, Width - 1, Height - 1);
        g.SetFont(DefaultFont);
        g.SetColor(GetForeColor());

        for (var line = 0; line < _lines.Count; line++)
        {
            g.DrawString(_lines[line], Margin, Margin + (line * _metrics.Height) + _metrics.Ascent);
        }
    }
}
