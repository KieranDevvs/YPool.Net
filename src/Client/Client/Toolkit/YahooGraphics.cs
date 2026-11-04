using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary>
/// <c>y.controls.YahooGraphics</c>: a graphics plus a mutable origin (<see cref="Left"/>, <see cref="Top"/>) that the
/// toolkit moves as it walks the component tree, and the toolkit's bevel helpers.
/// </summary>
public sealed class YahooGraphics
{
    public Graphics Graphics { get; set; } = null!;

    public int Left { get; set; }

    public int Top { get; set; }

    /// <summary>A clipped, translated graphics; its own origin starts at 0.</summary>
    public YahooGraphics Create(int x, int y, int width, int height) =>
        new() { Graphics = Graphics.Create(x + Left, y + Top, width, height) };

    public void Dispose()
    {
    }

    /// <summary>Java <c>drawChars</c>: drops characters from the end until the text fits <paramref name="width"/>.</summary>
    public void DrawCharacters(char[] data, int offset, int length, int x, int y, int width, FontMetrics metrics)
    {
        // The width is a sum of character widths: take the dropped character's off instead of re-measuring.
        var textWidth = metrics.CharactersWidth(data, offset, length);

        while (textWidth > width && length > 0)
        {
            length--;
            textWidth -= metrics.CharWidth(data[offset + length]);
        }

        Graphics.DrawCharacters(data, offset, length, x + Left, y + Top);
    }

    /// <summary>Java <c>drawCursor</c>: the text-box I-beam.</summary>
    public void DrawCursor(int x, int y, FontMetrics metrics)
    {
        var top = y - metrics.Ascent;
        var bottom = y + metrics.Descent;
        DrawLine(x, bottom, x, top);
        DrawLine(x - 2, bottom, x + 2, bottom);
        DrawLine(x - 2, top, x + 2, top);
    }

    public void DrawImage(PixelImage? image, int x, int y) => Graphics.DrawImage(image, x + Left, y + Top);

    public void DrawImage(PixelImage? image, int x, int y, int width, int height) => Graphics.DrawImage(image, x + Left, y + Top, width, height);

    public void DrawLine(int x1, int y1, int x2, int y2) => Graphics.DrawLine(x1 + Left, y1 + Top, x2 + Left, y2 + Top);

    public void DrawOval(int x, int y, int width, int height) => Graphics.DrawOval(x + Left, y + Top, width, height);

    public void DrawPolygon(Polygon polygon)
    {
        polygon.Translate(Left, Top);
        Graphics.DrawPolygon(polygon);
        polygon.Translate(-Left, -Top);
    }

    public void DrawRectangle(int x, int y, int width, int height) => Graphics.DrawRectangle(x + Left, y + Top, width, height);

    public void DrawString(string text, int x, int y) => Graphics.DrawString(text, x + Left, y + Top);

    /// <summary>Java <c>du</c>: a rounded double frame (outer colour <paramref name="outer"/>, inner <paramref name="inner"/>).</summary>
    public void DrawRoundedFrame(int x, int y, int width, int height, RgbColor? outer, RgbColor? inner)
    {
        SetColor(outer);

        for (var i = 0; i < 2; i++)
        {
            MirrorLine(x, y, 2, 0, width - 3, 0, width, height, i * 2);
            MirrorLine(x, y, 0, 2, 0, height - 3, width, height, i * 2);
        }

        MirrorCorners(width, height, x + 2, y, x, y + 2);
        MirrorCorners(width, height, x + 3, y, x, y + 3);
        SetColor(inner);
        MirrorCorners(width, height, x + 1, y + 3, x + 3, y + 1);

        for (var i = 0; i < 2; i++)
        {
            MirrorLine(x, y, 3, 1, width - 4, 1, width, height, i * 2);
            MirrorLine(x, y, 1, 3, 1, height - 4, width, height, i * 2);
        }
    }

