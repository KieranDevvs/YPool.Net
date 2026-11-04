namespace YPool.Client.Drawing;

/// <summary>Receives the horizontal runs of pixels a <see cref="SpanFiller"/> fills.</summary>
internal interface ISpanSink
{
    /// <summary>Fill pixels <paramref name="x0"/> (inclusive) to <paramref name="x1"/> (exclusive) of row <paramref name="y"/>.</summary>
    void Span(int y, int x0, int x1);
}