    /// <summary>Java <c>eu</c>: a button bevel, raised or (when <paramref name="pressed"/>) a dark outline.</summary>
    public void DrawBevel(int x, int y, int width, int height, bool pressed)
    {
        if (pressed)
        {
            SetColor(RgbColor.DarkGray);
            DrawRectangle(x, y, width - 1, height - 1);
        }
        else
        {
            SetColor(RgbColor.LightGray);
            MirrorLine(x, y, 0, 0, width - 2, 0, 0, 0, 0);
            MirrorLine(x, y, 0, 1, 0, height - 2, 0, 0, 0);

            SetColor(RgbColor.White);
            MirrorLine(x, y, 1, 1, width - 3, 1, 0, 0, 0);
            MirrorLine(x, y, 1, 2, 1, height - 3, 0, 0, 0);

            SetColor(RgbColor.DarkGray);
            MirrorLine(x, y, 1, height - 2, width - 2, height - 2, 0, 0, 0);
            MirrorLine(x, y, width - 2, height - 3, width - 2, 1, 0, 0, 0);

            SetColor(RgbColor.Black);
            MirrorLine(x, y, 0, height - 1, width - 1, height - 1, 0, 0, 0);
            MirrorLine(x, y, width - 1, height - 2, width - 1, 0, 0, 0, 0);
        }
    }

    /// <summary>Java <c>fill3DRect</c>.</summary>
    public void Fill3DRectangle(int x, int y, int width, int height, bool raised) => Graphics.Fill3DRectangle(x + Left, y + Top, width, height, raised);

    public void FillOval(int x, int y, int width, int height) => Graphics.FillOval(x + Left, y + Top, width, height);

    public void FillPolygon(Polygon polygon) => FillPolygon(polygon, Left, Top);

    internal void FillPolygon(Polygon polygon, int x, int y)
    {
        polygon.Translate(x, y);
        Graphics.FillPolygon(polygon);
        polygon.Translate(-x, -y);
    }

    public void FillRectangle(int x, int y, int width, int height) => Graphics.FillRectangle(x + Left, y + Top, width, height);

    public void FillRoundRectangle(int x, int y, int width, int height, int arcWidth, int arcHeight) =>
        Graphics.FillRoundRectangle(x + Left, y + Top, width, height, arcWidth, arcHeight);

    /// <summary>Java <c>iu</c>: a line mirrored into all four corners of a w×h box (and transposed).</summary>
    public void MirrorCorners(int width, int height, int x1, int y1, int x2, int y2)
    {
        for (var i = 0; i < 2; i++)
        {
            MirrorLine(0, 0, x1, y1, x2, y2, width, height, i * 2);
            MirrorLine(0, 0, x1, y1, y2, x2, width, height, i * 2);
        }

        for (var i = 0; i < 2; i++)
        {
            MirrorLine(0, 0, x1, y1, x2, y2, height, width, i * 2 + 1);
            MirrorLine(0, 0, x1, y1, y2, x2, height, width, i * 2 + 1);
        }
    }

    /// <summary>
    /// Java <c>ou</c>: a line in a w×h box at (x, y), in one of four orientations (0 as is, 1 rotated, 2 mirrored
    /// both ways, 3 rotated the other way).
    /// </summary>
    public void MirrorLine(int x, int y, int x1, int y1, int x2, int y2, int width, int height, int orientation)
    {
        switch (orientation)
        {
            case 0:
                DrawLine(x + x1, y + y1, x + x2, y + y2);
                break;
            case 1:
                DrawLine(x + height - 1 - y1, y + x1, x + height - 1 - y2, y + x2);
                break;
            case 2:
                DrawLine(x + width - 1 - x1, y + height - 1 - y1, x + width - 1 - x2, y + height - 1 - y2);
                break;
            case 3:
                DrawLine(x + y1, y + width - 1 - x1, x + y2, y + width - 1 - x2);
                break;
        }
    }

    /// <summary>Java <c>qu</c>: an octagon outline with corners cut by <paramref name="corner"/>.</summary>
    public void DrawOctagon(int x, int y, int width, int height, int corner)
    {
        DrawLine(x + corner, y, x + width - corner - 1, y);
        DrawLine(x + width - corner - 1, y, x + width - 1, y + corner);
        DrawLine(x + width - 1, y + corner, x + width - 1, y + height - 1 - corner);
        DrawLine(x + width - 1, y + height - 1 - corner, x + width - 1 - corner, y + height - 1);
        DrawLine(x + width - 1 - corner, y + height - 1, x + corner, y + height - 1);
        DrawLine(x + corner, y + height - 1, x, y + height - 1 - corner);
        DrawLine(x, y + height - 1 - corner, x, y + corner);
        DrawLine(x, y + corner, x + corner, y);
    }

    public void SetColor(RgbColor? color) => Graphics.SetColor(color);

    public void SetFont(Font? font) => Graphics.SetFont(font);
}
